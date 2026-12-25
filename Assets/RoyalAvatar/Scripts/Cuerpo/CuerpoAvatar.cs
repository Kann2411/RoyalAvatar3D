using System;
using UnityEngine;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Lo que el jugador eligió para su cuerpo. Es lo que se guarda en el back y se manda a los demás jugadores.
    /// </summary>
    [Serializable]
    public class DatosCuerpo
    {
        /// <summary>Escala de todo el cuerpo: 1 = 1,75 m. Va de 0,9 a 1,1.</summary>
        public float altura = 1f;
        /// <summary>De -1 (delgado) a 1 (gordo). 0 es el cuerpo original.</summary>
        public float peso;
        /// <summary>De 0 a 1.</summary>
        public float musculo;
        /// <summary>Color de piel en hexadecimal, por ejemplo #9A6446. Vacío = el original del modelo.</summary>
        public string piel = "";

        public DatosCuerpo Copia() => (DatosCuerpo)MemberwiseClone();
    }

    /// <summary>
    /// Aplica altura, peso, músculo y color de piel a un avatar. Las formas se buscan por nombre en todas
    /// las mallas hijas, así que una prenda que traiga las mismas blend shapes sigue al cuerpo sola.
    /// </summary>
    public class CuerpoAvatar : MonoBehaviour
    {
        public const float AlturaMinima = 0.9f;
        public const float AlturaMaxima = 1.1f;
        public const float AlturaBase = 1.75f;

        public const string FormaGordo = "Cuerpo_Gordo";
        public const string FormaDelgado = "Cuerpo_Delgado";
        public const string FormaMusculoso = "Cuerpo_Musculoso";

        [SerializeField] SkinnedMeshRenderer piel;
        [Tooltip("Blanco donde hay piel y negro en la ropa, los ojos y el resto.")]
        [SerializeField] Texture2D mascaraPiel;
        [SerializeField] Shader shaderTenir;
        [Tooltip("Color medio de la piel en la textura original.")]
        [SerializeField] Color pielOriginal = new Color(0.73f, 0.51f, 0.38f);
        [Tooltip("Grados que se separan los brazos con el peso al máximo, para que no se metan en el cuerpo.")]
        [SerializeField] float abrirBrazos = 10f;
        [SerializeField] DatosCuerpo datos = new DatosCuerpo();

        Transform brazoIzquierdo;
        Transform brazoDerecho;
        Material materialPiel;
        Texture texturaOriginal;
        RenderTexture texturaTenida;
        Material tenir;

        public DatosCuerpo Datos => datos.Copia();
        public Color PielOriginal => pielOriginal;
        public SkinnedMeshRenderer Piel => piel;
        public float Altura => datos.altura;

        void Awake()
        {
            if (piel == null) piel = GetComponentInChildren<SkinnedMeshRenderer>();
        }

        void Start()
        {
            var animador = GetComponent<Animator>();
            if (animador != null && animador.isHuman)
            {
                brazoIzquierdo = animador.GetBoneTransform(HumanBodyBones.LeftUpperArm);
                brazoDerecho = animador.GetBoneTransform(HumanBodyBones.RightUpperArm);
            }
            Aplicar(datos);
        }

        // Después de que el Animator puso la pose del cuadro.
        void LateUpdate()
        {
            if (datos.peso <= 0f) return;
            Abrir(brazoIzquierdo, -1f);
            Abrir(brazoDerecho, 1f);
        }

        void Abrir(Transform brazo, float lado)
        {
            if (brazo == null || brazo.childCount == 0) return;
            // Con el brazo levantado no hace falta: se abre solo en la medida en que cuelga.
            float cuelga = Mathf.Clamp01(-(brazo.GetChild(0).position - brazo.position).normalized.y);
            float grados = abrirBrazos * datos.peso * cuelga * lado;
            brazo.rotation = Quaternion.AngleAxis(grados, transform.forward) * brazo.rotation;
        }

        /// <summary>Cambia el cuerpo. Los valores fuera de rango se recortan.</summary>
        public void Aplicar(DatosCuerpo nuevos)
        {
            datos = nuevos?.Copia() ?? new DatosCuerpo();
            datos.altura = Mathf.Clamp(datos.altura, AlturaMinima, AlturaMaxima);
            datos.peso = Mathf.Clamp(datos.peso, -1f, 1f);
            datos.musculo = Mathf.Clamp01(datos.musculo);

            transform.localScale = Vector3.one * datos.altura;
            AplicarFormas();
            AplicarPiel();
        }

        /// <summary>Vuelve a copiar las formas, por ejemplo después de ponerle una prenda.</summary>
        public void AplicarFormas()
        {
            foreach (var malla in GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                Poner(malla, FormaGordo, Mathf.Max(datos.peso, 0f));
                Poner(malla, FormaDelgado, Mathf.Max(-datos.peso, 0f));
                Poner(malla, FormaMusculoso, datos.musculo);
            }
        }

        public static int IndiceForma(Mesh malla, string forma)
        {
            if (malla == null) return -1;
            int indice = malla.GetBlendShapeIndex(forma);
            if (indice >= 0) return indice;
            // Según el programa que exportó el FBX, el nombre puede venir como "algo.Cuerpo_Gordo".
            for (int i = 0; i < malla.blendShapeCount; i++)
                if (malla.GetBlendShapeName(i).EndsWith("." + forma, StringComparison.Ordinal)) return i;
            return -1;
        }

        static void Poner(SkinnedMeshRenderer malla, string forma, float valor)
        {
            int indice = IndiceForma(malla.sharedMesh, forma);
            if (indice >= 0) malla.SetBlendShapeWeight(indice, valor * 100f);
        }

        // ---------- Color de piel ----------

        void AplicarPiel()
        {
            if (piel == null) return;
            if (materialPiel == null)
            {
                materialPiel = piel.material;
                texturaOriginal = materialPiel.GetTexture("_BaseMap");
            }

            Color color = default;
            bool original = string.IsNullOrEmpty(datos.piel) ||
                            !ColorUtility.TryParseHtmlString(datos.piel, out color) ||
                            Cerca(color, pielOriginal);
            if (original || mascaraPiel == null || shaderTenir == null || texturaOriginal == null)
            {
                materialPiel.SetTexture("_BaseMap", texturaOriginal);
                return;
            }

            if (tenir == null) tenir = new Material(shaderTenir) { hideFlags = HideFlags.HideAndDontSave };
            if (texturaTenida == null)
            {
                texturaTenida = new RenderTexture(texturaOriginal.width, texturaOriginal.height, 0,
                    RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
                {
                    useMipMap = true,
                    autoGenerateMips = true,
                    anisoLevel = 4,
                    name = name + " piel"
                };
            }

            // Con espacio de color lineal el shader recibe la textura en lineal: los colores van igual.
            bool lineal = QualitySettings.activeColorSpace == ColorSpace.Linear;
            tenir.SetTexture("_Mascara", mascaraPiel);
            tenir.SetVector("_Elegido", lineal ? color.linear : color);
            tenir.SetVector("_Original", lineal ? pielOriginal.linear : pielOriginal);
            Graphics.Blit(texturaOriginal, texturaTenida, tenir);
            materialPiel.SetTexture("_BaseMap", texturaTenida);
        }

        static bool Cerca(Color a, Color b) =>
            Mathf.Abs(a.r - b.r) + Mathf.Abs(a.g - b.g) + Mathf.Abs(a.b - b.b) < 0.01f;

        void OnDestroy()
        {
            if (texturaTenida != null) texturaTenida.Release();
            Destroy(texturaTenida);
            Destroy(tenir);
            Destroy(materialPiel);
        }
    }
}
