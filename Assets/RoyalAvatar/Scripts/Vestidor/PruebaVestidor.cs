using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Para probar el vestidor en la escena: V pone o saca la corona, R la remera, T el pantalón y Z las
    /// zapatillas, en los dos personajes, así la ropa sigue puesta al cambiar con C. L cambia el peinado y
    /// K el color del pelo, solo en el personaje que se ve.
    /// </summary>
    public class PruebaVestidor : MonoBehaviour
    {
        [SerializeField] PiezaVestidor corona;
        [SerializeField] PiezaVestidor remera;
        [SerializeField] PiezaVestidor pantalon;
        [SerializeField] PiezaVestidor zapatillas;
        [Tooltip("La tecla L los recorre en orden y después deja la cabeza sin pelo.")]
        [SerializeField] PiezaVestidor[] peinados = new PiezaVestidor[0];
        [SerializeField] Color[] coloresPelo = new Color[0];

        void Update()
        {
            var teclado = Keyboard.current;
            var mando = Gamepad.current;
            if ((teclado != null && teclado.vKey.wasPressedThisFrame) ||
                (mando != null && mando.leftShoulder.wasPressedThisFrame)) Alternar(corona);
            if ((teclado != null && teclado.rKey.wasPressedThisFrame) ||
                (mando != null && mando.rightShoulder.wasPressedThisFrame)) Alternar(remera);
            if (teclado == null) return;
            if (teclado.tKey.wasPressedThisFrame) Alternar(pantalon);
            if (teclado.zKey.wasPressedThisFrame) Alternar(zapatillas);
            if (teclado.lKey.wasPressedThisFrame) OtroPeinado();
            if (teclado.kKey.wasPressedThisFrame) OtroColor();
        }

        void Alternar(PiezaVestidor pieza)
        {
            // Se decide por el personaje a la vista, para que los dos queden iguales.
            bool sacar = GetComponentInChildren<VestidorAvatar>().PiezaEn(pieza.ranura) == pieza;
            foreach (var vestidor in GetComponentsInChildren<VestidorAvatar>(true))
            {
                if (sacar) vestidor.Quitar(pieza.ranura);
                else vestidor.Poner(pieza);
            }
        }

        void OtroPeinado()
        {
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            // Sin pelo da -1, y sigue el primero.
            int siguiente = System.Array.IndexOf(peinados, vestidor.PiezaEn(Ranura.Pelo)) + 1;
            if (siguiente < peinados.Length) vestidor.Poner(peinados[siguiente]);
            else vestidor.Quitar(Ranura.Pelo);
        }

        void OtroColor()
        {
            if (coloresPelo.Length == 0) return;
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            vestidor.ColorPelo = coloresPelo[(System.Array.IndexOf(coloresPelo, vestidor.ColorPelo) + 1) % coloresPelo.Length];
        }
    }
}
