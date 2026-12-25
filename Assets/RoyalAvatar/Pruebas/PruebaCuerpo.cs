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
    /// <summary>Prueba altura, formas y color de piel de cada personaje, y guarda imágenes en Capturas/Cuerpo.</summary>
    public class PruebaCuerpo
    {
        static readonly string[] Personajes = { "Mujer", "Hombre" };

        Keyboard teclado;
        InputSettings.BackgroundBehavior fondoAnterior;
        InputSettings.EditorInputBehaviorInPlayMode editorAnterior;
        ControlAvatar avatar;

        CuerpoAvatar Cuerpo => avatar.Animador.GetComponent<CuerpoAvatar>();

        [UnitySetUp]
        public IEnumerator Preparar()
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 60f;
            fondoAnterior = InputSystem.settings.backgroundBehavior;
            editorAnterior = InputSystem.settings.editorInputBehaviorInPlayMode;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            teclado = InputSystem.AddDevice<Keyboard>("TecladoDePruebaCuerpo");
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
        public IEnumerator LasFormasCambianElCuerpo([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            yield return new WaitForSeconds(0.5f);
            var cuerpo = Cuerpo;
            Assert.IsNotNull(cuerpo, "El personaje no tiene CuerpoAvatar");
            foreach (var forma in new[] { CuerpoAvatar.FormaGordo, CuerpoAvatar.FormaDelgado, CuerpoAvatar.FormaMusculoso })
                Assert.GreaterOrEqual(CuerpoAvatar.IndiceForma(cuerpo.Piel.sharedMesh, forma), 0, "Falta la forma " + forma);

            var normal = Hornear(cuerpo);
            float gordo = Diferencia(normal, cuerpo, new DatosCuerpo { peso = 1f });
            float delgado = Diferencia(normal, cuerpo, new DatosCuerpo { peso = -1f });
            float musculo = Diferencia(normal, cuerpo, new DatosCuerpo { musculo = 1f });
            cuerpo.Aplicar(new DatosCuerpo());
            Debug.Log($"[RoyalGames] {personaje}: gordo mueve {gordo * 100f:0.0} cm, delgado {delgado * 100f:0.0} cm, músculo {musculo * 100f:0.0} cm");
            Assert.Greater(gordo, 0.12f, "La forma gordo casi no cambia el cuerpo");
            Assert.Greater(delgado, 0.02f, "La forma delgado casi no cambia el cuerpo");
            Assert.Greater(musculo, 0.015f, "La forma musculoso casi no cambia el cuerpo");
            Assert.AreEqual(0f, Diferencia(normal, cuerpo, new DatosCuerpo()), 0.001f, "No vuelve al cuerpo original");
        }

        [UnityTest]
        public IEnumerator LaAlturaAgrandaTodoYSigueApoyado([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            yield return new WaitForSeconds(0.5f);
            // Se mide antes y después en el mismo cuadro: así la pose es la misma y solo cambia la altura.
            float cabeza = AlturaCabeza();
            Cuerpo.Aplicar(new DatosCuerpo { altura = 1.1f });
            Assert.AreEqual(cabeza * 1.1f, AlturaCabeza(), 0.002f, "La cabeza no subió un 10 %");
            yield return new WaitForSeconds(0.5f);
            float pie = Mathf.Min(Hueso(HumanBodyBones.LeftToes).position.y, Hueso(HumanBodyBones.RightToes).position.y);
            Assert.Less(pie, 0.08f, "Los pies no quedaron en el piso");

            InputSystem.QueueStateEvent(teclado, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(avatar.Actual.velocidadCaminar * 1.1f, avatar.VelocidadActual, 0.1f,
                "Más alto tiene que caminar más rápido para que los pies no patinen");
            InputSystem.QueueStateEvent(teclado, new KeyboardState());

            Cuerpo.Aplicar(new DatosCuerpo());
            cabeza = AlturaCabeza();
            Cuerpo.Aplicar(new DatosCuerpo { altura = 0.9f });
            Assert.AreEqual(cabeza * 0.9f, AlturaCabeza(), 0.002f, "La cabeza no bajó un 10 %");
            yield return new WaitForSeconds(0.5f);
            pie = Mathf.Min(Hueso(HumanBodyBones.LeftToes).position.y, Hueso(HumanBodyBones.RightToes).position.y);
            Assert.Less(pie, 0.08f, "Los pies no quedaron en el piso con 0,9");
        }

        [UnityTest]
        public IEnumerator ElColorDePielTineSoloLaPiel([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            yield return null;
            var cuerpo = Cuerpo;
            var material = cuerpo.Piel.material;
            var original = material.GetTexture("_BaseMap");
            Color antes = Promedio(original);

            cuerpo.Aplicar(new DatosCuerpo { piel = "#452A1F" });
            yield return null;
            var tenida = material.GetTexture("_BaseMap");
            Assert.IsInstanceOf<RenderTexture>(tenida, "No se tiñó la textura");
            Color despues = Promedio(tenida);
            Debug.Log($"[RoyalGames] {personaje}: textura media {antes} -> {despues}");
            Assert.Less(despues.grayscale, antes.grayscale * 0.75f, "La piel oscura no oscureció la textura");

            cuerpo.Aplicar(new DatosCuerpo { piel = "#EFC8AE" });
            yield return null;
            Color clara = Promedio(material.GetTexture("_BaseMap"));
            Debug.Log($"[RoyalGames] {personaje}: textura media con piel clara {clara}");
            Assert.Greater(clara.grayscale, antes.grayscale, "La piel clara no aclaró la textura");
            Assert.Greater(clara.r - clara.b, 0.08f, "La piel clara quedó gris o quemada");

            cuerpo.Aplicar(new DatosCuerpo());
            yield return null;
            Assert.AreSame(original, material.GetTexture("_BaseMap"), "No volvió a la textura original");
        }

        [UnityTest]
        public IEnumerator ConPesoLosBrazosSeAbren([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            yield return new WaitForSeconds(0.5f);
            float antes = SeparacionCodos();
            Cuerpo.Aplicar(new DatosCuerpo { peso = 1f });
            yield return new WaitForSeconds(0.5f);
            float despues = SeparacionCodos();
            Debug.Log($"[RoyalGames] {personaje}: separación de codos {antes:0.000} -> {despues:0.000} m");
            Assert.Greater(despues, antes + 0.04f, "Los brazos no se abrieron");
            yield return new WaitForSeconds(0.5f);
            Assert.AreEqual(despues, SeparacionCodos(), 0.03f, "Los brazos se siguen abriendo cuadro a cuadro");
        }

        float SeparacionCodos() =>
            Vector3.Distance(Hueso(HumanBodyBones.LeftLowerArm).position, Hueso(HumanBodyBones.RightLowerArm).position);

        [UnityTest]
        public IEnumerator Capturas([ValueSource(nameof(Personajes))] string personaje)
        {
            Elegir(personaje);
            var combinaciones = new (string nombre, DatosCuerpo datos)[]
            {
                ("1-original", new DatosCuerpo()),
                ("2-gordo-bajo-oscuro", new DatosCuerpo { peso = 1f, altura = 0.92f, piel = "#6B4230" }),
                ("3-delgado-alto-clara", new DatosCuerpo { peso = -1f, altura = 1.08f, piel = "#EFC8AE" }),
                ("4-musculoso-morena", new DatosCuerpo { musculo = 1f, piel = "#9A6446" }),
                ("5-gordo-musculoso", new DatosCuerpo { peso = 0.6f, musculo = 0.8f, altura = 1.05f, piel = "#C68E6A" }),
            };
            foreach (var (nombre, datos) in combinaciones)
            {
                Cuerpo.Aplicar(datos);
                yield return new WaitForSeconds(0.4f);
                Capturar(personaje, nombre);
            }

            Cuerpo.Aplicar(new DatosCuerpo { peso = 1f, piel = "#6B4230" });
            InputSystem.QueueStateEvent(teclado, new KeyboardState(Key.W));
            yield return new WaitForSeconds(1.3f);
            Capturar(personaje, "6-gordo-caminando");
            InputSystem.QueueStateEvent(teclado, new KeyboardState(Key.B));
            yield return null;
            yield return null;
            InputSystem.QueueStateEvent(teclado, new KeyboardState());
            yield return new WaitForSeconds(2.5f);
            Capturar(personaje, "7-gordo-bailando");
        }

        void Elegir(string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            Assert.AreEqual(personaje, avatar.Actual.nombre);
        }

        Transform Hueso(HumanBodyBones hueso) => avatar.Animador.GetBoneTransform(hueso);

        float AlturaCabeza() => Hueso(HumanBodyBones.Head).position.y - avatar.transform.position.y;

        static Vector3[] Hornear(CuerpoAvatar cuerpo)
        {
            var malla = new Mesh();
            cuerpo.Piel.BakeMesh(malla);
            var vertices = malla.vertices;
            Object.Destroy(malla);
            return vertices;
        }

        /// <summary>Cuánto se mueve, en metros, el vértice que más se mueve con estos datos.</summary>
        static float Diferencia(Vector3[] normal, CuerpoAvatar cuerpo, DatosCuerpo datos)
        {
            cuerpo.Aplicar(datos);
            var otro = Hornear(cuerpo);
            float maximo = 0f;
            for (int i = 0; i < normal.Length; i++) maximo = Mathf.Max(maximo, (otro[i] - normal[i]).magnitude);
            return maximo * cuerpo.transform.lossyScale.y;
        }

        static Color Promedio(Texture textura)
        {
            const int lado = 64;
            var chica = RenderTexture.GetTemporary(lado, lado, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            Graphics.Blit(textura, chica);
            var anterior = RenderTexture.active;
            RenderTexture.active = chica;
            var lectura = new Texture2D(lado, lado, TextureFormat.RGBA32, false);
            lectura.ReadPixels(new Rect(0, 0, lado, lado), 0, 0);
            RenderTexture.active = anterior;
            RenderTexture.ReleaseTemporary(chica);
            Color suma = Color.clear;
            foreach (var c in lectura.GetPixels()) suma += c;
            Object.Destroy(lectura);
            return suma / (lado * lado);
        }

        void Capturar(string personaje, string nombre)
        {
            const int ancho = 1280, alto = 720;
            var objeto = new GameObject("CamaraDePrueba");
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 35f;
            var centro = avatar.transform.position + Vector3.up * 0.95f;
            objeto.transform.position = centro + avatar.transform.rotation * new Vector3(1.2f, 0.3f, 3.6f);
            objeto.transform.LookAt(centro);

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
            string carpeta = Path.Combine(Application.dataPath, "..", "Capturas", "Cuerpo", personaje);
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
            Object.Destroy(imagen);
            Object.Destroy(destino);
            Object.Destroy(objeto);
        }
    }
}
