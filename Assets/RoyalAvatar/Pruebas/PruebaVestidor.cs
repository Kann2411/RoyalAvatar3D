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
    /// sobre la cabeza mientras camina y baila. Con la ropa, que venga puesta y siga al cuerpo.
    /// Guarda imágenes de cerca en Capturas.
    /// </summary>
    public class PruebaVestidor
    {
        static readonly string[] Personajes = { "Mujer", "Hombre" };
        static readonly Ranura[] RopaInicial = { Ranura.Torso, Ranura.Piernas, Ranura.Pies };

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

        [UnityTest]
        public IEnumerator EmpiezaVestidoYLaRopaSigueAlCuerpo([ValueSource(nameof(Personajes))] string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            yield return new WaitForSeconds(0.5f);
            var vestidor = avatar.Animador.GetComponent<VestidorAvatar>();
            var cuerpo = avatar.Animador.GetComponent<CuerpoAvatar>();
            var ropa = RopaInicial.Select(r =>
            {
                Assert.IsNotNull(vestidor.ObjetoEn(r), $"El avatar empieza sin nada en {r}");
                return vestidor.ObjetoEn(r).GetComponent<SkinnedMeshRenderer>();
            }).ToArray();

            var cuerpos = new[] { ("normal", 0f, 0f), ("gordo", 1f, 0f), ("delgado", -1f, 0f), ("musculoso", 0f, 1f) };
            foreach (var (nombre, peso, musculo) in cuerpos)
            {
                Teclas();
                cuerpo.Aplicar(new DatosCuerpo { peso = peso, musculo = musculo });
                yield return new WaitForSeconds(0.8f);
                foreach (var tela in ropa)
                    Assert.AreEqual(Mathf.Max(peso, 0f) * 100f, Forma(tela, CuerpoAvatar.FormaGordo));
                Assert.AreEqual(musculo * 100f, Forma(vestidor.Piel, CuerpoAvatar.FormaMusculoso));
                foreach (var tela in ropa) RevisarTela(tela, vestidor.Piel, nombre + " quieto");
                Capturar($"r-{nombre}-frente", 20f, true);
                Capturar($"r-{nombre}-atras", 200f, true);
                Capturar($"e-{nombre}-frente", 25f, true, 0.88f, 3.9f);
                Capturar($"e-{nombre}-atras", 205f, true, 0.88f, 3.9f);
                Capturar($"p-{nombre}-pies", 35f, true, 0.1f, 1.3f);

                Teclas(Key.W, Key.LeftShift);
                yield return new WaitForSeconds(0.7f);
                foreach (var tela in ropa) RevisarTela(tela, vestidor.Piel, nombre + " corriendo");
                Capturar($"r-{nombre}-correr", 40f, true);
                Capturar($"e-{nombre}-correr", 75f, true, 0.88f, 3.9f);
            }

            Teclas();
            cuerpo.Aplicar(new DatosCuerpo());
            yield return Pulsar(Key.B);
            for (int i = 0; i < 4; i++)
            {
                yield return new WaitForSeconds(0.7f);
                foreach (var tela in ropa) RevisarTela(tela, vestidor.Piel, "bailando");
                Capturar($"e-bailar-{i}", 20f, true, 0.88f, 3.9f);
            }
        }

        [UnityTest]
        public IEnumerator SeSacaLaRopaYVuelveLaPiel([ValueSource(nameof(RopaInicial))] Ranura ranura)
        {
            var tecla = ranura == Ranura.Torso ? Key.R : ranura == Ranura.Piernas ? Key.T : Key.Z;
            var mujer = avatar.Animador.GetComponent<VestidorAvatar>();
            long vestida = Triangulos(mujer.Piel);
            yield return Pulsar(tecla);
            Assert.IsTrue(mujer.ObjetoEn(ranura) == null, $"La tecla {tecla} no sacó la prenda");
            Assert.AreEqual(RopaInicial.Length - 1, RopaInicial.Count(r => mujer.ObjetoEn(r) != null));
            Assert.Greater(Triangulos(mujer.Piel), vestida, "No volvió la piel de abajo");

            // El hombre estaba oculto y tiene que aparecer igual, sin volver a ponérsela solo.
            yield return Pulsar(Key.C);
            yield return null;
            var hombre = avatar.Animador.GetComponent<VestidorAvatar>();
            Assert.AreEqual("Hombre", avatar.Actual.nombre);
            Assert.IsTrue(hombre.ObjetoEn(ranura) == null);
            yield return Pulsar(tecla);
            Assert.IsNotNull(hombre.ObjetoEn(ranura));
            Assert.IsNotNull(mujer.ObjetoEn(ranura));
        }

        [UnityTest]
        public IEnumerator ElPeloCalzaConYSinCorona([ValueSource(nameof(Personajes))] string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            yield return new WaitForSeconds(0.5f);
            var vestidor = avatar.Animador.GetComponent<VestidorAvatar>();
            var colorInicial = vestidor.ColorPelo;
            Assert.AreEqual(personaje == "Mujer" ? "PeloMelena" : "PeloCorto", vestidor.PiezaEn(Ranura.Pelo)?.name);

            for (int i = 0; i < 2; i++)
            {
                string peinado = vestidor.PiezaEn(Ranura.Pelo).name;
                var pelo = vestidor.ObjetoEn(Ranura.Pelo).GetComponent<SkinnedMeshRenderer>();
                Assert.AreEqual(0f, Forma(pelo, VestidorAvatar.FormaBajoGorro));
                RevisarTela(pelo, vestidor.Piel, peinado, 0.09f);
                Capturar($"h-{peinado}-frente", 20f);
                Capturar($"h-{peinado}-lado", 90f);
                Capturar($"h-{peinado}-atras", 200f);

                yield return Pulsar(Key.V);
                yield return null;
                Assert.AreEqual(100f, Forma(pelo, VestidorAvatar.FormaBajoGorro), "La corona no aplasta el pelo");
                RevisarPeloBajoCorona(pelo, Corona(), $"{personaje} {peinado}");
                Capturar($"h-{peinado}-corona-frente", 20f);
                Capturar($"h-{peinado}-corona-atras", 200f);
                yield return Pulsar(Key.V);
                yield return null;
                Assert.AreEqual(0f, Forma(pelo, VestidorAvatar.FormaBajoGorro), "El pelo quedó aplastado sin corona");

                // La L también pasa por los 26 peinados y por la cabeza pelada: acá se busca el otro básico (corto o
                // melena). De los demás se ocupa TodosLosPeinadosCalzan.
                for (int k = 0; k < 40; k++)
                {
                    yield return Pulsar(Key.L);
                    yield return null;
                    var pieza = vestidor.PiezaEn(Ranura.Pelo);
                    if (pieza != null && !pieza.name.StartsWith("Pelo_")) break;
                }
                Assert.AreNotEqual(peinado, vestidor.PiezaEn(Ranura.Pelo).name, "La tecla L no cambió el peinado");
                Assert.AreEqual(colorInicial, vestidor.ColorPelo);
            }

            for (int i = 0; i < 8; i++)
            {
                var antes = vestidor.ColorPelo;
                yield return Pulsar(Key.K);
                yield return null;
                Assert.AreNotEqual(antes, vestidor.ColorPelo, "La tecla K no cambió el color");
                var tinte = new MaterialPropertyBlock();
                vestidor.ObjetoEn(Ranura.Pelo).GetComponent<Renderer>().GetPropertyBlock(tinte);
                Assert.AreNotEqual(Color.clear, tinte.GetColor("_BaseColor"), "El pelo no se tiñó");
                Capturar($"h-color-{i}", 25f);
            }
            Assert.AreEqual(colorInicial, vestidor.ColorPelo, "La K no da la vuelta a todos los colores");

            Teclas(Key.W, Key.LeftShift);
            yield return new WaitForSeconds(0.7f);
            RevisarTela(vestidor.ObjetoEn(Ranura.Pelo).GetComponent<SkinnedMeshRenderer>(), vestidor.Piel, "corriendo", 0.09f);
            Capturar("h-correr", 60f);
            Teclas();
            yield return Pulsar(Key.B);
            for (int i = 0; i < 3; i++)
            {
                yield return new WaitForSeconds(0.8f);
                Capturar($"h-bailar-{i}", 20f);
            }
        }

        /// <summary>La L recorre todos los peinados del personaje y cada uno calza con y sin corona.</summary>
        [UnityTest]
        public IEnumerator TodosLosPeinadosCalzan([ValueSource(nameof(Personajes))] string personaje)
        {
            avatar.Usar(Array.IndexOf(Personajes, personaje));
            yield return new WaitForSeconds(0.5f);
            var vestidor = avatar.Animador.GetComponent<VestidorAvatar>();
            var vistos = new System.Collections.Generic.List<string>();
            for (int i = 0; i < 40; i++)
            {
                yield return Pulsar(Key.L);
                yield return null;
                var pieza = vestidor.PiezaEn(Ranura.Pelo);
                if (pieza == null) continue;
                if (vistos.Contains(pieza.name)) break;
                vistos.Add(pieza.name);
                var pelo = vestidor.ObjetoEn(Ranura.Pelo).GetComponent<SkinnedMeshRenderer>();
                // Las púas y las colas se separan más que un pelo corto.
                RevisarTela(pelo, vestidor.Piel, pieza.name, 0.25f);
                Capturar($"p-{pieza.name}-frente", 20f);
                Capturar($"p-{pieza.name}-atras", 200f);
                yield return Pulsar(Key.V);
                yield return null;
                Assert.AreEqual(100f, Forma(pelo, VestidorAvatar.FormaBajoGorro), $"{pieza.name}: la corona no aplasta el pelo");
                RevisarPeloBajoCorona(pelo, Corona(), $"{personaje} {pieza.name}");
                Capturar($"p-{pieza.name}-corona", 40f);
                yield return Pulsar(Key.V);
                yield return null;
            }
            Assert.AreEqual(personaje == "Mujer" ? 16 : 14, vistos.Count, "Peinados: " + string.Join(", ", vistos));
        }

        /// <summary>A la altura del aro, ningún mechón asoma por afuera.</summary>
        static void RevisarPeloBajoCorona(SkinnedMeshRenderer pelo, GameObject corona, string nombre)
        {
            var malla = new Mesh();
            pelo.BakeMesh(malla, true);
            var t = corona.GetComponentInChildren<MeshFilter>().transform;
            float peor = 0f;
            foreach (var v in malla.vertices)
            {
                var p = t.InverseTransformPoint(pelo.transform.TransformPoint(v));
                if (p.y > 0.002f && p.y < 0.03f) peor = Mathf.Max(peor, new Vector2(p.x, p.z).magnitude);
            }
            Object.Destroy(malla);
            Debug.Log($"[RoyalGames] {nombre}: el pelo llega a {peor * 1000f:0.0} mm del centro del aro");
            Assert.That(peor, Is.InRange(0.08f, 0.112f), $"{nombre}: el pelo atraviesa la corona");
        }

        static float Forma(SkinnedMeshRenderer malla, string forma) =>
            malla.GetBlendShapeWeight(CuerpoAvatar.IndiceForma(malla.sharedMesh, forma));

        static long Triangulos(SkinnedMeshRenderer malla) => malla.sharedMesh.GetIndexCount(0) / 3;

        /// <summary>La tela tiene que ir pegada al cuerpo en cualquier pose: ni estirada ni en otro lugar.</summary>
        static void RevisarTela(SkinnedMeshRenderer tela, SkinnedMeshRenderer piel, string momento,
            float maximo = 0.06f)
        {
            var mallaTela = new Mesh();
            var mallaPiel = new Mesh();
            tela.BakeMesh(mallaTela);
            piel.BakeMesh(mallaPiel);
            var puntosPiel = mallaPiel.vertices;
            var puntosTela = mallaTela.vertices;
            float peor = 0f;
            for (int i = 0; i < puntosTela.Length; i += 15)
            {
                float cerca = float.MaxValue;
                foreach (var p in puntosPiel) cerca = Mathf.Min(cerca, (p - puntosTela[i]).sqrMagnitude);
                peor = Mathf.Max(peor, Mathf.Sqrt(cerca));
            }
            Object.Destroy(mallaTela);
            Object.Destroy(mallaPiel);
            Debug.Log($"[RoyalGames] {tela.name} {momento}: a lo sumo a {peor * 100f:0.0} cm del cuerpo");
            Assert.Less(peor, maximo, $"{momento}: {tela.name} se separa del cuerpo");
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

        void Capturar(string nombre, float giro, bool cuerpo = false, float altura = 1.15f, float distancia = 2.3f)
        {
            const int ancho = 1280, alto = 720;
            var cabeza = avatar.Animador.GetComponent<VestidorAvatar>().HuesoCabeza.position + Vector3.up * 0.12f;
            var objeto = new GameObject("CamaraDePrueba");
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 30f;
            objeto.transform.position = cabeza +
                Quaternion.Euler(0f, giro, 0f) * (avatar.transform.rotation * new Vector3(0f, 0.25f, 1.1f));
            if (cuerpo)
            {
                cabeza = avatar.transform.position + Vector3.up * altura;
                objeto.transform.position = cabeza +
                    Quaternion.Euler(0f, giro, 0f) * (avatar.transform.rotation * new Vector3(0f, 0.15f, distancia));
            }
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
