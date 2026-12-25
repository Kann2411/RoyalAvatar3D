using System.Collections;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace RoyalGames.Mundo.Pruebas
{
    /// <summary>Juega la escena con un teclado simulado y guarda imágenes en la carpeta Capturas.</summary>
    public class PruebaAvatar
    {
        Keyboard teclado;
        InputSettings.BackgroundBehavior fondoAnterior;
        InputSettings.EditorInputBehaviorInPlayMode editorAnterior;
        ControlAvatar avatar;

        [UnitySetUp]
        public IEnumerator Preparar()
        {
            Application.runInBackground = true;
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
            InputSystem.RemoveDevice(teclado);
            InputSystem.settings.backgroundBehavior = fondoAnterior;
            InputSystem.settings.editorInputBehaviorInPlayMode = editorAnterior;
            yield return null;
        }

        [UnityTest]
        public IEnumerator QuietoYApoyadoEnElPiso()
        {
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(0f, avatar.transform.position.y, 0.06f, "No está apoyado en el piso");
            RevisarBrazos();
            Capturar("1-quieto");
        }

        [UnityTest]
        public IEnumerator Camina()
        {
            var inicio = avatar.transform.position;
            Teclas(Key.W);
            yield return new WaitForSeconds(1.5f);
            Assert.AreEqual(ControlAvatar.VelocidadCaminar, avatar.VelocidadActual, 0.1f);
            Assert.Greater(Vector3.Distance(inicio, avatar.transform.position), 1.5f);
            RevisarBrazos();
            Capturar("2-caminar");
        }

        [UnityTest]
        public IEnumerator Corre()
        {
            var inicio = avatar.transform.position;
            Teclas(Key.W, Key.LeftShift);
            yield return new WaitForSeconds(1.2f);
            Assert.AreEqual(ControlAvatar.VelocidadCorrer, avatar.VelocidadActual, 0.2f);
            Assert.Greater(Vector3.Distance(inicio, avatar.transform.position), 3f);
            Capturar("3-correr");
        }

        [UnityTest]
        public IEnumerator SaludaMientrasCamina()
        {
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
        public IEnumerator BailaYParaAlCaminar()
        {
            Teclas(Key.B);
            yield return null;
            yield return null;
            Teclas();
            yield return new WaitForSeconds(3f);
            Assert.IsTrue(avatar.Animador.GetCurrentAnimatorStateInfo(0).IsName("Bailar"));
            Capturar("5-bailar");
            Teclas(Key.W);
            yield return new WaitForSeconds(0.6f);
            Assert.IsTrue(avatar.Animador.GetCurrentAnimatorStateInfo(0).IsName("Moverse"));
        }

        void Teclas(params Key[] teclas) => InputSystem.QueueStateEvent(teclado, new KeyboardState(teclas));

        Transform Hueso(HumanBodyBones hueso) => avatar.Animador.GetBoneTransform(hueso);

        /// <summary>Con la pose de referencia mal definida, los brazos se cruzan o se meten en el torso.</summary>
        void RevisarBrazos()
        {
            float Lateral(HumanBodyBones hueso) => avatar.transform.InverseTransformPoint(Hueso(hueso).position).x;
            Assert.Greater(Lateral(HumanBodyBones.RightLowerArm), 0.18f, "El codo derecho se mete en el torso");
            Assert.Less(Lateral(HumanBodyBones.LeftLowerArm), -0.18f, "El codo izquierdo se mete en el torso");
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

        static void Guardar(Camera camara, string nombre, int ancho, int alto)
        {
            var destino = new RenderTexture(ancho, alto, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB);
            camara.targetTexture = destino;
            camara.Render();
            RenderTexture.active = destino;
            var imagen = new Texture2D(ancho, alto, TextureFormat.RGB24, false);
            imagen.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
            RenderTexture.active = null;
            camara.targetTexture = null;
            string carpeta = Path.Combine(Application.dataPath, "..", "Capturas");
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());
            Object.Destroy(imagen);
            Object.Destroy(destino);
        }
    }
}
