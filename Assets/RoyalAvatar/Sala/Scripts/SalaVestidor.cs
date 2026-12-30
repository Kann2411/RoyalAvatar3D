using System.Linq;
using UnityEngine;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// La sala del vestidor: el avatar quieto sobre la tarima y un menú a la izquierda para elegir
    /// personaje, encuadre, prendas y gestos. Va en el mismo objeto que el jugador.
    /// En el juego, las prendas de la lista van a ser las del inventario del usuario.
    /// </summary>
    [RequireComponent(typeof(ControlAvatar))]
    public class SalaVestidor : MonoBehaviour
    {
        [SerializeField] CamaraVestidor camara;
        [SerializeField] PiezaVestidor[] piezas = new PiezaVestidor[0];
        [SerializeField] float duracionSaludo = 2.2f;

        static readonly int ParamSaludando = Animator.StringToHash("Saludando");
        static readonly int ParamBailando = Animator.StringToHash("Bailando");

        const float AltoReferencia = 720f;
        // Con más prendas que esto en una ranura (las remeras), el menú muestra una fila con flechas.
        const int MaximoBotones = 4;
        static readonly Rect Caja = new Rect(12f, 12f, 230f, 0f);

        ControlAvatar control;
        bool bailando;
        float finSaludo;
        GUIStyle titulo, etiqueta, boton, botonActivo, fondo, nota;

        public PiezaVestidor[] Piezas => piezas;
        public CamaraVestidor Camara => camara;
        public bool Bailando => bailando;

        void Awake()
        {
            control = GetComponent<ControlAvatar>();
            // En la sala el avatar no camina: ControlAvatar queda apagado y solo se usa para elegir personaje.
            control.enabled = false;
            CamaraVestidor.TapaPantalla = Tapa;
        }

        void OnDestroy()
        {
            if (CamaraVestidor.TapaPantalla == (System.Func<Vector2, bool>)Tapa) CamaraVestidor.TapaPantalla = null;
        }

        void Update()
        {
            var animador = control.Animador;
            animador.SetFloat("Velocidad", 0f);
            animador.SetBool(ParamSaludando, Time.time < finSaludo && !bailando);
            animador.SetBool(ParamBailando, bailando);
        }

        // ---------- Acciones (las usa el menú y las pruebas) ----------

        public void Personaje(int indice)
        {
            control.Usar(indice);
            Update();
        }

        public void Saludar()
        {
            bailando = false;
            finSaludo = Time.time + duracionSaludo;
        }

        public void Bailar() => bailando = !bailando;

        public bool Puesta(PiezaVestidor pieza)
        {
            var vestidor = control.Animador.GetComponent<VestidorAvatar>();
            return vestidor != null && vestidor.PiezaEn(pieza.ranura) == pieza;
        }

        /// <summary>Pone o saca la pieza en los dos personajes, así sigue puesta al cambiar.</summary>
        public void Alternar(PiezaVestidor pieza)
        {
            bool poner = !Puesta(pieza);
            foreach (var vestidor in GetComponentsInChildren<VestidorAvatar>(true))
            {
                if (poner) { if (vestidor.PuedePoner(pieza)) vestidor.Poner(pieza); }
                else if (vestidor.PiezaEn(pieza.ranura) == pieza) vestidor.Quitar(pieza.ranura);
            }
        }

        // ---------- Menú ----------

        static float Escala => Screen.height / AltoReferencia;

        Rect Zona() => new Rect(Caja.x, Caja.y, Caja.width, AltoMenu());

        float AltoMenu() => 300f + 34f * Grupos().Sum(g => g.Length > MaximoBotones ? 1 : Mathf.CeilToInt(g.Length / 2f));

        /// <summary>Las prendas que se puede poner el personaje que se ve, por ranura.</summary>
        PiezaVestidor[][] Grupos()
        {
            var vestidor = control != null && control.Animador != null ? control.Animador.GetComponent<VestidorAvatar>() : null;
            return piezas.Where(p => p != null && (vestidor == null || vestidor.PuedePoner(p)))
                .GroupBy(p => p.ranura).Select(g => g.ToArray()).ToArray();
        }

        /// <summary>Pone la prenda anterior o siguiente de la ranura (con paso -1 o 1).</summary>
        public void Recorrer(PiezaVestidor[] grupo, int paso)
        {
            int actual = System.Array.FindIndex(grupo, Puesta);
            if (actual < 0) actual = paso > 0 ? -1 : 0;
            var pieza = grupo[(actual + paso + grupo.Length) % grupo.Length];
            if (!Puesta(pieza)) Alternar(pieza);
        }

        /// <summary>Dice si un punto de la pantalla (en píxeles, Y hacia arriba) cae sobre el menú o el panel del cuerpo.</summary>
        public bool Tapa(Vector2 pantalla)
        {
            var punto = new Vector2(pantalla.x, Screen.height - pantalla.y) / Escala;
            return Zona().Contains(punto) || PanelCuerpo.Tapa(pantalla);
        }

        void OnGUI()
        {
            Estilos();
            GUI.matrix = Matrix4x4.Scale(new Vector3(Escala, Escala, 1f));
            var zona = Zona();
            GUI.Box(zona, GUIContent.none, fondo);
            GUILayout.BeginArea(new Rect(zona.x + 14f, zona.y + 10f, zona.width - 28f, zona.height - 20f));

            GUILayout.Label("VESTIDOR", titulo);
            GUILayout.Space(4f);

            GUILayout.Label("Personaje", etiqueta);
            GUILayout.BeginHorizontal();
            // Los personajes son los hijos con Animator, en el mismo orden que en ControlAvatar.
            var personajes = GetComponentsInChildren<Animator>(true);
            for (int i = 0; i < personajes.Length; i++)
                if (GUILayout.Button(personajes[i].name, personajes[i] == control.Animador ? botonActivo : boton)) Personaje(i);
            GUILayout.EndHorizontal();

            GUILayout.Label("Cámara", etiqueta);
            GUILayout.BeginHorizontal();
            for (int i = 0; i < camara.Encuadres.Length; i++)
                if (GUILayout.Button(camara.Encuadres[i].nombre, camara.Actual == i ? botonActivo : boton)) camara.Usar(i);
            GUILayout.EndHorizontal();

            GUILayout.Label("Prendas", etiqueta);
            if (piezas.Length == 0) GUILayout.Label("Todavía no hay prendas 3D.", nota);
            foreach (var grupo in Grupos())
            {
                if (grupo.Length > MaximoBotones)
                {
                    var puesta = grupo.FirstOrDefault(Puesta);
                    GUILayout.BeginHorizontal();
                    if (GUILayout.Button("<", boton, GUILayout.Width(30f))) Recorrer(grupo, -1);
                    if (GUILayout.Button(puesta != null ? puesta.name : grupo[0].ranura.ToString(), puesta != null ? botonActivo : boton))
                        Alternar(puesta ?? grupo[0]);
                    if (GUILayout.Button(">", boton, GUILayout.Width(30f))) Recorrer(grupo, 1);
                    GUILayout.EndHorizontal();
                    continue;
                }
                for (int i = 0; i < grupo.Length; i += 2)
                {
                    GUILayout.BeginHorizontal();
                    foreach (var pieza in grupo.Skip(i).Take(2))
                        if (GUILayout.Button(pieza.name, Puesta(pieza) ? botonActivo : boton)) Alternar(pieza);
                    GUILayout.EndHorizontal();
                }
            }

            GUILayout.Label("Gestos", etiqueta);
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("Saludar", Time.time < finSaludo ? botonActivo : boton)) Saludar();
            if (GUILayout.Button("Bailar", bailando ? botonActivo : boton)) Bailar();
            GUILayout.EndHorizontal();

            GUILayout.FlexibleSpace();
            GUILayout.Label("Arrastrá para girar al avatar. Rueda o dos dedos para acercar. P: cuerpo.", nota);
            GUILayout.EndArea();
        }

        void Estilos()
        {
            if (titulo != null) return;
            var oro = new Color(0.95f, 0.78f, 0.42f);
            fondo = new GUIStyle { normal = { background = Color1x1(new Color(0.03f, 0.03f, 0.04f, 0.82f)) } };
            titulo = new GUIStyle { fontSize = 20, fontStyle = FontStyle.Bold, normal = { textColor = oro } };
            etiqueta = new GUIStyle
            {
                fontSize = 12, fontStyle = FontStyle.Bold, margin = new RectOffset(0, 0, 10, 4),
                normal = { textColor = new Color(0.75f, 0.72f, 0.66f) }
            };
            nota = new GUIStyle { fontSize = 11, wordWrap = true, normal = { textColor = new Color(0.65f, 0.63f, 0.6f) } };
            boton = new GUIStyle
            {
                fontSize = 13, alignment = TextAnchor.MiddleCenter, fixedHeight = 28f,
                margin = new RectOffset(2, 2, 2, 2),
                normal = { background = Color1x1(new Color(0.13f, 0.13f, 0.15f)), textColor = Color.white },
                hover = { background = Color1x1(new Color(0.22f, 0.19f, 0.13f)), textColor = Color.white },
                active = { background = Color1x1(new Color(0.55f, 0.42f, 0.16f)), textColor = Color.white }
            };
            botonActivo = new GUIStyle(boton)
            {
                fontStyle = FontStyle.Bold,
                normal = { background = Color1x1(new Color(0.72f, 0.55f, 0.2f)), textColor = new Color(0.08f, 0.06f, 0.02f) },
                hover = { background = Color1x1(new Color(0.8f, 0.62f, 0.25f)), textColor = new Color(0.08f, 0.06f, 0.02f) }
            };
        }

        static Texture2D Color1x1(Color color)
        {
            var textura = new Texture2D(1, 1) { hideFlags = HideFlags.HideAndDontSave };
            textura.SetPixel(0, 0, color);
            textura.Apply();
            return textura;
        }
    }
}
