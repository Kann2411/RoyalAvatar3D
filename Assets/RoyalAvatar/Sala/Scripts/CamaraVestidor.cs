using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace RoyalGames.Mundo
{
    /// <summary>
    /// Cámara del vestidor: mira al avatar desde el frente y los costados, nunca desde atrás,
    /// así la sala solo necesita la mitad de atrás. Para ver la espalda se gira el avatar.
    /// Arrastrar a los costados gira el avatar; arriba y abajo inclina la cámara. Cada arrastre
    /// elige uno de los dos según hacia dónde arranca, así girar no inclina sin querer.
    /// El botón derecho la mueve hacia los costados; la rueda o dos dedos acercan.
    /// La cámara nunca sale de la sala: ni por encima del techo ni detrás de la pared.
    /// </summary>
    public class CamaraVestidor : MonoBehaviour
    {
        /// <summary>Un encuadre: a qué altura del avatar mira y desde qué distancia.</summary>
        [Serializable]
        public struct Encuadre
        {
            public string nombre;
            // Altura del punto de mira, en metros para un avatar de 1,75 m.
            public float altura;
            public float distancia;
            public float inclinacion;
        }

        [SerializeField] Transform objetivo;
        [SerializeField] Encuadre[] encuadres =
        {
            new Encuadre { nombre = "Cuerpo", altura = 0.98f, distancia = 4.3f, inclinacion = 4f },
            new Encuadre { nombre = "Cara", altura = 1.6f, distancia = 1.05f, inclinacion = 2f },
            new Encuadre { nombre = "Pies", altura = 0.25f, distancia = 1.6f, inclinacion = 16f }
        };
        [SerializeField] float maximoCostado = 40f;
        [SerializeField] Vector2 limitesInclinacion = new Vector2(-8f, 32f);
        [SerializeField] Vector2 limitesDistancia = new Vector2(0.7f, 5f);
        [SerializeField] float gradosPorPixel = 0.3f;
        [SerializeField] float suavizado = 0.18f;
        // Vuelve sola al frente cuando no se la mueve.
        [SerializeField] float regresoAlFrente = 0.35f;
        // Píxeles que hay que mover antes de decidir si el arrastre gira o inclina.
        [SerializeField] float umbralArrastre = 8f;
        // Hasta dónde puede ir la cámara: altura máxima (el techo está a 4,2 m) y distancia
        // máxima al centro de la sala (la pared está a 5 m).
        [SerializeField] float alturaMaxima = 3.6f;
        [SerializeField] float radioSala = 4.6f;
        [SerializeField] Vector3 centroSala = Vector3.zero;

        enum Eje { SinDecidir, Girar, Inclinar }

        /// <summary>Partes de la pantalla donde el mouse maneja un menú y no la cámara.</summary>
        public static Func<Vector2, bool> TapaPantalla;

        int actual;
        float costado, inclinacion, distancia, altura;
        float vCostado, vInclinacion, vDistancia, vAltura;
        float costadoObjetivo, inclinacionObjetivo, distanciaObjetivo;
        float giroAvatar, vGiroAvatar, inercia;
        bool arrastrando;
        Eje eje;
        Vector2 recorrido;
        float ultimaPellizco = -1f;

        public Transform Objetivo { get => objetivo; set => objetivo = value; }
        public Encuadre[] Encuadres => encuadres;
        public int Actual => actual;
        public float GiroAvatar => giroAvatar;
        public float InclinacionObjetivo => inclinacionObjetivo;
        public float AlturaMaxima => alturaMaxima;
        public float RadioSala => radioSala;

        void Start()
        {
            Usar(0, true);
            giroAvatar = objetivo.eulerAngles.y;
        }

        /// <summary>Cambia de encuadre. De golpe, sin transición, si se pide.</summary>
        public void Usar(int indice, bool deGolpe = false)
        {
            actual = Mathf.Clamp(indice, 0, encuadres.Length - 1);
            var e = encuadres[actual];
            distanciaObjetivo = e.distancia;
            inclinacionObjetivo = e.inclinacion;
            costadoObjetivo = 0f;
            if (!deGolpe) return;
            costado = 0f; inclinacion = e.inclinacion; distancia = e.distancia; altura = e.altura;
            Colocar();
        }

        /// <summary>Gira el avatar sobre la tarima, en grados (positivo = hacia su izquierda).</summary>
        public void GirarAvatar(float grados) => giroAvatar += grados;

        /// <summary>Lo mismo que la rueda del mouse: positivo acerca, negativo aleja.</summary>
        public void Acercar(float pasos)
        {
            // Primero el tope: si se inclinó la cámara cerca del techo, el zoom arranca desde donde está.
            TopeDeZoom();
            distanciaObjetivo -= pasos * 0.35f;
            Limitar();
            TopeDeZoom();
        }

        /// <summary>Un arrastre con el mouse o un dedo, en píxeles. Empieza uno nuevo si se pide.</summary>
        public void Arrastre(Vector2 pixeles, bool nuevo = false)
        {
            if (nuevo) EmpezarArrastre();
            Arrastrar(pixeles);
            Limitar();
        }

        void LateUpdate()
        {
            LeerEntrada();
            float dt = Time.deltaTime;

            // El avatar gira con un poco de inercia al soltar.
            if (!arrastrando && Mathf.Abs(inercia) > 0.01f)
            {
                giroAvatar += inercia * dt;
                inercia = Mathf.MoveTowards(inercia, 0f, 720f * dt);
            }
            var giro = objetivo.eulerAngles;
            giro.y = Mathf.SmoothDampAngle(giro.y, giroAvatar, ref vGiroAvatar, 0.08f);
            objetivo.eulerAngles = giro;

            if (!arrastrando) costadoObjetivo = Mathf.Lerp(costadoObjetivo, 0f, regresoAlFrente * dt);
            costado = Mathf.SmoothDamp(costado, costadoObjetivo, ref vCostado, suavizado);
            inclinacion = Mathf.SmoothDamp(inclinacion, inclinacionObjetivo, ref vInclinacion, suavizado);
            distancia = Mathf.SmoothDamp(distancia, distanciaObjetivo, ref vDistancia, suavizado * 1.5f);
            altura = Mathf.SmoothDamp(altura, AlturaDeMira(), ref vAltura, suavizado * 1.5f);
            Colocar();
        }

        /// <summary>
        /// Al acercar con la rueda, el punto de mira se mueve hacia el del encuadre más cercano:
        /// lejos se ve el cuerpo y cerca la cara (o los pies, si se eligieron).
        /// </summary>
        float AlturaDeMira()
        {
            var e = encuadres[actual];
            float h = e.altura;
            if (actual == 0)
            {
                var cara = encuadres.Length > 1 ? encuadres[1] : e;
                float t = Mathf.InverseLerp(e.distancia, cara.distancia, distanciaObjetivo);
                h = Mathf.Lerp(e.altura, cara.altura, t * t);
            }
            return h * Escala();
        }

        float Escala()
        {
            // La altura del avatar es la escala del personaje visible (ver CuerpoAvatar).
            foreach (Transform hijo in objetivo)
                if (hijo.gameObject.activeSelf && hijo.GetComponent<Animator>() != null) return hijo.localScale.y;
            return 1f;
        }

        void Colocar()
        {
            var foco = objetivo.position + Vector3.up * altura;
            var rotacion = Quaternion.Euler(inclinacion, 180f + costado, 0f);
            // El suavizado puede quedarse atrás un momento: el tope se aplica también acá.
            float d = Mathf.Min(distancia, DistanciaMaxima(inclinacion, costado, foco));
            transform.SetPositionAndRotation(foco - rotacion * Vector3.forward * d, rotacion);
        }

        void LeerEntrada()
        {
            var toque = Touchscreen.current;
            if (toque != null && LeerToques(toque)) return;

            var mouse = Mouse.current;
            if (mouse == null) return;
            var punto = mouse.position.ReadValue();
            bool tapado = TapaPantalla != null && TapaPantalla(punto);

            if (mouse.leftButton.wasPressedThisFrame || mouse.rightButton.wasPressedThisFrame)
            {
                arrastrando = !tapado;
                EmpezarArrastre();
            }
            if (!mouse.leftButton.isPressed && !mouse.rightButton.isPressed) arrastrando = false;

            if (arrastrando)
            {
                var d = mouse.delta.ReadValue();
                if (mouse.rightButton.isPressed) Costado(d.x * gradosPorPixel);
                else Arrastrar(d);
            }
            float rueda = tapado ? 0f : mouse.scroll.ReadValue().y;
            if (rueda != 0f) Acercar(Mathf.Clamp(rueda, -1f, 1f));

            var teclado = Keyboard.current;
            if (teclado != null)
            {
                if (teclado.qKey.isPressed) giroAvatar += 120f * Time.deltaTime;
                if (teclado.eKey.isPressed) giroAvatar -= 120f * Time.deltaTime;
                if (teclado.digit1Key.wasPressedThisFrame) Usar(0);
                if (teclado.digit2Key.wasPressedThisFrame) Usar(1);
                if (teclado.digit3Key.wasPressedThisFrame) Usar(2);
            }
            Limitar();
        }

        void EmpezarArrastre()
        {
            eje = Eje.SinDecidir;
            recorrido = Vector2.zero;
            inercia = 0f;
        }

        /// <summary>
        /// Antes, cada arrastre giraba e inclinaba a la vez: al girar a los costados la mano
        /// siempre se mueve un poco en vertical y la cámara terminaba subiendo. Ahora el
        /// arrastre espera unos píxeles y se queda con un solo eje hasta que se suelta.
        /// Hace falta ir bastante más en vertical que en horizontal para inclinar.
        /// </summary>
        void Arrastrar(Vector2 pixeles)
        {
            if (eje == Eje.SinDecidir)
            {
                recorrido += pixeles;
                if (recorrido.magnitude < umbralArrastre) return;
                eje = Mathf.Abs(recorrido.y) > Mathf.Abs(recorrido.x) * 1.5f ? Eje.Inclinar : Eje.Girar;
                pixeles = recorrido;
            }
            var d = pixeles * gradosPorPixel;
            if (eje == Eje.Girar)
            {
                giroAvatar += d.x;
                inercia = d.x / Mathf.Max(Time.deltaTime, 0.001f);
            }
            else
            {
                inclinacionObjetivo -= d.y * 0.5f;
                inercia = 0f;
            }
        }

        void Costado(float grados) => costadoObjetivo += grados * 0.5f;

        bool LeerToques(Touchscreen pantalla)
        {
            int activos = 0;
            var a = pantalla.touches[0];
            var b = pantalla.touches[1];
            if (a.press.isPressed) activos++;
            if (b.press.isPressed) activos++;
            if (activos == 0) { arrastrando = false; ultimaPellizco = -1f; return false; }

            if (activos == 1)
            {
                ultimaPellizco = -1f;
                if (a.press.wasPressedThisFrame)
                {
                    arrastrando = TapaPantalla == null || !TapaPantalla(a.position.ReadValue());
                    EmpezarArrastre();
                }
                if (arrastrando) Arrastrar(a.delta.ReadValue());
            }
            else
            {
                // Dos dedos: pellizcar acerca o aleja.
                float separacion = Vector2.Distance(a.position.ReadValue(), b.position.ReadValue());
                if (ultimaPellizco > 0f) Acercar((separacion - ultimaPellizco) * 0.01f / 0.35f);
                ultimaPellizco = separacion;
                arrastrando = false;
            }
            Limitar();
            return true;
        }

        void Limitar()
        {
            costadoObjetivo = Mathf.Clamp(costadoObjetivo, -maximoCostado, maximoCostado);
            inclinacionObjetivo = Mathf.Clamp(inclinacionObjetivo, limitesInclinacion.x, limitesInclinacion.y);
            distanciaObjetivo = Mathf.Clamp(distanciaObjetivo, limitesDistancia.x, limitesDistancia.y);
        }

        /// <summary>
        /// Al alejar con la rueda o los dedos, el zoom se frena donde la cámara llegaría al techo
        /// o a la pared, así acercar responde enseguida. Sin esto, en el encuadre Cara (mira a 1,6 m)
        /// y con la cámara inclinada, alejar del todo la subía a 4,5 m, por encima del techo,
        /// y se veía todo negro.
        /// </summary>
        void TopeDeZoom()
        {
            var foco = objetivo.position + Vector3.up * AlturaDeMira();
            distanciaObjetivo = Mathf.Min(distanciaObjetivo, DistanciaMaxima(inclinacionObjetivo, costadoObjetivo, foco));
        }

        /// <summary>
        /// Lo más lejos que puede ir la cámara desde el foco, en esa dirección, sin pasar
        /// la altura máxima ni el radio de la sala.
        /// </summary>
        float DistanciaMaxima(float grados, float costadoGrados, Vector3 foco)
        {
            var atras = -(Quaternion.Euler(grados, 180f + costadoGrados, 0f) * Vector3.forward);
            float maximo = limitesDistancia.y;
            if (atras.y > 0.0001f) maximo = Mathf.Min(maximo, (alturaMaxima - foco.y) / atras.y);

            // Dónde corta el rayo foco + atras * t al círculo de la pared (en el plano del piso).
            var p = new Vector2(foco.x - centroSala.x, foco.z - centroSala.z);
            var d = new Vector2(atras.x, atras.z);
            float a = d.sqrMagnitude, b = 2f * Vector2.Dot(p, d), c = p.sqrMagnitude - radioSala * radioSala;
            float discriminante = b * b - 4f * a * c;
            if (a > 0.0001f && discriminante >= 0f)
                maximo = Mathf.Min(maximo, (-b + Mathf.Sqrt(discriminante)) / (2f * a));

            return Mathf.Max(limitesDistancia.x, maximo);
        }
    }
}
