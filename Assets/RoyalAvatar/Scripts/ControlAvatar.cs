using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>Un avatar para elegir, con las velocidades medidas sobre sus propios clips.</summary>
    [Serializable]
    public class Personaje
    {
        public string nombre;
        public Animator animador;
        // Velocidad del pie apoyado en cada clip. Si no coincide, los pies patinan sobre el piso.
        public float velocidadCaminar;
        public float velocidadCorrer;
    }

    /// <summary>Mueve al avatar con teclado o mando y le pasa el estado al Animator.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class ControlAvatar : MonoBehaviour
    {
        [SerializeField] Personaje[] personajes;
        [SerializeField] Transform camara;
        [SerializeField] float suavizadoVelocidad = 0.12f;
        [SerializeField] float gradosPorSegundo = 600f;
        [SerializeField] float gravedad = -20f;
        [SerializeField] float duracionSaludo = 2.2f;

        static readonly int ParamVelocidad = Animator.StringToHash("Velocidad");
        static readonly int ParamSaludando = Animator.StringToHash("Saludando");
        static readonly int ParamBailando = Animator.StringToHash("Bailando");

        CharacterController cuerpo;
        int actual;
        float velocidad;
        float cambioVelocidad;
        float velocidadVertical;
        float finSaludo;
        bool bailando;

        public Personaje Actual => personajes[actual];
        public Animator Animador => Actual.animador;
        public float VelocidadActual => velocidad;
        /// <summary>Altura elegida (1 = 1,75 m). Un avatar más alto da pasos más largos y camina más rápido.</summary>
        public float Escala => Mathf.Max(Actual.animador.transform.localScale.y, 0.01f);

        void Awake()
        {
            cuerpo = GetComponent<CharacterController>();
            if (camara == null && Camera.main != null) camara = Camera.main.transform;
            Usar(0);
        }

        /// <summary>Muestra un solo personaje. El nuevo sigue desde el mismo lugar y con el mismo movimiento.</summary>
        public void Usar(int indice)
        {
            actual = indice;
            for (int i = 0; i < personajes.Length; i++)
                personajes[i].animador.gameObject.SetActive(i == actual);
        }

        void Update()
        {
            var entrada = LeerMovimiento();
            bool quiereMoverse = entrada.sqrMagnitude > 0.01f;

            if (PidioCambiar()) Usar((actual + 1) % personajes.Length);
            if (PidioSaludar()) finSaludo = Time.time + duracionSaludo;
            if (PidioBailar()) bailando = !bailando;
            if (quiereMoverse) bailando = false;

            Mover(entrada, quiereMoverse);

            // Los clips están medidos para 1,75 m: el Animator recibe la velocidad a esa altura.
            Animador.SetFloat(ParamVelocidad, velocidad / Escala);
            Animador.SetBool(ParamSaludando, Time.time < finSaludo && !bailando);
            Animador.SetBool(ParamBailando, bailando);
        }

        void Mover(Vector2 entrada, bool quiereMoverse)
        {
            float objetivo = 0f;
            if (quiereMoverse)
            {
                float maxima = (QuiereCorrer() ? Actual.velocidadCorrer : Actual.velocidadCaminar) * Escala;
                objetivo = maxima * Mathf.Clamp01(entrada.magnitude);

                float giroCamara = camara != null ? camara.eulerAngles.y : 0f;
                var direccion = Quaternion.Euler(0f, giroCamara, 0f) * new Vector3(entrada.x, 0f, entrada.y);
                transform.rotation = Quaternion.RotateTowards(
                    transform.rotation, Quaternion.LookRotation(direccion), gradosPorSegundo * Time.deltaTime);
            }

            velocidad = Mathf.SmoothDamp(velocidad, objetivo, ref cambioVelocidad, suavizadoVelocidad);
            if (objetivo == 0f && velocidad < 0.01f) velocidad = 0f;

            velocidadVertical = cuerpo.isGrounded && velocidadVertical < 0f
                ? -2f
                : velocidadVertical + gravedad * Time.deltaTime;

            cuerpo.Move((transform.forward * velocidad + Vector3.up * velocidadVertical) * Time.deltaTime);
        }

        static Vector2 LeerMovimiento()
        {
            var valor = Vector2.zero;
            var teclado = Keyboard.current;
            if (teclado != null)
            {
                if (teclado.wKey.isPressed || teclado.upArrowKey.isPressed) valor.y += 1f;
                if (teclado.sKey.isPressed || teclado.downArrowKey.isPressed) valor.y -= 1f;
                if (teclado.dKey.isPressed || teclado.rightArrowKey.isPressed) valor.x += 1f;
                if (teclado.aKey.isPressed || teclado.leftArrowKey.isPressed) valor.x -= 1f;
            }
            if (valor == Vector2.zero && Gamepad.current != null) valor = Gamepad.current.leftStick.ReadValue();
            return Vector2.ClampMagnitude(valor, 1f);
        }

        static bool QuiereCorrer() =>
            (Keyboard.current != null && Keyboard.current.shiftKey.isPressed) ||
            (Gamepad.current != null && Gamepad.current.rightTrigger.isPressed);

        static bool PidioSaludar() =>
            (Keyboard.current != null && Keyboard.current.hKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonWest.wasPressedThisFrame);

        static bool PidioBailar() =>
            (Keyboard.current != null && Keyboard.current.bKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonNorth.wasPressedThisFrame);

        static bool PidioCambiar() =>
            (Keyboard.current != null && Keyboard.current.cKey.wasPressedThisFrame) ||
            (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame);
    }
}
