using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Reflejo real de un espejo plano: antes de dibujar cada cámara, dibuja la sala vista desde el
    /// otro lado del vidrio en una textura, que el material RoyalGames/Espejo muestra. Así el espejo
    /// refleja al avatar y la sala, y el reflejo cambia al mover la cámara.
    /// El vidrio es la cara Z = 0 del objeto, mirando hacia +Z.
    /// </summary>
    [RequireComponent(typeof(Renderer))]
    public class EspejoPlano : MonoBehaviour
    {
        [SerializeField] int resolucion = 720;
        [SerializeField] float separacion = 0.01f;

        static readonly int ParamReflejo = Shader.PropertyToID("_Reflejo");

        Camera reflejo;
        RenderTexture textura;
        Renderer dibujo;
        MaterialPropertyBlock bloque;
        static bool dibujando;

        public RenderTexture Textura => textura;

        void OnEnable()
        {
            dibujo = GetComponent<Renderer>();
            bloque = new MaterialPropertyBlock();
            RenderPipelineManager.beginCameraRendering += Antes;
        }

        void OnDisable()
        {
            RenderPipelineManager.beginCameraRendering -= Antes;
            if (textura != null) { textura.Release(); Destroy(textura); textura = null; }
            if (reflejo != null) Destroy(reflejo.gameObject);
        }

        void Antes(ScriptableRenderContext contexto, Camera camara)
        {
            // Un espejo no dibuja otro reflejo adentro del suyo.
            if (dibujando || camara.cameraType == CameraType.Reflection || camara.cameraType == CameraType.Preview) return;
            if (!dibujo.isVisible && camara.cameraType == CameraType.Game && camara.targetTexture == null) return;

            var normal = transform.forward;
            var punto = transform.position + normal * separacion;
            // La cámara está atrás del vidrio: no hay nada que reflejar.
            if (Vector3.Dot(camara.transform.position - punto, normal) <= 0f) return;

            Preparar(camara);
            float d = -Vector3.Dot(normal, punto);
            var matriz = Reflexion(new Vector4(normal.x, normal.y, normal.z, d));

            reflejo.CopyFrom(camara);
            reflejo.cameraType = CameraType.Reflection;
            reflejo.targetTexture = textura;
            reflejo.worldToCameraMatrix = camara.worldToCameraMatrix * matriz;
            reflejo.transform.position = matriz.MultiplyPoint(camara.transform.position);
            // Se corta todo lo que está detrás del vidrio.
            var corte = PlanoEnCamara(reflejo, punto, normal);
            reflejo.projectionMatrix = camara.CalculateObliqueMatrix(corte);
            reflejo.cullingMatrix = reflejo.projectionMatrix * reflejo.worldToCameraMatrix;

            dibujando = true;
            GL.invertCulling = true;
#pragma warning disable 618
            UniversalRenderPipeline.RenderSingleCamera(contexto, reflejo);
#pragma warning restore 618
            GL.invertCulling = false;
            dibujando = false;

            dibujo.GetPropertyBlock(bloque);
            bloque.SetTexture(ParamReflejo, textura);
            dibujo.SetPropertyBlock(bloque);
        }

        void Preparar(Camera camara)
        {
            int alto = resolucion;
            int ancho = Mathf.Max(16, Mathf.RoundToInt(resolucion * camara.aspect));
            if (textura == null || textura.width != ancho || textura.height != alto)
            {
                if (textura != null) { textura.Release(); Destroy(textura); }
                textura = new RenderTexture(ancho, alto, 24, RenderTextureFormat.DefaultHDR)
                {
                    name = "Reflejo " + name, antiAliasing = 2, hideFlags = HideFlags.DontSave
                };
            }
            if (reflejo == null)
            {
                var objeto = new GameObject("Reflejo " + name) { hideFlags = HideFlags.HideAndDontSave };
                reflejo = objeto.AddComponent<Camera>();
                reflejo.enabled = false;
                var datos = reflejo.GetUniversalAdditionalCameraData();
                datos.renderShadows = false;
                datos.renderPostProcessing = false;
                datos.requiresColorOption = CameraOverrideOption.Off;
                datos.requiresDepthOption = CameraOverrideOption.Off;
            }
        }

        static Vector4 PlanoEnCamara(Camera camara, Vector3 punto, Vector3 normal)
        {
            var m = camara.worldToCameraMatrix;
            var p = m.MultiplyPoint(punto);
            var n = m.MultiplyVector(normal).normalized;
            return new Vector4(n.x, n.y, n.z, -Vector3.Dot(p, n));
        }

        static Matrix4x4 Reflexion(Vector4 p)
        {
            var m = Matrix4x4.identity;
            m.m00 = 1f - 2f * p.x * p.x; m.m01 = -2f * p.x * p.y; m.m02 = -2f * p.x * p.z; m.m03 = -2f * p.w * p.x;
            m.m10 = -2f * p.y * p.x; m.m11 = 1f - 2f * p.y * p.y; m.m12 = -2f * p.y * p.z; m.m13 = -2f * p.w * p.y;
            m.m20 = -2f * p.z * p.x; m.m21 = -2f * p.z * p.y; m.m22 = 1f - 2f * p.z * p.z; m.m23 = -2f * p.w * p.z;
            m.m30 = 0f; m.m31 = 0f; m.m32 = 0f; m.m33 = 1f;
            return m;
        }
    }
}
