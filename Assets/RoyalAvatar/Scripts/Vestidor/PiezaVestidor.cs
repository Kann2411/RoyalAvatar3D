using UnityEngine;

namespace RoyalGames.Mundo
{
    /// <summary>Lugar del cuerpo que ocupa una pieza. Una pieza nueva en la misma ranura reemplaza a la anterior.</summary>
    public enum Ranura
    {
        Cabeza,
        Cara,
        Orejas,
        Cuello,
        Torso,
        Piernas,
        Pies,
        ManoDerecha,
        ManoIzquierda
    }

    /// <summary>Cómo se calza una pieza rígida sobre el cuerpo.</summary>
    public enum Ancla
    {
        // Rodea la cabeza a cierta profundidad desde la coronilla: coronas, gorros, vinchas.
        Coronilla
    }

    /// <summary>
    /// Una prenda o accesorio 3D del vestidor. Las piezas rígidas se cuelgan de un hueso y se
    /// ajustan solas a la medida de cada cabeza, así que un mismo modelo sirve para hombre y mujer.
    /// </summary>
    [CreateAssetMenu(menuName = "RoyalGames/Pieza del vestidor")]
    public class PiezaVestidor : ScriptableObject
    {
        [Tooltip("La misma clave que usa el inventario del back para esta pieza.")]
        public string clave;
        public Ranura ranura = Ranura.Cabeza;
        public Ancla ancla = Ancla.Coronilla;
        public GameObject modelo;

        [Header("Calce en la cabeza")]
        [Tooltip("Radio interior de la base del modelo, en metros, tal como viene en el FBX.")]
        public float radioInterior = 0.1f;
        [Tooltip("Cuánto baja la base desde la coronilla, en metros.")]
        public float hundimiento = 0.06f;
        [Tooltip("Espacio entre la cabeza y la pieza, en metros.")]
        public float holgura = 0.004f;
        [Tooltip("Grados que se inclina hacia atrás: el frente queda un poco más alto.")]
        public float inclinacion = 5f;
    }
}
