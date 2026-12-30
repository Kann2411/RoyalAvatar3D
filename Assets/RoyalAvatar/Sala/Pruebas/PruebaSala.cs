using System.Collections;
using System.IO;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace RoyalGames.Mundo.Pruebas
{
    /// <summary>
    /// Abre la sala del vestidor, revisa que el avatar esté parado en la tarima y que cada encuadre
    /// lo muestre, y guarda imágenes en Capturas/Sala.
    /// </summary>
    public class PruebaSala
    {
        const string Escena = "Assets/RoyalAvatar/Sala/SalaVestidor.unity";
        const float AltoTarima = 0.25f;
        static readonly string[] Personajes = { "Mujer", "Hombre" };

        SalaVestidor sala;
        CamaraVestidor camara;
        Camera ojo;

        [UnitySetUp]
        public IEnumerator Preparar()
        {
            Application.runInBackground = true;
            Time.captureDeltaTime = 1f / 60f;
#if UNITY_EDITOR
            yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                Escena, new UnityEngine.SceneManagement.LoadSceneParameters(UnityEngine.SceneManagement.LoadSceneMode.Single));
#endif
            yield return null;
            yield return null;
            sala = Object.FindAnyObjectByType<SalaVestidor>();
            Assert.IsNotNull(sala, "No está la sala del vestidor en la escena");
            camara = sala.Camara;
            ojo = camara.GetComponent<Camera>();
        }

        [UnityTearDown]
        public IEnumerator Limpiar()
        {
            Time.captureDeltaTime = 0f;
            yield return null;
        }

        Animator Animador => sala.GetComponent<ControlAvatar>().Animador;

        [UnityTest]
        public IEnumerator ElAvatarEstaParadoEnLaTarima([ValueSource(nameof(Personajes))] string personaje)
        {
            sala.Personaje(System.Array.IndexOf(Personajes, personaje));
            yield return new WaitForSeconds(1f);
            Assert.AreEqual(personaje, Animador.name);
            Assert.IsFalse(sala.GetComponent<ControlAvatar>().enabled, "En la sala el avatar no tiene que caminar");

            foreach (var hueso in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot })
            {
                var pie = Animador.GetBoneTransform(hueso).position;
                Assert.That(pie.y - AltoTarima, Is.InRange(0.03f, 0.18f), $"{personaje}: el pie está a {pie.y - AltoTarima:0.00} m de la tarima");
                Assert.Less(new Vector2(pie.x, pie.z).magnitude, 0.6f, $"{personaje}: el pie está fuera de la tarima");
            }
        }

        [UnityTest]
        public IEnumerator CadaEncuadreMuestraLoQueTiene([ValueSource(nameof(Personajes))] string personaje)
        {
            sala.Personaje(System.Array.IndexOf(Personajes, personaje));
            var cabeza = Animador.GetBoneTransform(HumanBodyBones.Head);
            var pies = new[] { HumanBodyBones.LeftToes, HumanBodyBones.RightToes }.Select(Animador.GetBoneTransform).ToArray();

            camara.Usar(0);
            yield return new WaitForSeconds(2f);
            Visible(cabeza.position + Vector3.up * 0.12f, "la coronilla en Cuerpo");
            foreach (var p in pies) Visible(p.position, "los pies en Cuerpo");
            Capturar(personaje, "1-cuerpo");

            camara.Usar(1);
            yield return new WaitForSeconds(2f);
            var enPantalla = Visible(cabeza.position + Vector3.up * 0.06f, "la cara en Cara");
            Assert.That(enPantalla.y, Is.InRange(0.3f, 0.85f), "La cara no queda centrada");
            Assert.Less(Vector3.Distance(ojo.transform.position, cabeza.position), 1.4f, "La cámara no se acercó a la cara");
            Capturar(personaje, "2-cara");

            camara.Usar(2);
            yield return new WaitForSeconds(2f);
            foreach (var p in pies) Visible(p.position, "los pies en Pies");
            Capturar(personaje, "3-pies");

            camara.Usar(0);
            camara.GirarAvatar(150f);
            yield return new WaitForSeconds(1.5f);
            Assert.That(Mathf.DeltaAngle(sala.transform.eulerAngles.y, 150f), Is.InRange(-3f, 3f), "El avatar no giró");
            Capturar(personaje, "4-espalda");
            camara.GirarAvatar(-150f);
            yield return new WaitForSeconds(1.5f);
        }

        [UnityTest]
        public IEnumerator PrendasYGestos()
        {
            yield return new WaitForSeconds(0.5f);
            Assert.Greater(sala.Piezas.Length, 0, "El menú no tiene prendas");
            // Algunas prendas (la remera) ya vienen puestas: primero se sacan todas.
            foreach (var pieza in sala.Piezas.Where(sala.Puesta).ToArray()) sala.Alternar(pieza);
            // Las remeras del vestidor 2D son de hombre o de mujer: se prueban las de la mujer, que está a la vista.
            foreach (var pieza in sala.Piezas.Where(p => p.SirveA("Mujer")))
            {
                Assert.IsFalse(sala.Puesta(pieza), $"No se sacó {pieza.name}");
                sala.Alternar(pieza);
                yield return null;
                Assert.IsTrue(sala.Puesta(pieza), $"No se puso {pieza.name}");
            }
            camara.Usar(1);
            sala.Saludar();
            yield return new WaitForSeconds(1.2f);
            Assert.IsTrue(Animador.GetBool("Saludando"), "No saluda");
            Capturar("Mujer", "5-prendas-saludo");

            sala.Personaje(1);
            yield return null;
            // Dos piezas de la misma ranura (los peinados) se reemplazan: queda puesta la última.
            // Al hombre solo le llegan las que tienen versión para los dos.
            var puestas = sala.Piezas.Where(p => p.SirveA("Mujer") && p.SirveA("Hombre"))
                .GroupBy(p => p.ranura).Select(g => g.Last()).ToArray();
            foreach (var pieza in puestas) Assert.IsTrue(sala.Puesta(pieza), $"El hombre no tiene {pieza.name}");
            camara.Usar(0);
            sala.Bailar();
            yield return new WaitForSeconds(2f);
            Assert.IsTrue(Animador.GetBool("Bailando"), "No baila");
            Capturar("Hombre", "6-prendas-baile");

            sala.Bailar();
            foreach (var pieza in puestas)
            {
                sala.Alternar(pieza);
                Assert.IsFalse(sala.Puesta(pieza), $"No se sacó {pieza.name}");
            }
        }

        [UnityTest]
        public IEnumerator LaSalaEsLivianaParaCelulares()
        {
            yield return null;
            var renderers = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
            // Con el batching estático todas las piezas comparten una malla combinada: se cuenta una vez cada malla.
            long triangulos = renderers.Select(r => r.GetComponent<MeshFilter>()).Where(f => f != null && f.sharedMesh != null)
                .Select(f => f.sharedMesh).Distinct()
                .Sum(m => Enumerable.Range(0, m.subMeshCount).Sum(i => (long)m.GetIndexCount(i)) / 3);
            int luces = Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length;
            Debug.Log($"[RoyalGames] Sala: {triangulos} triángulos, {renderers.Length} objetos, {luces} luces");
            Assert.Less(triangulos, 100000, "La sala tiene demasiados triángulos para celulares");
            // Principal, foco y 6 puntuales; ningún objeto recibe más de 4 a la vez.
            Assert.LessOrEqual(luces, 8, "Demasiadas luces");

            // De paso, una vista desde el costado.
            var anterior = camara.enabled;
            camara.enabled = false;
            ojo.transform.position = new Vector3(2.6f, 1.45f, 3.4f);
            ojo.transform.LookAt(new Vector3(0f, 1.15f, 0f));
            Capturar("Mujer", "7-costado");
            camara.enabled = anterior;
        }

        [UnityTest]
        public IEnumerator LosEspejosReflejan()
        {
            // Con la cámara del vestidor de frente se ven los dos espejos: los dos tienen que reflejar.
            camara.Usar(0);
            yield return new WaitForSeconds(1f);
            // En batchmode la pantalla no se dibuja sola: la captura hace dibujar la cámara y sus espejos.
            Capturar("Mujer", "8-frente-espejos");
            var espejos = Object.FindObjectsByType<EspejoPlano>(FindObjectsSortMode.None);
            Assert.AreEqual(2, espejos.Length, "Tiene que haber dos espejos con reflejo");
            foreach (var e in espejos)
            {
                Assert.IsNotNull(e.Textura, $"{e.name} no dibujó su reflejo");
                var anterior = RenderTexture.active;
                RenderTexture.active = e.Textura;
                var muestra = new Texture2D(e.Textura.width, e.Textura.height, TextureFormat.RGBAFloat, false);
                muestra.ReadPixels(new Rect(0, 0, e.Textura.width, e.Textura.height), 0, 0);
                RenderTexture.active = anterior;
                float luz = muestra.GetPixels().Average(c => c.grayscale);
                Object.Destroy(muestra);
                Debug.Log($"[RoyalGames] Reflejo de {e.name} en {e.transform.position}: brillo medio {luz:0.000}");
                Assert.Greater(luz, 0.01f, $"El reflejo de {e.name} sale negro");
            }

            // Una vista que mira de frente a uno de los espejos, con el avatar adelante.
            camara.enabled = false;
            var espejo = espejos[0].transform;
            ojo.transform.position = espejo.position + espejo.forward * 3.2f + Vector3.up * 1.5f;
            ojo.transform.LookAt(espejo.position + Vector3.up * 1.3f);
            Capturar("Mujer", "9-espejo");
            camara.enabled = true;
        }

        [UnityTest]
        public IEnumerator LaCamaraNoSaleDeLaSala()
        {
            // Con la cámara inclinada al máximo y alejada del todo, en cada encuadre,
            // la cámara tiene que quedar abajo del techo y adentro de la pared.
            var cabeza = Animador.GetBoneTransform(HumanBodyBones.Head);
            string[] nombres = { "cuerpo", "cara", "pies" };
            for (int encuadre = 0; encuadre < 3; encuadre++)
            {
                camara.Usar(encuadre);
                yield return null;
                // Arrastrar hacia abajo inclina la cámara hacia arriba.
                camara.Arrastre(new Vector2(0f, -2000f), true);
                camara.Acercar(-40f);
                yield return new WaitForSeconds(2f);

                var donde = ojo.transform.position;
                float radio = new Vector2(donde.x, donde.z).magnitude;
                Debug.Log($"[RoyalGames] Zoom al máximo en {nombres[encuadre]}: altura {donde.y:0.00} m, a {radio:0.00} m del centro");
                Assert.LessOrEqual(donde.y, camara.AlturaMaxima + 0.02f, $"En {nombres[encuadre]} la cámara sube hasta {donde.y:0.00} m, cerca del techo");
                Assert.LessOrEqual(radio, camara.RadioSala + 0.02f, $"En {nombres[encuadre]} la cámara se va a {radio:0.00} m, contra la pared");
                // En Pies la cámara mira los pies: la cabeza puede quedar justo en el borde.
                var mira = encuadre == 2 ? Animador.GetBoneTransform(HumanBodyBones.LeftToes) : cabeza;
                Visible(mira.position, $"lo que encuadra {nombres[encuadre]} con el zoom al máximo");
                Capturar("Mujer", $"10-zoom-maximo-{nombres[encuadre]}");

                // Acercar tiene que responder enseguida, sin clics perdidos.
                float antes = Vector3.Distance(donde, mira.position);
                camara.Acercar(1f);
                yield return new WaitForSeconds(0.6f);
                Assert.Less(Vector3.Distance(ojo.transform.position, mira.position), antes - 0.15f, $"En {nombres[encuadre]} el primer paso de la rueda no acercó");
            }
            camara.Usar(0);
            yield return new WaitForSeconds(1.5f);
        }

        [UnityTest]
        public IEnumerator GirarALosCostadosNoInclina()
        {
            camara.Usar(0);
            yield return new WaitForSeconds(1f);
            float inclinacion = camara.InclinacionObjetivo;
            float giro = camara.GiroAvatar;

            // Un arrastre a la derecha con la mano algo torcida, como pasa siempre con el mouse.
            camara.Arrastre(new Vector2(6f, -3f), true);
            for (int i = 0; i < 30; i++)
            {
                camara.Arrastre(new Vector2(10f, -4f));
                yield return null;
            }
            Assert.AreEqual(inclinacion, camara.InclinacionObjetivo, 0.001f, "Girar a los costados inclinó la cámara");
            Assert.Greater(camara.GiroAvatar - giro, 60f, "El avatar no giró");

            // Un arrastre vertical sigue inclinando, y no gira al avatar.
            float giroAntes = camara.GiroAvatar;
            camara.Arrastre(new Vector2(1f, -12f), true);
            camara.Arrastre(new Vector2(2f, -20f));
            Assert.Greater(camara.InclinacionObjetivo, inclinacion + 1f, "Arrastrar hacia abajo ya no inclina");
            Assert.AreEqual(giroAntes, camara.GiroAvatar, 0.001f, "Inclinar giró al avatar");

            yield return new WaitForSeconds(1f);
            camara.GirarAvatar(giro - camara.GiroAvatar);
            camara.Usar(0);
            yield return new WaitForSeconds(1.5f);
        }

        Vector3 Visible(Vector3 punto, string que)
        {
            var v = ojo.WorldToViewportPoint(punto);
            Assert.That(v.z, Is.GreaterThan(0f), $"No se ve {que}: queda detrás de la cámara");
            Assert.That(v.x, Is.InRange(0.02f, 0.98f), $"No se ve {que} (x = {v.x:0.00})");
            Assert.That(v.y, Is.InRange(0.02f, 0.98f), $"No se ve {que} (y = {v.y:0.00})");
            return v;
        }

        void Capturar(string personaje, string nombre)
        {
            const int ancho = 1280, alto = 720;
            var destino = new RenderTexture(ancho, alto, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { antiAliasing = 4 };
            ojo.targetTexture = destino;
            ojo.Render();
            RenderTexture.active = destino;
            var imagen = new Texture2D(ancho, alto, TextureFormat.RGB24, false);
            imagen.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
            RenderTexture.active = null;
            ojo.targetTexture = null;
            string carpeta = Path.Combine(Application.dataPath, "..", "Capturas", "Sala");
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(Path.Combine(carpeta, $"{personaje}-{nombre}.png"), imagen.EncodeToPNG());
            Object.Destroy(imagen);
            Object.Destroy(destino);
        }
    }
}
