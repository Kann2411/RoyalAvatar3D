using System;
using System.Linq;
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
        ManoIzquierda,
        // Las nuevas van siempre al final: las piezas guardan la ranura por número.
        Pelo,
        Barba,
        // Lo que va en la boca, como el bastón de caramelo.
        Boca,
        // Camperas y sacos: van encima de la remera.
        Abrigo
    }

    /// <summary>Cómo se sujeta una pieza al cuerpo.</summary>
    public enum Ancla
    {
        // Rodea la cabeza a cierta profundidad desde la coronilla: coronas, gorros, vinchas.
        Coronilla,
        // Se dobla con el cuerpo y sigue sus formas: remeras, pantalones, medias. También el pelo.
        Tela
    }

    /// <summary>
    /// Una pieza de tela ya preparada para el cuerpo de un personaje. La genera ArmarVestidor:
    /// usa los mismos huesos, en el mismo orden, que la malla del cuerpo.
    /// </summary>
    [Serializable]
    public class TelaPersonaje
    {
        public string personaje;
        public Mesh malla;
        public Material[] materiales;
        // Vértices del cuerpo que la tela tapa del todo (el pelo no tapa ninguno). No se dibujan, así la piel no la atraviesa.
        [HideInInspector] public int[] tapados;
    }

    /// <summary>
    /// Una prenda o accesorio 3D del vestidor. Las piezas rígidas se cuelgan de un hueso y se
    /// ajustan solas a la medida de cada cabeza, así que un mismo modelo sirve para hombre y mujer.
    /// Las de tela tienen una malla por personaje.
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
        [Tooltip("El pelo se aplasta debajo de la pieza: gorros y coronas. No hace falta en una vincha.")]
        public bool aplastaPelo = true;

        [Header("Tela")]
        public TelaPersonaje[] telas = Array.Empty<TelaPersonaje>();

        public TelaPersonaje TelaDe(string personaje) => telas.FirstOrDefault(t => t.personaje == personaje);

        /// <summary>
        /// Si el personaje se la puede poner. Las piezas rígidas les van a todos; una tela, solo a los que
        /// tienen versión (las remeras de hombre y de mujer del vestidor 2D son distintas).
        /// </summary>
        public bool SirveA(string personaje) => ancla != Ancla.Tela || TelaDe(personaje) != null;
    }
}
