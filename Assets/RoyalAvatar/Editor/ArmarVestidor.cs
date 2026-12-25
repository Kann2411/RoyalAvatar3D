using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

namespace RoyalGames.Mundo.EditorTools
{
    /// <summary>
    /// Prepara las piezas del vestidor 3D (modelo, materiales y ficha) y se las agrega al jugador,
    /// con la cabeza de cada personaje medida. Lo llama ArmarProyecto al armar el jugador.
    /// </summary>
    public static class ArmarVestidor
    {
        const string Carpeta = "Assets/RoyalAvatar/Vestidor";
        const string Modelos = Carpeta + "/Modelos";
        const string Generado = Carpeta + "/Generado";
        // Una imagen con el nombre de un material es su estampado.
        const string Texturas = Carpeta + "/Texturas";

        // Cortes de la cabeza cada medio centímetro, hasta 15 cm por debajo de la coronilla.
        const float Paso = 0.005f;
        const int Cortes = 31;
        const float GrosorCorte = 0.004f;

        /// <summary>Materiales que trae cada FBX, por nombre, con su color, brillo y metal.</summary>
        static readonly (string nombre, Color color, float brillo, float metal)[] Materiales =
        {
            ("Oro", new Color(0.96f, 0.74f, 0.34f), 0.62f, 0.45f),
            ("Gema", new Color(0.62f, 0.03f, 0.07f), 0.92f, 0f),
            ("Perla", new Color(0.96f, 0.94f, 0.9f), 0.75f, 0f),
            ("Onix", new Color(0.04f, 0.04f, 0.05f), 0.88f, 0.2f),
            ("Diamante", new Color(0.86f, 0.94f, 1f), 0.95f, 0.1f),
            ("Terciopelo", new Color(0.4f, 0.02f, 0.06f), 0.15f, 0f),
            ("RemeraBasica", Color.white, 0.1f, 0f),
            ("TelaBorde", new Color(0.68f, 0.68f, 0.68f), 0.1f, 0f),
            ("PantalonBasico", Color.white, 0.12f, 0f),
            ("PantalonBorde", new Color(0.1f, 0.1f, 0.115f), 0.08f, 0f),
            ("ZapatillasBasicas", Color.white, 0.35f, 0f),
            // En blanco: el color lo pone VestidorAvatar.ColorPelo.
            ("Pelo", Color.white, 0.4f, 0f)
        };

        /// <summary>Peinado y color con que empieza cada personaje. Los dos pueden usar cualquiera.</summary>
        static readonly Dictionary<string, (string peinado, Color color)> PeloInicial =
            new Dictionary<string, (string, Color)>
            {
                ["Mujer"] = ("PeloMelena", Tono("7A4A30")),
                ["Hombre"] = ("PeloCorto", Tono("4A3223"))
            };

        // Los que recorre la tecla K: dos castaños, negro, rubio, cobrizo, blanco, rosa y azul.
        static readonly Color[] ColoresPelo =
            new[] { "7A4A30", "4A3223", "1E1A1C", "D9AE66", "A8482A", "F2F0EC", "E07BA8", "3F62C4" }.Select(Tono).ToArray();

        static Color Tono(string hexa) => ColorUtility.TryParseHtmlString("#" + hexa, out var color)
            ? color
            : throw new Exception("Color mal escrito: " + hexa);

        static PiezaVestidor ArmarCorona() => ArmarPieza("Corona", "3D:Cabeza:Corona", Ranura.Cabeza, p =>
        {
            p.ancla = Ancla.Coronilla;
            p.modelo = Importar("Corona", false);
            p.radioInterior = 0.1f;
            p.hundimiento = 0.06f;
            p.holgura = 0.004f;
            p.inclinacion = 5f;
        });

