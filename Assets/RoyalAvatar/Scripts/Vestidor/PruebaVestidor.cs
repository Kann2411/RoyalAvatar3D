using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Para probar el vestidor en la escena: V pone o saca la corona, R la remera, T el pantalón y Z las
    /// zapatillas, en los dos personajes, así la ropa sigue puesta al cambiar con C. L cambia el peinado y
    /// K el color del pelo, solo en el personaje que se ve. Y pasa a la remera siguiente del vestidor 2D,
    /// también solo en el que se ve: las de hombre y las de mujer son distintas. U recorre los gorros y gorras,
    /// I los lentes, barbas, máscaras y demás, en los dos personajes. O recorre las prendas de la tanda 3
    /// (musculosas, tops, camisas, camperas, cadenas, bufanda) que tiene el personaje que se ve.
    /// </summary>
    public class PruebaVestidor : MonoBehaviour
    {
        [SerializeField] PiezaVestidor corona;
        [SerializeField] PiezaVestidor remera;
        [Tooltip("La tecla Y recorre las del personaje que se ve y después vuelve a la remera básica.")]
        [SerializeField] PiezaVestidor[] remeras = new PiezaVestidor[0];
        [SerializeField] PiezaVestidor[] accesorios = new PiezaVestidor[0];
        [SerializeField] PiezaVestidor[] prendas = new PiezaVestidor[0];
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
            if (teclado.yKey.wasPressedThisFrame) OtraRemera();
            if (teclado.uKey.wasPressedThisFrame) OtroAccesorio(true);
            if (teclado.iKey.wasPressedThisFrame) OtroAccesorio(false);
            if (teclado.oKey.wasPressedThisFrame) OtraPrenda();
        }

        void OtraPrenda()
        {
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            var suyas = System.Array.FindAll(prendas, vestidor.PuedePoner);
            if (suyas.Length == 0) return;
            int actual = System.Array.FindIndex(suyas, p => vestidor.PiezaEn(p.ranura) == p);
            if (actual >= 0)
            {
                // Lo de Torso vuelve a la remera básica; lo demás se saca.
                if (suyas[actual].ranura == Ranura.Torso && remera != null) vestidor.Poner(remera);
                else vestidor.Quitar(suyas[actual].ranura);
            }
            if (actual + 1 < suyas.Length) vestidor.Poner(suyas[actual + 1]);
        }

        void Alternar(PiezaVestidor pieza)
        {
            // Se decide por el personaje a la vista, para que los dos queden iguales.
            bool sacar = GetComponentInChildren<VestidorAvatar>().PiezaEn(pieza.ranura) == pieza;
            foreach (var vestidor in GetComponentsInChildren<VestidorAvatar>(true))
            {
                if (sacar) vestidor.Quitar(pieza.ranura);
                else if (vestidor.PuedePoner(pieza)) vestidor.Poner(pieza);
            }
        }

        void OtroPeinado()
        {
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            // Sin pelo da -1, y sigue el primero.
            var suyos = System.Array.FindAll(peinados, vestidor.PuedePoner);
            int siguiente = System.Array.IndexOf(suyos, vestidor.PiezaEn(Ranura.Pelo)) + 1;
            if (siguiente < suyos.Length) vestidor.Poner(suyos[siguiente]);
            else vestidor.Quitar(Ranura.Pelo);
        }

        void OtraRemera()
        {
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            var suyas = System.Array.FindAll(remeras, vestidor.PuedePoner);
            int siguiente = System.Array.IndexOf(suyas, vestidor.PiezaEn(Ranura.Torso)) + 1;
            if (siguiente < suyas.Length) vestidor.Poner(suyas[siguiente]);
            else if (remera != null) vestidor.Poner(remera);
        }

        void OtroAccesorio(bool cabeza)
        {
            var lista = System.Array.FindAll(accesorios, a => (a.ranura == Ranura.Cabeza) == cabeza);
            if (lista.Length == 0) return;
            var visto = GetComponentInChildren<VestidorAvatar>();
            int actual = System.Array.FindIndex(lista, a => visto.PiezaEn(a.ranura) == a);
            int siguiente = actual + 1;
            foreach (var vestidor in GetComponentsInChildren<VestidorAvatar>(true))
            {
                if (actual >= 0) vestidor.Quitar(lista[actual].ranura);
                if (siguiente < lista.Length && vestidor.PuedePoner(lista[siguiente])) vestidor.Poner(lista[siguiente]);
            }
        }

        void OtroColor()
        {
            if (coloresPelo.Length == 0) return;
            var vestidor = GetComponentInChildren<VestidorAvatar>();
            vestidor.ColorPelo = coloresPelo[(System.Array.IndexOf(coloresPelo, vestidor.ColorPelo) + 1) % coloresPelo.Length];
        }
    }
}
