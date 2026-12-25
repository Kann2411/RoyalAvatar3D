using System;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RoyalGames.Mundo.EditorTools
{
    /// <summary>
    /// Prepara lo necesario para cambiar el cuerpo de los avatares: importa las blend shapes de los FBX,
    /// configura las máscaras de piel y le pone CuerpoAvatar a cada personaje y el panel de prueba al jugador.
    /// Lo llama ArmarProyecto.
    /// </summary>
    public static class ArmarCuerpo
    {
        const string Carpeta = "Assets/RoyalAvatar/Cuerpo";
        const string RutaShader = Carpeta + "/TenirPiel.shader";

        // Por nombre de personaje: máscara de piel y color medio de la piel en su textura (medido en la textura).
        static readonly (string personaje, string mascara, string pielOriginal)[] Pieles =
        {
            ("Mujer", "piel_mujer_mascara", "#BE886A"),
            ("Hombre", "piel_mascara", "#B98162")
        };

        static readonly string[] Formas =
            { CuerpoAvatar.FormaGordo, CuerpoAvatar.FormaDelgado, CuerpoAvatar.FormaMusculoso };

        /// <summary>Se llama antes de reimportar el FBX con malla.</summary>
        public static void PrepararModelo(ModelImporter importador)
        {
            importador.importBlendShapes = true;
            // El FBX trae solo el movimiento de los vértices: Unity calcula cómo cambia la luz.
            importador.importBlendShapeNormals = ModelImporterNormals.Calculate;
        }

        /// <summary>Revisa que el modelo importado tenga las tres formas.</summary>
        public static void RevisarModelo(string rutaModelo)
        {
            var malla = AssetDatabase.LoadAllAssetsAtPath(rutaModelo).OfType<Mesh>().FirstOrDefault();
            foreach (var forma in Formas)
                if (CuerpoAvatar.IndiceForma(malla, forma) < 0)
                    throw new Exception($"{rutaModelo} no trae la forma {forma}.");
        }

        public static void Agregar(GameObject jugador)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(RutaShader);
            if (shader == null) throw new Exception("No se encontró " + RutaShader);

            foreach (var animador in jugador.GetComponentsInChildren<Animator>(true))
            {
                var ficha = Pieles.FirstOrDefault(p => p.personaje == animador.gameObject.name);
                if (ficha.personaje == null) throw new Exception("No hay máscara de piel para " + animador.gameObject.name);

                var cuerpo = animador.gameObject.GetComponent<CuerpoAvatar>();
                if (cuerpo == null) cuerpo = animador.gameObject.AddComponent<CuerpoAvatar>();
                var serializado = new SerializedObject(cuerpo);
                serializado.FindProperty("piel").objectReferenceValue =
                    animador.GetComponentInChildren<SkinnedMeshRenderer>(true);
                serializado.FindProperty("mascaraPiel").objectReferenceValue = Mascara(ficha.mascara);
                serializado.FindProperty("shaderTenir").objectReferenceValue = shader;
                ColorUtility.TryParseHtmlString(ficha.pielOriginal, out var color);
                serializado.FindProperty("pielOriginal").colorValue = color;
                serializado.ApplyModifiedPropertiesWithoutUndo();
            }

            if (jugador.GetComponent<PanelCuerpo>() == null) jugador.AddComponent<PanelCuerpo>();
        }

        static Texture2D Mascara(string nombre)
        {
            string ruta = $"{Carpeta}/{nombre}.png";
            var importador = (TextureImporter)AssetImporter.GetAtPath(ruta);
            if (importador == null) throw new Exception("No se encontró " + ruta);
            // Es un dato (cuánta piel hay), no un color: sin corrección de gamma.
            if (importador.sRGBTexture || importador.mipmapEnabled)
            {
                importador.sRGBTexture = false;
                importador.mipmapEnabled = false;
                importador.alphaSource = TextureImporterAlphaSource.None;
                importador.SaveAndReimport();
            }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }
    }
}