        public static void Agregar(GameObject jugador)
        {
            var animadores = jugador.GetComponentsInChildren<Animator>(true);
            var corona = ArmarCorona();
            // Lo que llevan todos al crear el avatar.
            var remera = ArmarRopa("RemeraBasica", "3D:Torso:RemeraBasica", Ranura.Torso, animadores);
            var pantalon = ArmarRopa("PantalonBasico", "3D:Piernas:PantalonBasico", Ranura.Piernas, animadores);
            var zapatillas = ArmarRopa("ZapatillasBasicas", "3D:Pies:ZapatillasBasicas", Ranura.Pies, animadores, 0.012f);
            var peinados = new[]
            {
                ArmarRopa("PeloCorto", "3D:Pelo:PeloCorto", Ranura.Pelo, animadores, null),
                ArmarRopa("PeloMelena", "3D:Pelo:PeloMelena", Ranura.Pelo, animadores, null)
            };

            foreach (var animador in animadores)
            {
                var hueso = HuesoCabeza(animador);
                var vestidor = animador.gameObject.AddComponent<VestidorAvatar>();
                var pelo = PeloInicial[animador.name];
                vestidor.Preparar(animador.name, Piel(animador, hueso), hueso, MedirCabeza(animador, hueso),
                    new[] { remera, pantalon, zapatillas, peinados.First(p => p.name == pelo.peinado) }, pelo.color);
            }

            var prueba = new SerializedObject(jugador.AddComponent<PruebaVestidor>());
            prueba.FindProperty("corona").objectReferenceValue = corona;
            prueba.FindProperty("remera").objectReferenceValue = remera;
            prueba.FindProperty("pantalon").objectReferenceValue = pantalon;
            prueba.FindProperty("zapatillas").objectReferenceValue = zapatillas;
            Llenar(prueba.FindProperty("peinados"), peinados, (dato, pieza) => dato.objectReferenceValue = pieza);
            Llenar(prueba.FindProperty("coloresPelo"), ColoresPelo, (dato, color) => dato.colorValue = color);
            prueba.ApplyModifiedPropertiesWithoutUndo();
        }

        static void Llenar<T>(SerializedProperty lista, T[] valores, Action<SerializedProperty, T> poner)
        {
            lista.arraySize = valores.Length;
            for (int i = 0; i < valores.Length; i++) poner(lista.GetArrayElementAtIndex(i), valores[i]);
        }

        // ---------- Piezas ----------

        static PiezaVestidor ArmarPieza(string nombre, string clave, Ranura ranura, Action<PiezaVestidor> ajustar)
        {
            CrearCarpeta(Generado);
            string ruta = $"{Generado}/{nombre}.asset";
            var pieza = AssetDatabase.LoadAssetAtPath<PiezaVestidor>(ruta);
            if (pieza == null)
            {
                pieza = ScriptableObject.CreateInstance<PiezaVestidor>();
                AssetDatabase.CreateAsset(pieza, ruta);
            }
            pieza.clave = clave;
            pieza.ranura = ranura;
            ajustar(pieza);
            EditorUtility.SetDirty(pieza);
            return pieza;
        }

