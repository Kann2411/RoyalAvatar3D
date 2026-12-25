using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Panel de prueba con deslizadores para cambiar el cuerpo del personaje que se ve. La tecla P lo muestra u oculta.
    /// Es solo para probar: en el juego estos controles van en el vestidor.
    /// </summary>
    [RequireComponent(typeof(ControlAvatar))]
    public class PanelCuerpo : MonoBehaviour
    {
        // De más clara a más oscura. El deslizador "Tono" recorre esta lista.
        public static readonly Color[] Tonos =
        {
            new Color32(0xEF, 0xC8, 0xAE, 0xFF),
            new Color32(0xE2, 0xB3, 0x92, 0xFF),
            new Color32(0xC6, 0x8E, 0x6A, 0xFF),
            new Color32(0x9A, 0x64, 0x46, 0xFF),
            new Color32(0x6B, 0x42, 0x30, 0xFF),
            new Color32(0x45, 0x2A, 0x1F, 0xFF)
        };

        const float AltoReferencia = 720f;
        static readonly Rect Caja = new Rect(0f, 12f, 300f, 330f);

        [SerializeField] bool visible = true;

        ControlAvatar control;
        string mensaje = "";

        static PanelCuerpo activo;

        /// <summary>Dice si el punto de pantalla (en píxeles, Y hacia arriba) cae sobre el panel.</summary>
        public static bool Tapa(Vector2 pantalla)
        {
            if (activo == null || !activo.visible) return false;
            float escala = Screen.height / AltoReferencia;
            var caja = Zona();
            var punto = new Vector2(pantalla.x, Screen.height - pantalla.y) / escala;
            return caja.Contains(punto);
        }

        static Rect Zona()
        {
            float escala = Screen.height / AltoReferencia;
            var caja = Caja;
            caja.x = Screen.width / escala - Caja.width - 12f;
            return caja;
        }

        void Awake()
        {
            control = GetComponent<ControlAvatar>();
            activo = this;
        }

        void Update()
        {
            if (Keyboard.current != null && Keyboard.current.pKey.wasPressedThisFrame) visible = !visible;
        }

        CuerpoAvatar Cuerpo => control.Animador != null ? control.Animador.GetComponent<CuerpoAvatar>() : null;

        void OnGUI()
        {
            var cuerpo = Cuerpo;
            if (!visible || cuerpo == null) return;

            float escala = Screen.height / AltoReferencia;
            GUI.matrix = Matrix4x4.Scale(new Vector3(escala, escala, 1f));
            var caja = Zona();
            GUI.Box(caja, GUIContent.none);
            GUILayout.BeginArea(new Rect(caja.x + 12f, caja.y + 8f, caja.width - 24f, caja.height - 16f));

            var datos = cuerpo.Datos;
            string antes = JsonUtility.ToJson(datos);
            GUILayout.Label($"<b>Cuerpo de {control.Actual.nombre}</b>  (P oculta)", Estilo());

            GUILayout.Label($"Altura: {datos.altura * CuerpoAvatar.AlturaBase * 100f:0} cm");
            datos.altura = GUILayout.HorizontalSlider(datos.altura, CuerpoAvatar.AlturaMinima, CuerpoAvatar.AlturaMaxima);

            GUILayout.Label(datos.peso < -0.005f ? $"Delgado: {-datos.peso * 100f:0} %"
                : datos.peso > 0.005f ? $"Gordo: {datos.peso * 100f:0} %" : "Peso: normal");
            datos.peso = GUILayout.HorizontalSlider(datos.peso, -1f, 1f);

            GUILayout.Label($"Músculo: {datos.musculo * 100f:0} %");
            datos.musculo = GUILayout.HorizontalSlider(datos.musculo, 0f, 1f);

            GUILayout.Label("Color de piel");
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Original", GUILayout.Width(70f))) datos.piel = "";
            var anterior = GUI.backgroundColor;
            foreach (var tono in Tonos)
            {
                GUI.backgroundColor = tono;
                if (GUILayout.Button(" ", GUILayout.Width(26f))) datos.piel = "#" + ColorUtility.ToHtmlStringRGB(tono);
            }
            GUI.backgroundColor = anterior;
            GUILayout.EndHorizontal();

            float tonoActual = PosicionTono(datos.piel);
            float tonoNuevo = GUILayout.HorizontalSlider(tonoActual, 0f, 1f);
            if (Mathf.Abs(tonoNuevo - tonoActual) > 0.001f) datos.piel = "#" + ColorUtility.ToHtmlStringRGB(Tono(tonoNuevo));

            GUILayout.Space(6f);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Restablecer")) datos = new DatosCuerpo();
            if (GUILayout.Button("Copiar datos"))
            {
                GUIUtility.systemCopyBuffer = JsonUtility.ToJson(datos);
                mensaje = "Copiado: " + GUIUtility.systemCopyBuffer;
            }
            GUILayout.EndHorizontal();
            if (mensaje.Length > 0) GUILayout.Label(mensaje, Estilo(11));

            GUILayout.EndArea();

            if (JsonUtility.ToJson(datos) != antes) cuerpo.Aplicar(datos);
        }

        /// <summary>Color en una posición de 0 (más clara) a 1 (más oscura) de la lista de tonos.</summary>
        public static Color Tono(float t)
        {
            float x = Mathf.Clamp01(t) * (Tonos.Length - 1);
            int i = Mathf.Min(Mathf.FloorToInt(x), Tonos.Length - 2);
            return Color.Lerp(Tonos[i], Tonos[i + 1], x - i);
        }

        static float PosicionTono(string hex)
        {
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex, out var color)) return 0.4f;
            float mejor = 0f, distancia = float.MaxValue;
            for (int k = 0; k <= 100; k++)
            {
                var c = Tono(k / 100f);
                float d = Mathf.Abs(c.r - color.r) + Mathf.Abs(c.g - color.g) + Mathf.Abs(c.b - color.b);
                if (d < distancia) { distancia = d; mejor = k / 100f; }
            }
            return mejor;
        }

        static GUIStyle Estilo(int tamano = 14) =>
            new GUIStyle(GUI.skin.label) { richText = true, fontSize = tamano, wordWrap = true };
    }
}
