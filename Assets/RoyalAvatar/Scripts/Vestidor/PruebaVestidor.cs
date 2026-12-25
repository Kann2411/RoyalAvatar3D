using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Para probar el vestidor en la escena: la tecla V pone o saca la pieza en los dos personajes,
    /// así sigue puesta al cambiar con C.
    /// </summary>
    public class PruebaVestidor : MonoBehaviour
    {
        [SerializeField] PiezaVestidor pieza;

        public PiezaVestidor Pieza => pieza;

        void Update()
        {
            bool pidio = (Keyboard.current != null && Keyboard.current.vKey.wasPressedThisFrame) ||
                         (Gamepad.current != null && Gamepad.current.leftShoulder.wasPressedThisFrame);
            if (pidio && pieza != null) Alternar();
        }

        public void Alternar()
        {
            foreach (var vestidor in GetComponentsInChildren<VestidorAvatar>(true))
            {
                if (vestidor.PiezaEn(pieza.ranura) == pieza) vestidor.Quitar(pieza.ranura);
                else vestidor.Poner(pieza);
            }
        }
    }
}
