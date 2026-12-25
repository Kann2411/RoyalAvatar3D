using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>Mueve al avatar con teclado o mando y le pasa el estado al Animator.</summary>
    [RequireComponent(typeof(CharacterController))]
    public class ControlAvatar : MonoBehaviour
    {
        // Medidas sobre los clips de Mixamo (velocidad del pie apoyado).
        // Si cambian, los pies patinan sobre el piso.
        public const float VelocidadCaminar = 1.55f;
        public const float VelocidadCorrer = 4f;

        [SerializeField] Transform camara;
        [SerializeField] float suavizadoVelocidad = 0.12f;
        [SerializeField] float gradosPorSegundo = 600f;
        [SerializeField] float gravedad = -20f;
        [SerializeField] float duracionSaludo = 2.2f;

        static readonly int ParamVelocidad = Animator.StringToHash("Velocidad");
        static readonly int ParamSaludando = Animator.StringToHash("Saludando");
        static readonly int ParamBailando = Animator.StringToHash("Bailando");

        CharacterController cuerpo;
        Animator animador;
        float velocidad;
        float cambioVelocidad;
        float velocidadVertical;
        float finSaludo;
        bool bailando;

        public float VelocidadActual => velocidad;
        public Animator Animador => animador;

        void Awake()
        {
            cuerpo = GetComponent<CharacterController>();
            animador = GetComponentInChildren<Animator>();
            if (camara == null && Camera.main != null) camara = Camera.main.transform;
        }

        void Update()
        {
            var entrada = LeerMovimiento();
            bool quiereMoverse = entrada.sqrMagnitude > 0.01f;

            if (PidioSaludar()) finSaludo = Time.time + duracionSaludo;
            if (PidioBailar()) bailando = !bailando;
            if (quiereMoverse) bailando = false;

            Mover(entrada, quiereMoverse);

            animador.SetFloat(ParamVelocidad, velocidad);
            animador.SetBool(ParamSaludando, Time.time < finSaludo && !bailando);
            animador.SetBool(ParamBailando, bailando);
        }

        void Mover(Vector2 entrada, bool quiereMoverse)
        {
            float objetivo = 0f;
            if (quiereMoverse)
            {
                float maxima = QuiereCorrer() ? VelocidadCorrer : VelocidadCaminar;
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
    }
}
