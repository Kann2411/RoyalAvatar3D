// TEMPORAL: graba un video y las poses para revisarlos fuera de Unity. Se borra al terminar.
using System;
using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Animations;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.Playables;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoyalGames.Mundo.Pruebas
{
    public class GrabarDemo
    {
        static readonly string[] Personajes = { "Mujer", "Hombre" };

        Keyboard teclado;
        ControlAvatar avatar;

        static string Ruta(string archivo) => Path.Combine(Application.dataPath, "..", "Logs", archivo);

        [UnitySetUp]
        public IEnumerator Preparar()
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 60f;
            InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
            InputSystem.settings.editorInputBehaviorInPlayMode =
                InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
            teclado = InputSystem.AddDevice<Keyboard>("TecladoDeDemo");
            teclado.MakeCurrent();
            SceneManager.LoadScene("PruebaAvatar");
            yield return null;
            yield return null;
            avatar = Object.FindAnyObjectByType<ControlAvatar>();
        }

        [UnityTearDown]
        public IEnumerator Limpiar()
        {
            Time.captureDeltaTime = 0f;
            InputSystem.RemoveDevice(teclado);
            yield return null;
        }

        /// <summary>Cada clip suelto, cuadro por cuadro, tal como queda después de pasar por Humanoid.</summary>
        [UnityTest]
        public IEnumerator VolcarClips([ValueSource(nameof(Personajes))] string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            yield return null;
            var copia = Object.Instantiate(avatar.Animador.gameObject);
            copia.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            copia.transform.localScale = Vector3.one;
            var animador = copia.GetComponent<Animator>();
            var clips = animador.runtimeAnimatorController.animationClips.Distinct().ToArray();
            animador.runtimeAnimatorController = null;
            animador.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            var huesos = Grabadora.Huesos(copia.transform);

            using (var salida = new BinaryWriter(File.Create(Ruta($"clips-{personaje}.bin"))))
            {
                salida.Write(huesos.Length);
                foreach (var h in huesos) salida.Write(h.name);
                salida.Write(clips.Length);
                foreach (var clip in clips)
                {
                    int cuadros = Mathf.RoundToInt(clip.length * 30f) + 1;
                    salida.Write(clip.name);
                    salida.Write(cuadros);
                    salida.Write(clip.length);
                    var grafo = PlayableGraph.Create("Volcar");
                    grafo.SetTimeUpdateMode(DirectorUpdateMode.Manual);
                    var reproductor = AnimationClipPlayable.Create(grafo, clip);
                    reproductor.SetApplyFootIK(true);
                    AnimationPlayableOutput.Create(grafo, "Salida", animador).SetSourcePlayable(reproductor);
                    for (int i = 0; i < cuadros; i++)
                    {
                        // El ultimo cuadro justo en el final daria la vuelta al primero.
                        reproductor.SetTime(Math.Min(i / 30.0, clip.length - 1e-4));
                        grafo.Evaluate();
                        Grabadora.Volcar(salida, huesos);
                    }
                    grafo.Destroy();
                    Debug.Log($"[DEMO] {personaje} {clip.name}: {cuadros} cuadros, {clip.length:0.000} s, " +
                              $"humanoide {clip.isHumanMotion}, repite {clip.isLooping}");
                }
            }
            Object.Destroy(copia);
            yield return null;
        }

        [UnityTest, Timeout(900000)]
        public IEnumerator Recorrido()
        {
            var cuerpo = avatar.GetComponent<CharacterController>();
            cuerpo.enabled = false;
            avatar.transform.position = new Vector3(0f, 0f, -9f);
            cuerpo.enabled = true;
            yield return new WaitForSeconds(1f);

            var grabadora = new GameObject("Grabadora").AddComponent<Grabadora>();
            grabadora.Empezar(avatar, Ruta("demo-juego.mjpeg"), Ruta("demo-frente.mjpeg"), Ruta("demo-poses.bin"));

            yield return Paso(3f);
            yield return Paso(3f, Key.W);
            yield return Paso(2f, Key.W, Key.LeftShift);
            yield return Paso(1.8f);
            yield return Paso(0.1f, Key.H);
            yield return Paso(2.9f);
            yield return Paso(0.1f, Key.S, Key.H);
            yield return Paso(3f, Key.S);
            yield return Paso(1.2f, Key.A);
            yield return Paso(1.8f);
            yield return Paso(0.1f, Key.B);
            yield return Paso(3.4f);
            yield return Paso(0.1f, Key.C);
            yield return Paso(1.9f);
            yield return Paso(0.1f, Key.C);
            yield return Paso(1.9f);
            yield return Paso(0.1f, Key.B);
            yield return Paso(1.4f);
            grabadora.Terminar();
        }

        IEnumerator Paso(float segundos, params Key[] teclas)
        {
            InputSystem.QueueStateEvent(teclado, new KeyboardState(teclas));
            int cuadros = Mathf.RoundToInt(segundos * 60f);
            for (int i = 0; i < cuadros; i++) yield return null;
        }
    }

    [DefaultExecutionOrder(5000)]
    class Grabadora : MonoBehaviour
    {
        const int Ancho = 1280, Alto = 720;

        ControlAvatar avatar;
        Camera camaraFrente;
        Canvas lienzo;
        FileStream juego;
        FileStream frente;
        BinaryWriter poses;
        RenderTexture destinoJuego;
        RenderTexture destinoFrente;
        Texture2D lectura;
        Texture2D lecturaFrente;
        float giro;
        int cuadro;

        public static Transform[] Huesos(Transform raiz) => raiz.GetComponentsInChildren<Transform>(true)
            .Where(t => t.name.StartsWith("mixamorig:")).ToArray();

        public static void Volcar(BinaryWriter salida, Transform[] huesos)
        {
            foreach (var h in huesos)
            {
                var p = h.position;
                var q = h.rotation;
                salida.Write(p.x); salida.Write(p.y); salida.Write(p.z);
                salida.Write(q.x); salida.Write(q.y); salida.Write(q.z); salida.Write(q.w);
            }
        }

        public void Empezar(ControlAvatar quien, string rutaJuego, string rutaFrente, string rutaPoses)
        {
            avatar = quien;
            juego = File.Create(rutaJuego);
            frente = File.Create(rutaFrente);
            poses = new BinaryWriter(File.Create(rutaPoses));
            var huesos = Huesos(avatar.Animador.transform);
            poses.Write(huesos.Length);
            foreach (var h in huesos) poses.Write(h.name);

            destinoJuego = new RenderTexture(Ancho, Alto, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            destinoFrente = new RenderTexture(Alto, Alto, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            lectura = new Texture2D(Ancho, Alto, TextureFormat.RGB24, false);
            lecturaFrente = new Texture2D(Alto, Alto, TextureFormat.RGB24, false);
            camaraFrente = new GameObject("CamaraFrente").AddComponent<Camera>();
            camaraFrente.fieldOfView = 34f;
            camaraFrente.nearClipPlane = 0.1f;
            camaraFrente.enabled = false;
            giro = avatar.transform.eulerAngles.y;

            var principal = Camera.main;
            lienzo = Object.FindAnyObjectByType<Canvas>();
            lienzo.renderMode = RenderMode.ScreenSpaceCamera;
            lienzo.worldCamera = principal;
            lienzo.planeDistance = 0.5f;
        }

        void LateUpdate()
        {
            if (poses == null) return;
            var raiz = avatar.transform;
            poses.Write(avatar.Actual.nombre);
            poses.Write(avatar.VelocidadActual);
            poses.Write(raiz.position.x); poses.Write(raiz.position.y); poses.Write(raiz.position.z);
            poses.Write(raiz.eulerAngles.y);
            Volcar(poses, Huesos(avatar.Animador.transform));

            giro = Mathf.LerpAngle(giro, raiz.eulerAngles.y, 1f - Mathf.Exp(-2.5f * Time.deltaTime));
            var centro = raiz.position + Vector3.up * 0.9f;
            camaraFrente.transform.position = centro + Quaternion.Euler(0f, giro, 0f) * new Vector3(1.1f, 0.25f, 3.4f);
            camaraFrente.transform.LookAt(centro);
            if (cuadro++ % 2 != 0) return;
            Foto(Camera.main, destinoJuego, lectura, juego);
            Foto(camaraFrente, destinoFrente, lecturaFrente, frente);
        }

        static void Foto(Camera camara, RenderTexture destino, Texture2D lectura, FileStream salida)
        {
            var anterior = camara.targetTexture;
            camara.targetTexture = destino;
            camara.Render();
            RenderTexture.active = destino;
            lectura.ReadPixels(new Rect(0, 0, destino.width, destino.height), 0, 0);
            RenderTexture.active = null;
            camara.targetTexture = anterior;
            var datos = lectura.EncodeToJPG(88);
            salida.Write(datos, 0, datos.Length);
        }

        public void Terminar()
        {
            poses.Dispose();
            poses = null;
            juego.Dispose();
            frente.Dispose();
            Debug.Log($"[DEMO] recorrido grabado: {cuadro} cuadros");
        }
    }
}
