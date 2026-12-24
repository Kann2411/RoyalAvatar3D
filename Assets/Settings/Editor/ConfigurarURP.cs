using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoyalGames.Mundo.EditorTools
{
    /// <summary>
    /// Crea el asset de URP y su renderer en Assets/Settings y los asigna en Graphics y en
    /// todos los niveles de Quality. Si ya existen, solo los vuelve a asignar.
    /// </summary>
    public static class ConfigurarURP
    {
        const string Carpeta = "Assets/Settings";
        const string RutaRenderer = Carpeta + "/URP-Renderer.asset";
        const string RutaPipeline = Carpeta + "/URP.asset";

        [MenuItem("RoyalGames/Configurar URP")]
        public static void Configurar()
        {
            var renderer = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(RutaRenderer);
            if (renderer == null)
            {
                renderer = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(renderer, RutaRenderer);
            }
#if !UNITY_6000_0_OR_NEWER
            // En URP 14 el renderer guarda sus shaders y el PostProcessData; creado por
            // script quedan vacíos hasta que se recargan desde el paquete.
            // Al cargarse ya puede haberlos recargado en memoria sin marcarlo sucio: se
            // marca siempre para que queden guardados en el archivo.
            ResourceReloader.TryReloadAllNullIn(renderer, UniversalRenderPipelineAsset.packagePath);
            if (renderer.postProcessData == null)
                renderer.postProcessData = AssetDatabase.LoadAssetAtPath<PostProcessData>(
                    UniversalRenderPipelineAsset.packagePath + "/Runtime/Data/PostProcessData.asset");
            EditorUtility.SetDirty(renderer);
#endif

            var pipeline = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(RutaPipeline);
            if (pipeline == null)
            {
                pipeline = UniversalRenderPipelineAsset.Create(renderer);
                AssetDatabase.CreateAsset(pipeline, RutaPipeline);
            }

            // Sombras suaves y más definidas: con los valores por defecto la sombra del
            // avatar sale escalonada.
            pipeline.shadowDistance = 30f;
            pipeline.shadowCascadeCount = 2;
            pipeline.msaaSampleCount = 4;
            var datos = new SerializedObject(pipeline);
            var suaves = datos.FindProperty("m_SoftShadowsSupported");
            if (suaves != null) suaves.boolValue = true;
            var resolucion = datos.FindProperty("m_MainLightShadowmapResolution");
            if (resolucion != null) resolucion.intValue = 4096;
            datos.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(pipeline);

            GraphicsSettings.defaultRenderPipeline = pipeline;
            int actual = QualitySettings.GetQualityLevel();
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = pipeline;
            }
            QualitySettings.SetQualityLevel(actual, false);

            PlayerSettings.colorSpace = ColorSpace.Linear;
            AssetDatabase.SaveAssets();
            Debug.Log("[RoyalGames] URP configurado: " + RutaPipeline);
        }
    }
}