        /// <summary>Importa un FBX de Modelos y le pone los materiales del proyecto.</summary>
        static GameObject Importar(string nombre, bool conHuesos)
        {
            string rutaModelo = $"{Modelos}/{nombre}.fbx";
            var importador = (ModelImporter)AssetImporter.GetAtPath(rutaModelo);
            if (importador == null) throw new Exception("No se encontró " + rutaModelo);

            importador.animationType = conHuesos
                ? ModelImporterAnimationType.Generic
                : ModelImporterAnimationType.None;
            if (conHuesos)
            {
                importador.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
                importador.optimizeGameObjects = false;
                importador.importBlendShapes = true;
                importador.importBlendShapeNormals = ModelImporterNormals.Calculate;
            }
            importador.importAnimation = false;
            importador.importCameras = false;
            importador.importLights = false;
            importador.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (var m in Materiales)
                importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), m.nombre), CrearMaterial(m));
            importador.SaveAndReimport();

            var faltan = AssetDatabase.LoadAllAssetsAtPath(rutaModelo).OfType<Material>()
                .Select(m => m.name).Where(n => Materiales.All(m => m.nombre != n)).ToArray();
            if (faltan.Length > 0)
                throw new Exception($"{nombre}.fbx trae materiales sin color definido: {string.Join(", ", faltan)}");
            return AssetDatabase.LoadAssetAtPath<GameObject>(rutaModelo);
        }

        // ---------- Ropa ----------

        /// <summary>
        /// Prenda que se dobla. Hay un FBX por personaje (RemeraBasicaMujer, RemeraBasicaHombre), con el
        /// esqueleto y las formas del cuerpo. Se guarda una copia de la malla llevada al cuerpo del avatar.
        /// La piel se sigue dibujando hasta margenPiel metros adentro de cada abertura; en un calzado
        /// ajustado alcanza con menos. Con null la pieza no tapa piel, como el pelo.
        /// </summary>
        static PiezaVestidor ArmarRopa(string nombre, string clave, Ranura ranura, Animator[] animadores,
            float? margenPiel = 0.035f) =>
            ArmarPieza(nombre, clave, ranura, p =>
            {
                p.ancla = Ancla.Tela;
                p.telas = animadores.Select(a =>
                {
                    var origen = Importar(nombre + a.name, true).GetComponentInChildren<SkinnedMeshRenderer>();
                    if (origen == null) throw new Exception($"{nombre}{a.name}.fbx no trae una malla con huesos.");
                    var piel = Piel(a, HuesoCabeza(a));
                    var malla = LlevarAlCuerpo(origen, piel, nombre + a.name);
                    return new TelaPersonaje
                    {
                        personaje = a.name,
                        malla = malla,
                        materiales = origen.sharedMaterials,
                        tapados = margenPiel.HasValue
                            ? VerticesTapados(piel.sharedMesh, malla, margenPiel.Value)
                            : Array.Empty<int>()
                    };
                }).ToArray();
            });

        /// <summary>
        /// Pasa la prenda al espacio, los huesos y la pose de reposo de la malla del cuerpo. Así no depende de
        /// con qué ejes o escala se exportó cada FBX.
        /// </summary>
        static Mesh LlevarAlCuerpo(SkinnedMeshRenderer origen, SkinnedMeshRenderer piel, string nombre)
        {
            Mesh tela = origen.sharedMesh, cuerpo = piel.sharedMesh;
            var indices = piel.bones.Select((b, i) => (b.name, i)).ToDictionary(x => x.name, x => x.i);
            int Hueso(int i) => indices.TryGetValue(origen.bones[i].name, out int j)
                ? j
                : throw new Exception($"{nombre}: el cuerpo no tiene el hueso {origen.bones[i].name}.");

            // Los huesos que mueven esta prenda, del que más pesa al que menos.
            var peso = new float[origen.bones.Length];
            foreach (var w in tela.boneWeights)
            {
                peso[w.boneIndex0] += w.weight0;
                peso[w.boneIndex1] += w.weight1;
                peso[w.boneIndex2] += w.weight2;
                peso[w.boneIndex3] += w.weight3;
            }
            var usados = Enumerable.Range(0, peso.Length).Where(i => peso[i] > 1f).OrderByDescending(i => peso[i]).ToArray();
            if (usados.Length == 0) throw new Exception($"{nombre} no está pesada a los huesos.");

            Matrix4x4 AlCuerpo(int i)
            {
                // Hay programas que exportan los huesos en escala 100 (centímetros).
                float escala = origen.bones[i].lossyScale.x / piel.bones[Hueso(i)].lossyScale.x;
                return cuerpo.bindposes[Hueso(i)].inverse * Matrix4x4.Scale(Vector3.one * escala) * tela.bindposes[i];
            }

            var pasar = AlCuerpo(usados[0]);
            // Si la prenda se hizo sobre otra pose de reposo, cada hueso daría un resultado distinto.
            foreach (int hueso in usados.Skip(1))
            {
                var otra = AlCuerpo(hueso);
                float error = tela.vertices.Max(v =>
                    piel.transform.TransformVector(otra.MultiplyPoint3x4(v) - pasar.MultiplyPoint3x4(v)).magnitude);
                if (error > 0.002f)
                    throw new Exception($"{nombre}: el reposo de {origen.bones[hueso].name} no coincide con el cuerpo ({error * 1000f:0.0} mm).");
            }

            var normales = pasar.inverse.transpose;
            Vector3[] Mover(Vector3[] v) => v.Select(x => pasar.MultiplyVector(x)).ToArray();
            BoneWeight Peso(BoneWeight w) => new BoneWeight
            {
                boneIndex0 = w.weight0 > 0f ? Hueso(w.boneIndex0) : 0, weight0 = w.weight0,
                boneIndex1 = w.weight1 > 0f ? Hueso(w.boneIndex1) : 0, weight1 = w.weight1,
                boneIndex2 = w.weight2 > 0f ? Hueso(w.boneIndex2) : 0, weight2 = w.weight2,
                boneIndex3 = w.weight3 > 0f ? Hueso(w.boneIndex3) : 0, weight3 = w.weight3
            };

            string ruta = $"{Generado}/{nombre}_malla.asset";
            var malla = AssetDatabase.LoadAssetAtPath<Mesh>(ruta);
            bool nueva = malla == null;
            if (nueva) malla = new Mesh();
            malla.Clear();
            malla.ClearBlendShapes();
            malla.name = nombre;
            malla.indexFormat = tela.indexFormat;
            malla.vertices = tela.vertices.Select(v => pasar.MultiplyPoint3x4(v)).ToArray();
            malla.normals = tela.normals.Select(n => normales.MultiplyVector(n).normalized).ToArray();
            malla.uv = tela.uv;
            malla.subMeshCount = tela.subMeshCount;
            for (int s = 0; s < tela.subMeshCount; s++) malla.SetTriangles(tela.GetTriangles(s), s);
            malla.boneWeights = tela.boneWeights.Select(Peso).ToArray();
            malla.bindposes = cuerpo.bindposes;

            Vector3[] dv = new Vector3[tela.vertexCount], dn = new Vector3[tela.vertexCount], dt = new Vector3[tela.vertexCount];
            foreach (var forma in new[] { CuerpoAvatar.FormaGordo, CuerpoAvatar.FormaDelgado, CuerpoAvatar.FormaMusculoso })
            {
                int i = CuerpoAvatar.IndiceForma(tela, forma);
                if (i < 0) throw new Exception($"{nombre} no trae la forma {forma}.");
                tela.GetBlendShapeFrameVertices(i, tela.GetBlendShapeFrameCount(i) - 1, dv, dn, dt);
                malla.AddBlendShapeFrame(forma, 100f, Mover(dv), Mover(dn), null);
            }
            int bajoGorro = CuerpoAvatar.IndiceForma(tela, VestidorAvatar.FormaBajoGorro);
            if (bajoGorro >= 0)
            {
                tela.GetBlendShapeFrameVertices(bajoGorro, tela.GetBlendShapeFrameCount(bajoGorro) - 1, dv, dn, dt);
                malla.AddBlendShapeFrame(VestidorAvatar.FormaBajoGorro, 100f, Mover(dv), Mover(dn), null);
            }
            malla.RecalculateTangents();
            malla.RecalculateBounds();
            if (nueva) AssetDatabase.CreateAsset(malla, ruta);
            else EditorUtility.SetDirty(malla);
            return malla;
        }

        /// <summary>
        /// Vértices del cuerpo que quedan debajo de la tela, lejos del cuello, las mangas y el ruedo:
        /// cerca de una abertura la piel se sigue viendo.
        /// </summary>
        static int[] VerticesTapados(Mesh cuerpo, Mesh tela, float margenPiel)
        {
            // Las dos mallas están en el mismo espacio; las distancias se miden contra el alto del cuerpo.
            float metro = Mathf.Max(cuerpo.bounds.size.x, cuerpo.bounds.size.y, cuerpo.bounds.size.z) / 1.75f;
            float alcance = 0.045f * metro, margen = margenPiel * metro;
            var v = tela.vertices;
            var t = tela.triangles;

            // Un borde de la abertura pertenece a un solo triángulo. Se compara por posición porque
            // Unity duplica vértices en las costuras.
            var unicos = new Dictionary<Vector3, int>();
            var id = v.Select(p =>
            {
                if (!unicos.TryGetValue(p, out int n)) unicos[p] = n = unicos.Count;
                return n;
            }).ToArray();
            var aristas = new Dictionary<(int, int), (int veces, Vector3 punto)>();
            for (int i = 0; i < t.Length; i++)
            {
                int a = t[i], b = t[i % 3 == 2 ? i - 2 : i + 1];
                var clave = (Mathf.Min(id[a], id[b]), Mathf.Max(id[a], id[b]));
                aristas.TryGetValue(clave, out var dato);
                aristas[clave] = (dato.veces + 1, v[a]);
            }
            var bordes = aristas.Values.Where(x => x.veces == 1).Select(x => x.punto).ToArray();
            if (bordes.Length == 0) throw new Exception($"{tela.name} no tiene aberturas.");

            var caja = tela.bounds;
            var vertices = cuerpo.vertices;
            var normales = cuerpo.normals;
            var tapados = new List<int>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = vertices[i];
                if (!caja.Contains(p) || bordes.Any(b => (b - p).sqrMagnitude < margen * margen)) continue;
                for (int k = 0; k < t.Length; k += 3)
                {
                    if ((v[t[k]] - p).sqrMagnitude > 4f * alcance * alcance) continue;
                    if (!Cruza(p, normales[i], alcance, v[t[k]], v[t[k + 1]], v[t[k + 2]])) continue;
                    tapados.Add(i);
                    break;
                }
            }
            Debug.Log($"[RoyalGames] {tela.name}: {tela.vertexCount} vértices, tapa {tapados.Count} de {vertices.Length} del cuerpo");
            if (tapados.Count < vertices.Length / 100) throw new Exception($"{tela.name} no está sobre el cuerpo.");
            return tapados.ToArray();
        }

        static bool Cruza(Vector3 desde, Vector3 hacia, float largo, Vector3 a, Vector3 b, Vector3 c)
        {
            Vector3 ab = b - a, ac = c - a, p = Vector3.Cross(hacia, ac);
            float det = Vector3.Dot(ab, p);
            if (det == 0f) return false;
            var s = desde - a;
            float u = Vector3.Dot(s, p) / det;
            if (u < 0f || u > 1f) return false;
            var q = Vector3.Cross(s, ab);
            float w = Vector3.Dot(hacia, q) / det;
            if (w < 0f || u + w > 1f) return false;
            float d = Vector3.Dot(ac, q) / det;
            return d >= 0f && d <= largo;
        }

        static Material CrearMaterial((string nombre, Color color, float brillo, float metal) m)
        {
            string ruta = $"{Generado}/{m.nombre}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (material == null)
            {
                var shader = Shader.Find("Universal Render Pipeline/Lit");
                if (shader == null) throw new Exception("No se encontró el shader URP Lit.");
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, ruta);
            }
            material.SetColor("_BaseColor", m.color);
            material.SetFloat("_Smoothness", m.brillo);
            material.SetFloat("_Metallic", m.metal);
            material.SetTexture("_BaseMap", Estampado(m.nombre));
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Estampado(string material)
        {
            string ruta = $"{Texturas}/{material}.png";
            var importador = AssetImporter.GetAtPath(ruta) as TextureImporter;
            if (importador == null) return null;
            importador.maxTextureSize = 4096;
            importador.wrapMode = TextureWrapMode.Clamp;
            importador.anisoLevel = 8;
            importador.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        // ---------- Medidas ----------

        /// <summary>Se busca por el Avatar: con el personaje oculto, GetBoneTransform no responde.</summary>
        static Transform HuesoCabeza(Animator animador)
        {
            var nombre = animador.avatar.humanDescription.human
                .FirstOrDefault(h => h.humanName == HumanBodyBones.Head.ToString()).boneName;
            var hueso = animador.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nombre);
            if (hueso == null) throw new Exception($"No se encontró la cabeza de {animador.name}.");
            return hueso;
        }

        static SkinnedMeshRenderer Piel(Animator animador, Transform hueso)
        {
            var piel = animador.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.bones.Contains(hueso));
            if (piel == null) throw new Exception($"{animador.name} no tiene una malla movida por la cabeza.");
            return piel;
        }

        /// <summary>
        /// Mide la cabeza sobre la malla original: los vértices que mueve sobre todo el hueso de la cabeza,
        /// en cortes horizontales desde la coronilla. Así cada pieza calza en cualquier cabeza.
        /// </summary>
        static MedidaCabeza MedirCabeza(Animator animador, Transform hueso)
        {
            var piel = Piel(animador, hueso);
            var malla = piel.sharedMesh;
            int indice = Array.IndexOf(piel.bones, hueso);
            var avatarDesdeMalla = animador.transform.worldToLocalMatrix * piel.transform.localToWorldMatrix;

            var vertices = malla.vertices;
            var pesos = malla.boneWeights;
            if (vertices.Length == 0 || pesos.Length != vertices.Length)
                throw new Exception($"No se pudo leer la malla de {animador.name}.");

            var puntos = new List<Vector3>();
            for (int i = 0; i < vertices.Length; i++)
            {
                var p = pesos[i];
                float peso = (p.boneIndex0 == indice ? p.weight0 : 0f) + (p.boneIndex1 == indice ? p.weight1 : 0f) +
                             (p.boneIndex2 == indice ? p.weight2 : 0f) + (p.boneIndex3 == indice ? p.weight3 : 0f);
                if (peso > 0.5f) puntos.Add(avatarDesdeMalla.MultiplyPoint3x4(vertices[i]));
            }
            if (puntos.Count < 100) throw new Exception($"La cabeza de {animador.name} tiene muy pocos vértices.");

            var medida = new MedidaCabeza
            {
                cabezaDesdeAvatar = malla.bindposes[indice] * avatarDesdeMalla.inverse,
                coronilla = puntos.Max(p => p.y),
                paso = Paso,
                cortes = new Vector4[Cortes]
            };
            for (int c = 0; c < Cortes; c++)
            {
                float altura = medida.coronilla - c * Paso;
                var corte = puntos.Where(p => Mathf.Abs(p.y - altura) < GrosorCorte).ToList();
                if (corte.Count < 3)
                {
                    medida.cortes[c] = c > 0 ? medida.cortes[c - 1] : Vector4.zero;
                    continue;
                }
                float x0 = corte.Min(p => p.x), x1 = corte.Max(p => p.x);
                float z0 = corte.Min(p => p.z), z1 = corte.Max(p => p.z);
                medida.cortes[c] = new Vector4((x0 + x1) / 2f, (z0 + z1) / 2f, (x1 - x0) / 2f, (z1 - z0) / 2f);
            }

            var aSeis = medida.Corte(0.06f);
            Debug.Log($"[RoyalGames] Cabeza de {animador.name}: coronilla a {medida.coronilla:0.000} m, " +
                      $"a 6 cm mide {aSeis.z * 200f:0.0} x {aSeis.w * 200f:0.0} cm");
            if (aSeis.z < 0.06f || aSeis.z > 0.14f || aSeis.w < 0.06f || aSeis.w > 0.16f)
                throw new Exception($"La medida de la cabeza de {animador.name} no tiene sentido.");
            return medida;
        }

        static void CrearCarpeta(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            int barra = ruta.LastIndexOf('/');
            CrearCarpeta(ruta.Substring(0, barra));
            AssetDatabase.CreateFolder(ruta.Substring(0, barra), ruta.Substring(barra + 1));
        }
    }
}
