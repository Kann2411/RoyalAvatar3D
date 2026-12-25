using System;
using System.Collections.Generic;
using UnityEngine;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Medidas de la cabeza en la pose original del modelo, tomadas por ArmarVestidor.
    /// El espacio es el del objeto del avatar: Y hacia arriba y Z hacia el frente.
    /// </summary>
    [Serializable]
    public class MedidaCabeza
    {
        // Pasa un punto del espacio del avatar al espacio del hueso de la cabeza.
        public Matrix4x4 cabezaDesdeAvatar = Matrix4x4.identity;
        // Altura de la coronilla.
        public float coronilla;
        // Distancia entre cortes, bajando desde la coronilla.
        public float paso = 0.005f;
        // Un corte horizontal de la cabeza por cada paso: centro X, centro Z, medio ancho y medio largo.
        public Vector4[] cortes = Array.Empty<Vector4>();

        public bool Valida => cortes != null && cortes.Length > 0;

        public Vector4 Corte(float profundidad) =>
            cortes[Mathf.Clamp(Mathf.RoundToInt(profundidad / paso), 0, cortes.Length - 1)];
    }

    /// <summary>
    /// Pone y saca prendas y accesorios 3D en un avatar. Va en el mismo objeto que su Animator.
    /// </summary>
    [RequireComponent(typeof(Animator))]
    public class VestidorAvatar : MonoBehaviour
    {
        [SerializeField] MedidaCabeza cabeza = new MedidaCabeza();
        // Guardado al armar: con el personaje oculto, el Animator todavía no conoce sus huesos.
        [SerializeField] Transform huesoCabeza;

        readonly Dictionary<Ranura, (PiezaVestidor pieza, GameObject objeto)> puestas =
            new Dictionary<Ranura, (PiezaVestidor, GameObject)>();

        public MedidaCabeza Cabeza => cabeza;

        public Transform HuesoCabeza => huesoCabeza;

        public void Medir(Transform hueso, MedidaCabeza medida)
        {
            huesoCabeza = hueso;
            cabeza = medida;
        }

        public PiezaVestidor PiezaEn(Ranura ranura) => puestas.TryGetValue(ranura, out var p) ? p.pieza : null;

        public GameObject ObjetoEn(Ranura ranura) => puestas.TryGetValue(ranura, out var p) ? p.objeto : null;

        /// <summary>Pone la pieza en su ranura, sacando la que hubiera.</summary>
        public GameObject Poner(PiezaVestidor pieza)
        {
            if (pieza == null || pieza.modelo == null) throw new ArgumentException("La pieza no tiene modelo.");
            Quitar(pieza.ranura);

            var hueso = huesoCabeza;
            if (hueso == null) throw new InvalidOperationException($"{name} no tiene hueso de la cabeza.");
            if (!cabeza.Valida) throw new InvalidOperationException($"{name} no tiene la cabeza medida.");

            var objeto = Instantiate(pieza.modelo, hueso, false);
            objeto.name = pieza.name;
            foreach (var t in objeto.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = hueso.gameObject.layer;
            Calzar(objeto.transform, pieza);
            puestas[pieza.ranura] = (pieza, objeto);
            return objeto;
        }

        public void Quitar(Ranura ranura)
        {
            if (!puestas.TryGetValue(ranura, out var puesta)) return;
            puestas.Remove(ranura);
            if (puesta.objeto != null) Destroy(puesta.objeto);
        }

        /// <summary>Ubica la pieza alrededor de la cabeza, a la altura y con el ancho que le tocan.</summary>
        void Calzar(Transform objeto, PiezaVestidor pieza)
        {
            var corte = cabeza.Corte(pieza.hundimiento);
            float anchoX = corte.z + pieza.holgura;
            float anchoZ = corte.w + pieza.holgura;
            var enAvatar = Matrix4x4.TRS(
                new Vector3(corte.x, cabeza.coronilla - pieza.hundimiento, corte.y),
                Quaternion.Euler(-pieza.inclinacion, 0f, 0f),
                new Vector3(anchoX, (anchoX + anchoZ) / 2f, anchoZ) / pieza.radioInterior);

            var enHueso = cabeza.cabezaDesdeAvatar * enAvatar;
            Vector3 x = enHueso.GetColumn(0), y = enHueso.GetColumn(1), z = enHueso.GetColumn(2);
            objeto.localPosition = enHueso.GetColumn(3);
            objeto.localRotation = Quaternion.LookRotation(z, y);
            objeto.localScale = new Vector3(x.magnitude, y.magnitude, z.magnitude);
        }
    }
}
