using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace RoyalGames.Mundo.EditorTools
{
    /// <summary>
    /// Arma la escena de la sala del vestidor (SalaVestidor.unity): la sala con sus muebles, las luces,
    /// los reflejos, la cámara del vestidor y el jugador sobre la tarima. Usa el prefab Jugador que
    /// arma ArmarProyecto, sin modificarlo. Se puede volver a correr cuando cambie algo.
    /// </summary>
    public static class ArmarSala
    {
        const string Carpeta = "Assets/RoyalAvatar/Sala";
        const string Modelos = Carpeta + "/Modelos";
        const string Texturas = Carpeta + "/Texturas";
        const string Generado = Carpeta + "/Generado";
        public const string Escena = Carpeta + "/SalaVestidor.unity";
        const string Jugador = "Assets/RoyalAvatar/Generado/Jugador.prefab";
        // Alto de la tarima: el avatar se para arriba.
        public const float AltoTarima = 0.25f;

        [Serializable] class Pieza { public string modelo; public float[] posicion; public float giro; }
        [Serializable] class Luz { public string nombre; public float[] posicion; public float[] color; public float intensidad; public float alcance; }
        [Serializable] class Distribucion { public Pieza[] piezas; public Luz[] luces; }

        /// <summary>Los materiales que traen los FBX de la sala, por nombre.</summary>
        class Ficha
        {
            public string Nombre;
            public Color Color = Color.white;
            public float Brillo = 0.5f;
            public float Metal;
            public string Textura;
            public string MapaMetal;
            public Color Emision = Color.black;
            public string Sombreador = "Universal Render Pipeline/Lit";
        }

        static readonly Ficha[] Materiales =
        {
            new Ficha { Nombre = "Oro", Color = new Color(0.96f, 0.76f, 0.38f), Brillo = 0.78f, Metal = 0.85f },
            new Ficha { Nombre = "Onix", Color = new Color(0.03f, 0.03f, 0.035f), Brillo = 0.9f },
            new Ficha { Nombre = "Marmol", Textura = "marmol_blanco.png", Brillo = 0.85f },
            new Ficha { Nombre = "MarmolNegro", Textura = "piso_marmol.png", MapaMetal = "piso_metal.png", Brillo = 1f },
            new Ficha { Nombre = "Pared", Color = new Color(0.62f, 0.62f, 0.68f), Textura = "pared.png", Brillo = 0.3f },
            new Ficha { Nombre = "Terciopelo", Color = new Color(0.27f, 0.035f, 0.065f), Brillo = 0.22f },
            // El vidrio de los espejos muestra el reflejo real que dibuja EspejoPlano.
            new Ficha { Nombre = "Espejo", Color = new Color(0.86f, 0.88f, 0.92f), Sombreador = "RoyalGames/Espejo" },
            new Ficha { Nombre = "Vidrio", Color = new Color(0.8f, 0.85f, 0.9f), Brillo = 0.95f, Metal = 1f },
            new Ficha { Nombre = "LuzCalida", Color = new Color(1f, 0.85f, 0.6f), Emision = new Color(1f, 0.72f, 0.4f) * 2.5f },
            new Ficha { Nombre = "Pantalla", Color = new Color(1f, 0.95f, 0.86f), Emision = new Color(1f, 0.86f, 0.62f) * 1.4f },
            new Ficha { Nombre = "Techo", Color = new Color(0.05f, 0.05f, 0.055f), Brillo = 0.2f },
            new Ficha { Nombre = "TelaNegra", Color = new Color(0.06f, 0.06f, 0.07f), Brillo = 0.25f },
            new Ficha { Nombre = "TelaBlanca", Color = new Color(0.92f, 0.92f, 0.9f), Brillo = 0.25f },
            new Ficha { Nombre = "TelaDorada", Color = new Color(0.85f, 0.66f, 0.3f), Brillo = 0.35f },
            new Ficha { Nombre = "TelaBordo", Color = new Color(0.45f, 0.06f, 0.1f), Brillo = 0.25f },
            new Ficha { Nombre = "TelaCrema", Color = new Color(0.86f, 0.78f, 0.64f), Brillo = 0.25f },
            new Ficha { Nombre = "TelaAzul", Color = new Color(0.1f, 0.14f, 0.32f), Brillo = 0.25f }
        };

        static readonly string[] SinSombra = { "Estructura", "Espejo", "Lampara", "Mesita" };

        [MenuItem("RoyalGames/Armar sala del vestidor")]
        public static void Todo()
        {
            if (GraphicsSettings.defaultRenderPipeline == null)
                throw new Exception("Falta asignar el Render Pipeline (URP) en Graphics.");
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(Jugador);
            if (prefab == null)
                throw new Exception("Falta el jugador: primero correr RoyalGames > Rearmar escena de prueba.");

            CrearCarpeta(Generado);
            AssetDatabase.Refresh();
            var distribucion = JsonUtility.FromJson<Distribucion>(File.ReadAllText(Carpeta + "/distribucion.json"));
            foreach (var modelo in distribucion.piezas.Select(p => p.modelo).Distinct()) ConfigurarModelo(modelo);

            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var sala = new GameObject("Sala").transform;
            foreach (var p in distribucion.piezas) Colocar(p, sala);

            CrearLuces(distribucion.luces);
            var jugador = CrearJugador(prefab);
            var camara = CrearCamara(jugador.transform);
            var vestidor = jugador.AddComponent<SalaVestidor>();
            var datos = new SerializedObject(vestidor);
            datos.FindProperty("camara").objectReferenceValue = camara;
            var piezas = AssetDatabase.FindAssets("t:PiezaVestidor")
                .Select(g => AssetDatabase.LoadAssetAtPath<PiezaVestidor>(AssetDatabase.GUIDToAssetPath(g)))
                .Where(p => p != null && (p.ancla == Ancla.Tela ? p.telas != null && p.telas.Length > 0 : p.modelo != null)).OrderBy(p => p.ranura).ThenBy(p => p.name).ToArray();
            var lista = datos.FindProperty("piezas");
            lista.arraySize = piezas.Length;
            for (int i = 0; i < piezas.Length; i++) lista.GetArrayElementAtIndex(i).objectReferenceValue = piezas[i];
            datos.ApplyModifiedPropertiesWithoutUndo();

            CrearEfectos();
            CrearReflejos(jugador);

            EditorSceneManager.SaveScene(escena, Escena);
            var escenas = EditorBuildSettings.scenes.ToList();
            if (escenas.All(e => e.path != Escena)) escenas.Add(new EditorBuildSettingsScene(Escena, true));
            EditorBuildSettings.scenes = escenas.ToArray();
            AssetDatabase.SaveAssets();
            Debug.Log($"[RoyalGames] Sala del vestidor lista: {Escena} ({piezas.Length} prendas en el menú, " +
                      $"{Triangulos(sala.gameObject)} triángulos de sala)");
        }

        // ---------- Modelos y materiales ----------

        static void ConfigurarModelo(string nombre)
        {
            string ruta = $"{Modelos}/{nombre}.fbx";
            var importador = (ModelImporter)AssetImporter.GetAtPath(ruta);
            if (importador == null) throw new Exception("No se encontró " + ruta);
            importador.animationType = ModelImporterAnimationType.None;
            importador.importAnimation = false;
            importador.importCameras = false;
            importador.importLights = false;
            importador.addCollider = false;
            importador.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            foreach (var ficha in Materiales)
                importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), ficha.Nombre), CrearMaterial(ficha));
            importador.SaveAndReimport();

            var faltan = AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<Material>()
                .Select(m => m.name).Where(n => Materiales.All(f => f.Nombre != n)).ToArray();
            if (faltan.Length > 0)
                throw new Exception($"{nombre}.fbx trae materiales sin definir en ArmarSala: {string.Join(", ", faltan)}");
        }

        static Material CrearMaterial(Ficha ficha)
        {
            string ruta = $"{Generado}/Sala{ficha.Nombre}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            var sombreador = Shader.Find(ficha.Sombreador);
            if (sombreador == null) throw new Exception("No se encontró el shader " + ficha.Sombreador);
            if (material == null)
            {
                material = new Material(sombreador);
                AssetDatabase.CreateAsset(material, ruta);
            }
            material.shader = sombreador;
            if (material.HasProperty("_Color")) material.SetColor("_Color", ficha.Color);
            if (material.HasProperty("_BaseColor")) material.SetColor("_BaseColor", ficha.Color);
            if (material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", ficha.Brillo);
            if (material.HasProperty("_Metallic")) material.SetFloat("_Metallic", ficha.Metal);
            if (ficha.Textura != null)
                material.SetTexture("_BaseMap", Textura(ficha.Textura, true, ficha.Nombre != "MarmolNegro"));
            if (ficha.MapaMetal != null)
            {
                // Rojo = metal (las incrustaciones de oro), alfa = brillo.
                material.SetTexture("_MetallicGlossMap", Textura(ficha.MapaMetal, false, false));
                material.SetFloat("_SmoothnessTextureChannel", 0f);
                material.EnableKeyword("_METALLICSPECGLOSSMAP");
            }
            if (ficha.Emision.maxColorComponent > 0f)
            {
                material.EnableKeyword("_EMISSION");
                material.SetColor("_EmissionColor", ficha.Emision);
                material.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
            }
            EditorUtility.SetDirty(material);
            return material;
        }

        static Texture2D Textura(string archivo, bool color, bool repetir)
        {
            string ruta = $"{Texturas}/{archivo}";
            var importador = (TextureImporter)AssetImporter.GetAtPath(ruta);
            if (importador == null) throw new Exception("No se encontró " + ruta);
            importador.sRGBTexture = color;
            importador.wrapMode = repetir ? TextureWrapMode.Repeat : TextureWrapMode.Clamp;
            importador.anisoLevel = 8;
            importador.maxTextureSize = 2048;
            importador.SaveAndReimport();
            return AssetDatabase.LoadAssetAtPath<Texture2D>(ruta);
        }

        static void Colocar(Pieza pieza, Transform sala)
        {
            var modelo = AssetDatabase.LoadAssetAtPath<GameObject>($"{Modelos}/{pieza.modelo}.fbx");
            var objeto = (GameObject)PrefabUtility.InstantiatePrefab(modelo, sala);
            objeto.transform.localPosition = new Vector3(pieza.posicion[0], pieza.posicion[1], pieza.posicion[2]);
            objeto.transform.localRotation = Quaternion.Euler(0f, pieza.giro, 0f);
            foreach (var t in objeto.GetComponentsInChildren<Transform>(true))
                GameObjectUtility.SetStaticEditorFlags(t.gameObject,
                    StaticEditorFlags.BatchingStatic | StaticEditorFlags.ReflectionProbeStatic | StaticEditorFlags.OccluderStatic |
                    StaticEditorFlags.OccludeeStatic);
            if (pieza.modelo == "Espejo")
                foreach (var r in objeto.GetComponentsInChildren<MeshRenderer>(true))
                    if (r.GetComponent<EspejoPlano>() == null) r.gameObject.AddComponent<EspejoPlano>();
            foreach (var r in objeto.GetComponentsInChildren<MeshRenderer>(true))
                // Solo dan sombra los muebles del piso; las de lámparas y espejos manchaban la pared.
                r.shadowCastingMode = SinSombra.Contains(pieza.modelo) ? ShadowCastingMode.Off : ShadowCastingMode.On;
        }

        // ---------- Jugador y cámara ----------

        static GameObject CrearJugador(GameObject prefab)
        {
            var jugador = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
            jugador.name = "Jugador";
            jugador.transform.SetPositionAndRotation(new Vector3(0f, AltoTarima, 0f), Quaternion.identity);
            // En la sala no se camina: ControlAvatar queda apagado y solo elige el personaje.
            jugador.GetComponent<ControlAvatar>().enabled = false;
            var panel = jugador.GetComponent<PanelCuerpo>();
            if (panel != null)
            {
                var datos = new SerializedObject(panel);
                datos.FindProperty("visible").boolValue = false;
                datos.ApplyModifiedPropertiesWithoutUndo();
            }
            return jugador;
        }

        static CamaraVestidor CrearCamara(Transform jugador)
        {
            var objeto = new GameObject("Camara") { tag = "MainCamera" };
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 32f;
            camara.nearClipPlane = 0.05f;
            camara.farClipPlane = 40f;
            camara.clearFlags = CameraClearFlags.SolidColor;
            camara.backgroundColor = Color.black;
            objeto.AddComponent<AudioListener>();
            var datos = camara.GetUniversalAdditionalCameraData();
            datos.renderPostProcessing = true;
            datos.antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
            objeto.transform.position = jugador.position + new Vector3(0f, 1.2f, 4.3f);
            objeto.transform.LookAt(jugador.position + Vector3.up);
            var vestidor = objeto.AddComponent<CamaraVestidor>();
            vestidor.Objetivo = jugador;
            return vestidor;
        }

        // ---------- Luces, reflejos y efectos ----------

        static void CrearLuces(Luz[] luces)
        {
            var padre = new GameObject("Luces").transform;

            // Luz principal desde adelante y un poco a la derecha: hace la sombra del avatar sobre la tarima.
            var principal = NuevaLuz(padre, "Principal", LightType.Directional, new Color(1f, 0.95f, 0.88f), 1.15f);
            principal.transform.rotation = Quaternion.Euler(42f, 200f, 0f);
            principal.shadows = LightShadows.Soft;
            principal.shadowStrength = 0.75f;
            RenderSettings.sun = principal;

            // Foco cenital sobre la tarima.
            var foco = NuevaLuz(padre, "Foco", LightType.Spot, new Color(1f, 0.93f, 0.82f), 5f);
            foco.transform.position = new Vector3(0f, 4.0f, 1.4f);
            foco.transform.LookAt(new Vector3(0f, 1.1f, 0f));
            foco.range = 7f;
            foco.spotAngle = 48f;
            foco.innerSpotAngle = 25f;

            foreach (var l in luces)
            {
                var luz = NuevaLuz(padre, l.nombre, LightType.Point, new Color(l.color[0], l.color[1], l.color[2]), l.intensidad);
                luz.transform.position = new Vector3(l.posicion[0], l.posicion[1], l.posicion[2]);
                luz.range = l.alcance;
            }

            RenderSettings.skybox = null;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.30f, 0.28f, 0.30f);
            RenderSettings.ambientEquatorColor = new Color(0.22f, 0.19f, 0.18f);
            RenderSettings.ambientGroundColor = new Color(0.10f, 0.08f, 0.07f);
            RenderSettings.fog = false;
        }

        static Light NuevaLuz(Transform padre, string nombre, LightType tipo, Color color, float intensidad)
        {
            var luz = new GameObject(nombre).AddComponent<Light>();
            luz.transform.SetParent(padre, false);
            luz.type = tipo;
            luz.color = color;
            luz.intensity = intensidad;
            luz.shadows = LightShadows.None;
            luz.lightmapBakeType = LightmapBakeType.Realtime;
            return luz;
        }

        /// <summary>
        /// Los metales y el piso necesitan algo que reflejar: sin esto el oro se ve negro.
        /// Se hornea una sola vez una sonda con la sala vacía (sin el avatar).
        /// </summary>
        static void CrearReflejos(GameObject jugador)
        {
            var sonda = new GameObject("Reflejos").AddComponent<ReflectionProbe>();
            sonda.transform.position = new Vector3(0f, 1.6f, 0f);
            sonda.size = new Vector3(10.6f, 4.4f, 10.6f);
            sonda.center = new Vector3(0f, 0.5f, 0f);
            sonda.boxProjection = true;
            sonda.resolution = 256;
            sonda.hdr = true;
            sonda.mode = ReflectionProbeMode.Custom;
            sonda.importance = 1;
            sonda.clearFlags = ReflectionProbeClearFlags.SolidColor;
            sonda.backgroundColor = Color.black;

            string ruta = Generado + "/Reflejos.exr";
            jugador.SetActive(false);
            try
            {
                if (!Lightmapping.BakeReflectionProbe(sonda, ruta))
                    throw new Exception("No se pudo hornear la sonda de reflejos.");
            }
            finally { jugador.SetActive(true); }
            AssetDatabase.ImportAsset(ruta);
            sonda.customBakedTexture = AssetDatabase.LoadAssetAtPath<Texture>(ruta);
            if (sonda.customBakedTexture == null) throw new Exception("No se cargó " + ruta);
            RenderSettings.defaultReflectionMode = DefaultReflectionMode.Custom;
            #if UNITY_2022_1_OR_NEWER
            RenderSettings.customReflectionTexture = sonda.customBakedTexture;
#else
            RenderSettings.customReflection = (Cubemap)sonda.customBakedTexture;
#endif
        }

        static void CrearEfectos()
        {
            string ruta = Generado + "/Efectos.asset";
            AssetDatabase.DeleteAsset(ruta);
            var perfil = ScriptableObject.CreateInstance<VolumeProfile>();
            AssetDatabase.CreateAsset(perfil, ruta);

            var brillo = perfil.Add<Bloom>(true);
            brillo.threshold.Override(1.0f);
            brillo.intensity.Override(0.7f);
            brillo.scatter.Override(0.65f);
            var tono = perfil.Add<Tonemapping>(true);
            tono.mode.Override(TonemappingMode.Neutral);
            var color = perfil.Add<ColorAdjustments>(true);
            color.postExposure.Override(0.2f);
            color.contrast.Override(8f);
            color.saturation.Override(4f);
            var vineta = perfil.Add<Vignette>(true);
            vineta.intensity.Override(0.24f);
            vineta.smoothness.Override(0.5f);
            foreach (var componente in perfil.components) AssetDatabase.AddObjectToAsset(componente, perfil);
            EditorUtility.SetDirty(perfil);

            var volumen = new GameObject("Efectos").AddComponent<Volume>();
            volumen.isGlobal = true;
            volumen.sharedProfile = perfil;
        }

        // ---------- Utilidades ----------

        static int Triangulos(GameObject raiz) =>
            raiz.GetComponentsInChildren<MeshFilter>(true).Where(f => f.sharedMesh != null)
                .Sum(f => (int)Enumerable.Range(0, f.sharedMesh.subMeshCount).Sum(i => (long)f.sharedMesh.GetIndexCount(i)) / 3);

        static void CrearCarpeta(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
            CrearCarpeta(padre);
            AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
        }
    }
}
