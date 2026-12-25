using System;
using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoyalGames.Mundo.Pruebas
{
    /// <summary>
    /// Juega la escena con un teclado simulado, con cada personaje, y guarda imágenes en la carpeta Capturas.
    /// </summary>
    public class PruebaAvatar
    {
        // En el orden en que los pone ArmarProyecto.
        static readonly string[] Personajes = { "Mujer", "Hombre" };

        Keyboard teclado;
        InputSettings.BackgroundBehavior fondoAnterior;
        InputSettings.EditorInputBehaviorInPlayMode editorAnterior;
        ControlAvatar avatar;
        float patinaje;

        [UnitySetUp]
        public IEnumerator Preparar()
        {
            Application.runInBackground = true;
            // Tiempo parejo entre cuadros: el resultado no depende de la velocidad de la PC.
            Time.captureDeltaTime = 1f / 60f;
            fondoAnterior = InputSystem.settings.backgroundBehavior;
            editorAnterior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            teclado = InputSystem.AddDevice<Keyboard>("TecladoDePrueba");
            teclado.MakeCurrent();

            SceneManager.LoadScene("PruebaAvatar");
            yield return null;
            yield return null;
            avatar = Object.FindAnyObjectByType<ControlAvatar>();
            Assert.IsNotNull(avatar, "No está el jugador en la escena");
        }

        [UnityTearDown]
        public IEnumerator Limpiar()
        {
            Time.captureDeltaTime = 0f;
            InputSystem.RemoveDevice(teclado);
            InputSystem.settings.backgroundBehavior = fondoAnterior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorAnterior;
            yield return null;
        }

        [UnityTest]
        public IEnumerator QuietoYApoyadoEnElPiso([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0f, avatar.transform.position.y, 0.06f, "No está apoyado en el piso");
            RevisarBrazos();
            Capturar("1-quieto");
        }

        [UnityTest]
        public IEnumerator Camina([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            var inicio = avatar.transform.position;
            Teclas(Key.W);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(avatar.Actual.velocidadCaminar, avatar.VelocidadActual, 0.1f);
            Assert.Greater(Vector3.Distance(inicio, avatar.transform.position), 1.5f);
            RevisarBrazos();
            Capturar("2-caminar");
            yield return MedirPatinaje();
            Assert.Less(patinaje, 0.3f, "Los pies patinan al caminar");
        }

        [UnityTest]
        public IEnumerator Corre([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            var inicio = avatar.transform.position;
            Teclas(Key.W, Key.LeftShift);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(avatar.Actual.velocidadCorrer, avatar.VelocidadActual, 0.2f);
            Assert.Greater(Vector3.Distance(inicio, avatar.transform.position), 2.5f);
            Capturar("3-correr");
            yield return MedirPatinaje();
            Assert.Less(patinaje, 0.6f, "Los pies patinan al correr");
        }

        [UnityTest]
        public IEnumerator SaludaMientrasCamina([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            Teclas(Key.W, Key.H);
            yield return null;
            yield return null;
            Teclas(Key.W);
            yield return new WaitForSeconds(0.9f);
            var hombro = Hueso(HumanBodyBones.RightUpperArm).position;
            var mano = Hueso(HumanBodyBones.RightHand).position;
            Assert.Greater(mano.y, hombro.y, "La mano del saludo no está levantada");
            Capturar("4-saludar-caminando");
            Teclas();
            yield return new WaitForSeconds(2.2f);
            Assert.Less(Hueso(HumanBodyBones.RightHand).position.y, Hueso(HumanBodyBones.RightUpperArm).position.y,
                "El brazo no bajó al terminar el saludo");
        }

        [UnityTest]
        public IEnumerator BailaYParaAlCaminar([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            Teclas(Key.B);
            yield return null;
            yield return null;
            Teclas();
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(Haciendo("Bailar"));
            Capturar("5-bailar");
            Teclas(Key.W);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(Haciendo("Moverse"));
        }

        [UnityTest]
        public IEnumerator CambiaDePersonajeSinCortarElMovimiento()
        {
            Assert.AreEqual("Mujer", avatar.Actual.nombre);
            Teclas(Key.W);
            yield return new WaitForSeconds(1f);
            var antes = avatar.transform.position;
            Teclas(Key.W, Key.C);
            yield return null;
            yield return null;
            Assert.AreEqual("Hombre", avatar.Actual.nombre);
            Assert.Less(Vector3.Distance(antes, avatar.transform.position), 0.2f, "Cambió de lugar");
            Assert.AreEqual(1, avatar.GetComponentsInChildren<Animator>().Length, "Tiene que verse uno solo");
            Teclas(Key.W);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(avatar.Actual.velocidadCaminar, avatar.VelocidadActual, 0.1f);

            Teclas(Key.B);
            yield return new WaitForSeconds(1f);
            Assert.IsTrue(Haciendo("Bailar"));
            Teclas(Key.C);
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual("Mujer", avatar.Actual.nombre);
            Assert.IsTrue(Haciendo("Bailar"), "Dejó de bailar al cambiar");
        }

        void Elegir(string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            Assert.AreEqual(personaje, avatar.Actual.nombre);
        }

        bool Haciendo(string estado) => avatar.Animador.GetCurrentAnimatorStateInfo(0).IsName(estado);

        void Teclas(params Key[] teclas) => InputSystem.QueueStateEvent(teclado, new KeyboardState(teclas));

        Transform Hueso(HumanBodyBones hueso) => avatar.Animador.GetBoneTransform(hueso);

        /// <summary>Con la pose de referencia mal definida, los brazos se cruzan o se meten en el torso.</summary>
        void RevisarBrazos()
        {
            var pecho = Hueso(HumanBodyBones.UpperChest).position;
            float Lateral(HumanBodyBones hueso) =>
                avatar.transform.InverseTransformVector(Hueso(hueso).position - pecho).x;
            Assert.Greater(Lateral(HumanBodyBones.RightLowerArm), 0.14f, "El codo derecho se mete en el torso");
            Assert.Less(Lateral(HumanBodyBones.LeftLowerArm), -0.14f, "El codo izquierdo se mete en el torso");
        }

        /// <summary>Deja en patinaje la velocidad media, en m/s, de la punta del pie mientras está apoyada.</summary>
        IEnumerator MedirPatinaje()
        {
            // Alcanza para un paso completo sin llegar a los escalones.
            const int cuadros = 48;
            const float apoyado = 0.012f;
            float suma = 0f;
            int cuenta = 0;
            var puntas = new[] { Hueso(HumanBodyBones.LeftToes), Hueso(HumanBodyBones.RightToes) };
            var puntos = new Vector3[puntas.Length, cuadros];
            for (int i = 0; i < cuadros; i++)
            {
                for (int p = 0; p < puntas.Length; p++) puntos[p, i] = puntas[p].position;
                yield return null;
            }
            for (int p = 0; p < puntas.Length; p++)
            {
                float piso = float.MaxValue;
                for (int i = 0; i < cuadros; i++) piso = Mathf.Min(piso, puntos[p, i].y);
                for (int i = 1; i < cuadros; i++)
                {
                    if (Mathf.Max(puntos[p, i].y, puntos[p, i - 1].y) > piso + apoyado) continue;
                    suma += Vector3.ProjectOnPlane(puntos[p, i] - puntos[p, i - 1], Vector3.up).magnitude
                            / Time.deltaTime;
                    cuenta++;
                }
            }
            // Si ningún pie apoyó, queda NaN y la prueba falla.
            patinaje = suma / cuenta;
            Debug.Log($"[RoyalGames] {avatar.Actual.nombre} a {avatar.VelocidadActual:0.00} m/s: " +
                      $"el pie apoyado se desliza a {patinaje:0.000} m/s");
        }

        void Capturar(string nombre)
        {
            const int ancho = 1280, alto = 720;
            var objeto = new GameObject("CamaraDePrueba");
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 40f;
            var centro = avatar.transform.position + Vector3.up * 0.95f;
            objeto.transform.position = centro + avatar.transform.rotation * new Vector3(1.4f, 0.4f, 3f);
            objeto.transform.LookAt(centro);
            Guardar(camara, nombre, ancho, alto);
            Object.Destroy(objeto);

            // Vista real del jugador, con el panel de ayuda incluido.
            var principal = Camera.main;
            var lienzo = Object.FindAnyObjectByType<Canvas>();
            lienzo.renderMode = RenderMode.ScreenSpaceCamera;
            lienzo.worldCamera = principal;
            lienzo.planeDistance = 0.5f;
            Canvas.ForceUpdateCanvases();
            Guardar(principal, nombre + "-juego", ancho, alto);
            lienzo.renderMode = RenderMode.ScreenSpaceOverlay;
        }

        void Guardar(Camera camara, string nombre, int ancho, int alto)
        {
            var destino = new RenderTexture(ancho, alto, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB)
            {
                antiAliasing = 4
            };
            camara.targetTexture = destino;
            camara.Render();
            RenderTexture.active = destino;
            var imagen = new Texture2D(ancho, alto, TextureFormat.RGB24, false);
            imagen.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
            RenderTexture.active = null;
            camara.targetTexture = null;
            string carpeta = Path.Combine(Application.dataPath, "..", "Capturas", avatar.Actual.nombre);
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
            Object.Destroy(imagen);
            Object.Destroy(destino);
        }
    }
}
