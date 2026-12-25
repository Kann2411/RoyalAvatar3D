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
            ("Onix", new Color(0.04f, 0.04f, 0.05f), 0.88f, 0.2f)
        };

        /// <summary>La pieza que prueba la tecla V.</summary>
        static PiezaVestidor ArmarCorona() => ArmarPieza("Corona", "3D:Cabeza:Corona", Ranura.Cabeza, p =>
        {
            p.ancla = Ancla.Coronilla;
            p.radioInterior = 0.1f;
            p.hundimiento = 0.06f;
            p.holgura = 0.004f;
            p.inclinacion = 5f;
        });

        public static void Agregar(GameObject jugador)
        {
            var corona = ArmarCorona();

            foreach (var animador in jugador.GetComponentsInChildren<Animator>(true))
            {
                var hueso = HuesoCabeza(animador);
                var vestidor = animador.gameObject.AddComponent<VestidorAvatar>();
                vestidor.Medir(hueso, MedirCabeza(animador, hueso));
            }

            var prueba = new SerializedObject(jugador.AddComponent<PruebaVestidor>());
            prueba.FindProperty("pieza").objectReferenceValue = corona;
            prueba.ApplyModifiedPropertiesWithoutUndo();
        }

        // ---------- Piezas ----------

        static PiezaVestidor ArmarPieza(string nombre, string clave, Ranura ranura, Action<PiezaVestidor> ajustar)
        {
            CrearCarpeta(Generado);
            string rutaModelo = $"{Modelos}/{nombre}.fbx";
            var importador = (ModelImporter)AssetImporter.GetAtPath(rutaModelo);
            if (importador == null) throw new Exception("No se encontró " + rutaModelo);

            importador.animationType = ModelImporterAnimationType.None;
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

            string ruta = $"{Generado}/{nombre}.asset";
            var pieza = AssetDatabase.LoadAssetAtPath<PiezaVestidor>(ruta);
            if (pieza == null)
            {
                pieza = ScriptableObject.CreateInstance<PiezaVestidor>();
                AssetDatabase.CreateAsset(pieza, ruta);
            }
            pieza.clave = clave;
            pieza.ranura = ranura;
            pieza.modelo = AssetDatabase.LoadAssetAtPath<GameObject>(rutaModelo);
            ajustar(pieza);
            EditorUtility.SetDirty(pieza);
            return pieza;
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
            EditorUtility.SetDirty(material);
            return material;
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

        /// <summary>
        /// Mide la cabeza sobre la malla original: los vértices que mueve sobre todo el hueso de la cabeza,
        /// en cortes horizontales desde la coronilla. Así cada pieza calza en cualquier cabeza.
        /// </summary>
        static MedidaCabeza MedirCabeza(Animator animador, Transform hueso)
        {
            var piel = animador.GetComponentsInChildren<SkinnedMeshRenderer>(true)
                .FirstOrDefault(r => r.bones.Contains(hueso));
            if (piel == null) throw new Exception($"{animador.name} no tiene una malla movida por la cabeza.");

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
