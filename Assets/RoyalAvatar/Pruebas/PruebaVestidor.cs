using System;
using System.Collections;
using System.IO;
using System.Linq;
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
    /// Pone la corona con la tecla V en cada personaje, revisa que quede derecha, al frente y
    /// sobre la cabeza mientras camina y baila, y guarda imágenes de cerca en Capturas.
    /// </summary>
    public class PruebaVestidor
    {
        static readonly string[] Personajes = { "Mujer", "Hombre" };

        Keyboard teclado;
        InputSettings.BackgroundBehavior fondoAnterior;
        InputSettings.EditorInputBehaviorInPlayMode editorAnterior;
        ControlAvatar avatar;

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
        public IEnumerator LaCoronaCalzaEnLaCabeza([ValueSource(nameof(Personajes))] string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            yield return Pulsar(Key.V);
            yield return new WaitForSeconds(1f);

            var corona = Corona();
            Assert.IsNotNull(corona, "La tecla V no puso la corona");
            Revisar(corona, "quieto");
            Capturar("v1-corona-frente", 0f);
            Capturar("v2-corona-lado", 90f);
            Capturar("v3-corona-atras", 160f);

            Teclas(Key.W);
            yield return new WaitForSeconds(1.2f);
            Revisar(corona, "caminando");
            Capturar("v4-corona-caminar", 30f);

            yield return Pulsar(Key.B);
            for (int i = 0; i < 6; i++)
            {
                yield return new WaitForSeconds(0.5f);
                Revisar(corona, "bailando", 50f);
            }
            Capturar("v5-corona-bailar", 30f);

            yield return Pulsar(Key.V);
            yield return null;
            Assert.IsTrue(Corona() == null, "La tecla V no sacó la corona");
        }

        [UnityTest]
        public IEnumerator SigueConLaCoronaAlCambiarDePersonaje()
        {
            yield return Pulsar(Key.V);
            yield return Pulsar(Key.C);
            yield return new WaitForSeconds(0.3f);
            Assert.AreEqual("Hombre", avatar.Actual.nombre);
            Assert.IsNotNull(Corona(), "El hombre no tiene la corona");
            Assert.AreEqual(2, avatar.GetComponentsInChildren<VestidorAvatar>(true)
                .Count(v => v.PiezaEn(Ranura.Cabeza) != null));
        }

        GameObject Corona() => avatar.Animador.GetComponent<VestidorAvatar>().ObjetoEn(Ranura.Cabeza);

        /// <summary>Derecha, con la gema al frente, del ancho de la cabeza y apoyada en la parte de arriba.</summary>
        void Revisar(GameObject corona, string momento, float inclinacionMaxima = 30f)
        {
            var nombre = $"{avatar.Actual.nombre} {momento}";
            var cabeza = avatar.Animador.GetComponent<VestidorAvatar>().HuesoCabeza;
            var malla = corona.GetComponentInChildren<MeshFilter>().sharedMesh;
            var t = corona.GetComponentInChildren<MeshFilter>().transform;

            float inclinacion = Vector3.Angle(t.up, Vector3.up);
            Assert.Less(inclinacion, inclinacionMaxima, $"{nombre}: la corona está torcida ({inclinacion:0}°)");

            var ancho = t.TransformVector(Vector3.right * malla.bounds.size.x).magnitude;
            Assert.That(ancho, Is.InRange(0.18f, 0.3f), $"{nombre}: la corona mide {ancho:0.00} m de ancho");

            // La base queda entre la nuca y la coronilla, a la altura de la frente o más arriba.
            var base_ = t.TransformPoint(new Vector3(malla.bounds.center.x, 0f, malla.bounds.center.z));
            float sobreCabeza = Vector3.Dot(base_ - cabeza.position, t.up);
            Assert.That(sobreCabeza, Is.InRange(0.12f, 0.3f), $"{nombre}: la base está a {sobreCabeza:0.00} m del cuello");

            // La gema grande va adelante: en el FBX, el frente es +Z.
            float frente = avatar.transform.InverseTransformDirection(t.forward).z;
            if (momento == "quieto") Assert.Greater(frente, 0.9f, $"{nombre}: la corona no mira al frente");
            Debug.Log($"[RoyalGames] {nombre}: corona {ancho:0.000} m, base a {sobreCabeza:0.000} m del cuello, " +
                      $"inclinada {inclinacion:0}°");
        }

        IEnumerator Pulsar(Key tecla)
        {
            Teclas(tecla);
            yield return null;
            yield return null;
            Teclas();
        }

        void Teclas(params Key[] teclas) => InputSystem.QueueStateEvent(teclado, new KeyboardState(teclas));

        void Capturar(string nombre, float giro)
        {
            const int ancho = 1280, alto = 720;
            var cabeza = avatar.Animador.GetComponent<VestidorAvatar>().HuesoCabeza.position + Vector3.up * 0.12f;
            var objeto = new GameObject("CamaraDePrueba");
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 30f;
            objeto.transform.position = cabeza +
                Quaternion.Euler(0f, giro, 0f) * (avatar.transform.rotation * new Vector3(0f, 0.25f, 1.1f));
            objeto.transform.LookAt(cabeza);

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
            Object.Destroy(objeto);
        }
    }
}
