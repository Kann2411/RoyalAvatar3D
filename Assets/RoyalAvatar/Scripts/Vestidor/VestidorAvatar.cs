using System;
using System.Linq;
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
        /// <summary>Forma de los peinados que los aplasta a la altura de un gorro o una corona.</summary>
        public const string FormaBajoGorro = "Bajo_Gorro";

        static readonly int ColorBase = Shader.PropertyToID("_BaseColor");

        [SerializeField] MedidaCabeza cabeza = new MedidaCabeza();
        // Guardado al armar: con el personaje oculto, el Animator todavía no conoce sus huesos.
        [SerializeField] Transform huesoCabeza;
        [SerializeField] string personaje;
        [SerializeField] SkinnedMeshRenderer piel;
        [Tooltip("Lo que lleva puesto un avatar recién creado.")]
        [SerializeField] PiezaVestidor[] porDefecto = Array.Empty<PiezaVestidor>();
        [Tooltip("El pelo viene en blanco y se tiñe con este color.")]
        [SerializeField] Color colorPelo = Color.white;

        Mesh pielCompleta;
        Mesh pielRecortada;

        readonly Dictionary<Ranura, (PiezaVestidor pieza, GameObject objeto)> puestas =
            new Dictionary<Ranura, (PiezaVestidor, GameObject)>();

        public MedidaCabeza Cabeza => cabeza;

        public Transform HuesoCabeza => huesoCabeza;

        public SkinnedMeshRenderer Piel => piel;

        public void Preparar(string nombre, SkinnedMeshRenderer mallaCuerpo, Transform hueso, MedidaCabeza medida,
            PiezaVestidor[] ropaInicial, Color pelo)
        {
            personaje = nombre;
            piel = mallaCuerpo;
            huesoCabeza = hueso;
            cabeza = medida;
            porDefecto = ropaInicial;
            colorPelo = pelo;
        }

        /// <summary>Color del pelo. Se mantiene al cambiar de peinado.</summary>
        public Color ColorPelo
        {
            get => colorPelo;
            set
            {
                colorPelo = value;
                Tenir();
            }
        }

        // Un material con este nombre se reemplaza por el de la piel del cuerpo (orejas de elfo): así
        // toma el mismo tono. La pieza usa la UV de la piel que tiene debajo.
        public const string MaterialPiel = "Piel";
        // Las barbas con este material toman el color del pelo; las blancas de Navidad usan otro.
        public const string MaterialBarba = "Barba";
        // De un peinado solo se tiñe este material: la gomita y la vincha conservan su color.
        public const string MaterialPelo = "Pelo";

        Material[] ConPiel(Material[] materiales) =>
            materiales.Select(m => m != null && m.name == MaterialPiel ? piel.sharedMaterial : m).ToArray();

        void Tenir()
        {
            var tinte = new MaterialPropertyBlock();
            tinte.SetColor(ColorBase, colorPelo);
            var pelo = ObjetoEn(Ranura.Pelo);
            if (pelo != null)
            {
                var render = pelo.GetComponent<Renderer>();
                var materiales = render.sharedMaterials;
                if (materiales.Length == 1) render.SetPropertyBlock(tinte);
                else
                    for (int i = 0; i < materiales.Length; i++)
                        if (materiales[i] != null && materiales[i].name == MaterialPelo) render.SetPropertyBlock(tinte, i);
            }

            var barba = PiezaEn(Ranura.Barba);
            var tela = barba != null && barba.ancla == Ancla.Tela ? barba.TelaDe(personaje) : null;
            if (tela != null)
            {
                var renderBarba = ObjetoEn(Ranura.Barba).GetComponent<Renderer>();
                if (tela.materiales.Any(m => m != null && m.name == MaterialBarba)) renderBarba.SetPropertyBlock(tinte);
                else renderBarba.SetPropertyBlock(null);
            }

            // Si el cuerpo cambió de material (tono de piel), las piezas con piel lo siguen.
            foreach (var puesta in puestas.Values)
            {
                if (puesta.pieza.ancla != Ancla.Tela) continue;
                var t = puesta.pieza.TelaDe(personaje);
                if (t != null && t.materiales.Any(m => m != null && m.name == MaterialPiel))
                    puesta.objeto.GetComponent<Renderer>().sharedMaterials = ConPiel(t.materiales);
            }
        }

        void Awake() => Iniciar();

        // Al personaje oculto también se le puede cambiar la ropa, antes de su Awake.
        void Iniciar()
        {
            if (pielCompleta != null) return;
            pielCompleta = piel.sharedMesh;
            piel.quality = SkinQuality.Bone4;
            foreach (var pieza in porDefecto) Poner(pieza);
        }

        void OnDestroy()
        {
            if (pielRecortada != null) Destroy(pielRecortada);
        }

        public string Personaje => personaje;

        public bool PuedePoner(PiezaVestidor pieza) => pieza != null && pieza.SirveA(personaje);

        public PiezaVestidor PiezaEn(Ranura ranura) => puestas.TryGetValue(ranura, out var p) ? p.pieza : null;

        public GameObject ObjetoEn(Ranura ranura) => puestas.TryGetValue(ranura, out var p) ? p.objeto : null;

        /// <summary>Pone la pieza en su ranura, sacando la que hubiera.</summary>
        public GameObject Poner(PiezaVestidor pieza)
        {
            if (pieza == null) throw new ArgumentNullException(nameof(pieza));
            Iniciar();
            // Se arma la nueva antes de sacar la anterior: si algo falla, el avatar no queda desnudo.
            var objeto = pieza.ancla == Ancla.Tela ? CrearTela(pieza) : CrearRigida(pieza);
            Sacar(pieza.ranura);
            puestas[pieza.ranura] = (pieza, objeto);
            ActualizarCuerpo();
            return objeto;
        }

        GameObject CrearTela(PiezaVestidor pieza)
        {
            var tela = pieza.TelaDe(personaje);
            if (tela == null || tela.malla == null)
                throw new ArgumentException($"{pieza.name} no tiene versión para {personaje}.");

            var objeto = new GameObject(pieza.name) { layer = piel.gameObject.layer };
            objeto.transform.SetParent(piel.transform.parent, false);
            objeto.transform.localPosition = piel.transform.localPosition;
            objeto.transform.localRotation = piel.transform.localRotation;
            objeto.transform.localScale = piel.transform.localScale;

            var malla = objeto.AddComponent<SkinnedMeshRenderer>();
            malla.sharedMesh = tela.malla;
            malla.sharedMaterials = ConPiel(tela.materiales);
            malla.bones = piel.bones;
            malla.rootBone = piel.rootBone;
            malla.localBounds = piel.localBounds;
            // Con dos huesos por vértice, que es lo normal en web y celulares, la tela se arruga en las axilas.
            malla.quality = SkinQuality.Bone4;
            return objeto;
        }

        GameObject CrearRigida(PiezaVestidor pieza)
        {
            if (pieza.modelo == null) throw new ArgumentException($"{pieza.name} no tiene modelo.");
            var hueso = huesoCabeza;
            if (hueso == null) throw new InvalidOperationException($"{name} no tiene hueso de la cabeza.");
            if (!cabeza.Valida) throw new InvalidOperationException($"{name} no tiene la cabeza medida.");

            var objeto = Instantiate(pieza.modelo, hueso, false);
            objeto.name = pieza.name;
            foreach (var t in objeto.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = hueso.gameObject.layer;
            Calzar(objeto.transform, pieza);
            return objeto;
        }

        public void Quitar(Ranura ranura)
        {
            Iniciar();
            Sacar(ranura);
            ActualizarCuerpo();
        }

        void Sacar(Ranura ranura)
        {
            if (!puestas.TryGetValue(ranura, out var puesta)) return;
            puestas.Remove(ranura);
            if (puesta.objeto != null)
            {
                // Destroy recién actúa al final del cuadro.
                puesta.objeto.SetActive(false);
                Destroy(puesta.objeto);
            }
        }

        /// <summary>Deja de dibujar la piel que queda debajo de la ropa y pasa las formas del cuerpo a la tela.</summary>
        void ActualizarCuerpo()
        {
            var tapado = new HashSet<int>();
            foreach (var puesta in puestas.Values)
                if (puesta.pieza.ancla == Ancla.Tela) tapado.UnionWith(puesta.pieza.TelaDe(personaje).tapados);

            var anterior = pielRecortada;
            pielRecortada = tapado.Count > 0 ? Recortar(pielCompleta, tapado) : null;
            piel.sharedMesh = pielRecortada != null ? pielRecortada : pielCompleta;
            if (anterior != null) Destroy(anterior);

            var cuerpo = GetComponent<CuerpoAvatar>();
            if (cuerpo != null) cuerpo.AplicarFormas();

            AplastarPelo();
            Tenir();
        }

        void AplastarPelo()
        {
            var pelo = ObjetoEn(Ranura.Pelo);
            if (pelo == null) return;
            var malla = pelo.GetComponent<SkinnedMeshRenderer>();
            int forma = CuerpoAvatar.IndiceForma(malla.sharedMesh, FormaBajoGorro);
            if (forma < 0) return;
            var gorro = PiezaEn(Ranura.Cabeza);
            malla.SetBlendShapeWeight(forma, gorro != null && gorro.aplastaPelo ? 100f : 0f);
        }

        static Mesh Recortar(Mesh completa, HashSet<int> tapado)
        {
            var malla = Instantiate(completa);
            malla.name = completa.name + " vestido";
            for (int s = 0; s < completa.subMeshCount; s++)
            {
                var todos = completa.GetTriangles(s);
                var visibles = new List<int>(todos.Length);
                for (int i = 0; i < todos.Length; i += 3)
                {
                    if (tapado.Contains(todos[i]) && tapado.Contains(todos[i + 1]) && tapado.Contains(todos[i + 2])) continue;
                    visibles.Add(todos[i]);
                    visibles.Add(todos[i + 1]);
                    visibles.Add(todos[i + 2]);
                }
                malla.SetTriangles(visibles, s, false);
            }
            return malla;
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
