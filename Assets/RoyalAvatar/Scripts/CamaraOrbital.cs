using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>Cámara en tercera persona: se arrastra con el mouse para girar y la rueda acerca o aleja.</summary>
    public class CamaraOrbital : MonoBehaviour
    {
        [SerializeField] Transform objetivo;
        [SerializeField] float alturaMirada = 1.35f;
        [SerializeField] float distancia = 3.6f;
        [SerializeField] Vector2 limitesDistancia = new Vector2(1.4f, 8f);
        [SerializeField] Vector2 limitesInclinacion = new Vector2(-10f, 70f);
        [SerializeField] float gradosPorPixel = 0.2f;
        [SerializeField] float gradosPorSegundoMando = 140f;
        [SerializeField] float suavizado = 0.06f;
        [SerializeField] float radioChoque = 0.2f;

        // El avatar va en la capa "Ignore Raycast" para que la cámara no choque con él.
        const int CapaAvatar = 2;

        float giro;
        float inclinacion = 12f;
        Vector3 foco;
        Vector3 velocidadFoco;

        void Start()
        {
            giro = transform.eulerAngles.y;
            foco = PuntoDeMirada();
        }

        void LateUpdate()
        {
            LeerEntrada();
            foco = Vector3.SmoothDamp(foco, PuntoDeMirada(), ref velocidadFoco, suavizado);

            var rotacion = Quaternion.Euler(inclinacion, giro, 0f);
            var atras = rotacion * Vector3.back;
            float libre = distancia;
            if (Physics.SphereCast(foco, radioChoque, atras, out var choque, distancia,
                    ~(1 << CapaAvatar), QueryTriggerInteraction.Ignore))
                libre = choque.distance;

            transform.SetPositionAndRotation(foco + atras * libre, rotacion);
        }

        Vector3 PuntoDeMirada() => objetivo.position + Vector3.up * alturaMirada;

        void LeerEntrada()
        {
            var mouse = Mouse.current;
            // Sobre el panel del cuerpo el mouse mueve los deslizadores, no la cámara.
            if (mouse != null && !PanelCuerpo.Tapa(mouse.position.ReadValue()))
            {
                if (mouse.leftButton.isPressed || mouse.rightButton.isPressed)
                {
                    var arrastre = mouse.delta.ReadValue() * gradosPorPixel;
                    giro += arrastre.x;
                    inclinacion -= arrastre.y;
                }
                // Según la versión, una muesca de la rueda vale 1 o 120.
                distancia -= Mathf.Clamp(mouse.scroll.ReadValue().y, -1f, 1f) * 0.4f;
            }

            var mando = Gamepad.current;
            if (mando != null)
            {
                var palanca = mando.rightStick.ReadValue() * (gradosPorSegundoMando * Time.deltaTime);
                giro += palanca.x;
                inclinacion -= palanca.y;
            }

            inclinacion = Mathf.Clamp(inclinacion, limitesInclinacion.x, limitesInclinacion.y);
            distancia = Mathf.Clamp(distancia, limitesDistancia.x, limitesDistancia.y);
        }
    }
}
