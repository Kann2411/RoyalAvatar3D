using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

namespace RoyalGames.Mundo.EditorTools
{
    /// <summary>
    /// Configura los FBX de Mixamo y arma el material, el Animator, el prefab y la escena de prueba.
    /// Se puede volver a correr desde el menú RoyalGames cuando cambie el modelo.
    /// </summary>
    public static class ArmarProyecto
    {
        const string Raiz = "Assets/RoyalAvatar";
        const string Generado = Raiz + "/Generado";
        const string Modelo = Raiz + "/Modelo/RoyalAvatar.fbx";
        const string Animaciones = Raiz + "/Animaciones/RoyalAvatar@";
        public const string Escena = Raiz + "/PruebaAvatar.unity";

        static readonly Color Dorado = new Color(0.86f, 0.66f, 0.27f);
        static readonly Color Oscuro = new Color(0.13f, 0.13f, 0.17f);

        [MenuItem("RoyalGames/Rearmar escena de prueba")]
        public static void Todo()
        {
            if (GraphicsSettings.defaultRenderPipeline == null)
                throw new Exception("Falta asignar el Render Pipeline (URP) en Graphics.");

            CrearCarpeta(Generado);
            AssetDatabase.Refresh();

            ConfigurarModelos();
            var piel = CrearPiel();
            UsarPiel(piel);
            var controlador = CrearAnimador();
            CrearEscena(controlador);

            PlayerSettings.companyName = "RoyalGames";
            PlayerSettings.productName = "RoyalMundo3D";
            AssetDatabase.SaveAssets();
            Debug.Log("[RoyalGames] Escena de prueba lista: " + Escena);
        }

        // ---------- Modelos ----------

        static void ConfigurarModelos()
        {
            // Los FBX sin malla vienen en pose T exacta y el del avatar en pose A.
            // El Avatar humanoide se define con la pose T y lo comparten todos: si se
            // creara desde la pose A, los brazos quedarían corridos.
            string referencia = Animaciones + "Walking.fbx";
            Configurar(referencia, "Caminar", null);
            var avatar = AssetDatabase.LoadAllAssetsAtPath(referencia).OfType<Avatar>().FirstOrDefault();
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new Exception("Unity no pudo crear el Avatar humanoide desde " + referencia);

            Configurar(Animaciones + "Running.fbx", "Correr", avatar);
            Configurar(Animaciones + "Waving.fbx", "Saludar", avatar);
            Configurar(Animaciones + "HipHopDancing.fbx", "Bailar", avatar);
            Configurar(Modelo, "Quieto", avatar);
        }

        static void Configurar(string ruta, string nombreClip, Avatar avatar)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ruta);
            if (importador == null) throw new Exception("No se encontró " + ruta);

            bool conMalla = ruta == Modelo;
            importador.animationType = ModelImporterAnimationType.Human;
            importador.avatarSetup = avatar == null
                ? ModelImporterAvatarSetup.CreateFromThisModel
                : ModelImporterAvatarSetup.CopyFromOther;
            if (avatar != null) importador.sourceAvatar = avatar;
            importador.importCameras = false;
            importador.importLights = false;
            // Los huesos quedan expuestos para poder colgarles prendas y accesorios.
            importador.optimizeGameObjects = false;
            importador.materialImportMode = conMalla
                ? ModelImporterMaterialImportMode.ImportViaMaterialDescription
                : ModelImporterMaterialImportMode.None;
            importador.SaveAndReimport();

            var clip = importador.defaultClipAnimations
                .OrderByDescending(c => c.lastFrame - c.firstFrame).FirstOrDefault();
            if (clip == null) throw new Exception("El archivo no trae animación: " + ruta);

            clip.name = nombreClip;
            clip.loopTime = true;
            clip.loopPose = true;
            // El desplazamiento lo maneja ControlAvatar, así que el movimiento de la
            // cadera queda dentro de la pose en lugar de mover el objeto.
            clip.lockRootRotation = true;
            clip.lockRootHeightY = true;
            clip.lockRootPositionXZ = true;
            clip.keepOriginalOrientation = true;
            clip.keepOriginalPositionY = true;
            clip.keepOriginalPositionXZ = true;
            importador.clipAnimations = new[] { clip };
            importador.SaveAndReimport();
        }

        static AnimationClip Clip(string ruta)
        {
            var clip = AssetDatabase.LoadAllAssetsAtPath(ruta).OfType<AnimationClip>()
                .FirstOrDefault(c => !c.name.StartsWith("__preview__"));
            if (clip == null) throw new Exception("No se importó la animación de " + ruta);
            if (!clip.isHumanMotion) throw new Exception("La animación no es humanoide: " + ruta);
            return clip;
        }

        // ---------- Materiales ----------

        static Material CrearPiel()
        {
            string rutaNormal = Raiz + "/Texturas/avatar_normal.png";
            var normal = (TextureImporter)AssetImporter.GetAtPath(rutaNormal);
            if (normal.textureType != TextureImporterType.NormalMap)
            {
                normal.textureType = TextureImporterType.NormalMap;
                normal.SaveAndReimport();
            }

            var piel = CrearMaterial("Piel", Color.white, 0.32f, 0f);
            piel.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(Raiz + "/Texturas/avatar_color.jpg"));
            piel.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rutaNormal));
            piel.SetFloat("_BumpScale", 0.8f);
            piel.EnableKeyword("_NORMALMAP");
            return piel;
        }

        static void UsarPiel(Material piel)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(Modelo);
            var nombres = AssetDatabase.LoadAllAssetsAtPath(Modelo).OfType<Material>().Select(m => m.name).ToArray();
            foreach (var nombre in nombres)
                importador.AddRemap(new AssetImporter.SourceAssetIdentifier(typeof(Material), nombre), piel);
            if (nombres.Length > 0) importador.SaveAndReimport();
        }

        static Material CrearMaterial(string nombre, Color color, float brillo, float metal)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) throw new Exception("No se encontró el shader URP Lit.");

            string ruta = $"{Generado}/{nombre}.mat";
            var material = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (material == null)
            {
                material = new Material(shader);
                AssetDatabase.CreateAsset(material, ruta);
            }
            material.SetColor("_BaseColor", color);
            material.SetFloat("_Smoothness", brillo);
            material.SetFloat("_Metallic", metal);
            EditorUtility.SetDirty(material);
            return material;
        }

        static Material CrearPiso()
        {
            const int lado = 512;
            const int linea = 5;
            var textura = new Texture2D(lado, lado, TextureFormat.RGB24, false);
            var pixeles = new Color[lado * lado];
            for (int y = 0; y < lado; y++)
            for (int x = 0; x < lado; x++)
            {
                bool borde = x % 256 < linea || y % 256 < linea;
                bool claro = (x / 256 + y / 256) % 2 == 0;
                pixeles[y * lado + x] = borde ? Dorado * 0.8f : claro ? new Color(0.24f, 0.24f, 0.29f) : new Color(0.18f, 0.18f, 0.22f);
            }
            textura.SetPixels(pixeles);
            string ruta = Generado + "/piso.png";
            File.WriteAllBytes(ruta, textura.EncodeToPNG());
            UnityEngine.Object.DestroyImmediate(textura);
            AssetDatabase.ImportAsset(ruta);
            var importador = (TextureImporter)AssetImporter.GetAtPath(ruta);
            importador.wrapMode = TextureWrapMode.Repeat;
            importador.anisoLevel = 8;
            importador.SaveAndReimport();

            var piso = CrearMaterial("Piso", Color.white, 0.45f, 0f);
            piso.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(ruta));
            piso.SetTextureScale("_BaseMap", new Vector2(10f, 10f));
            return piso;
        }

        // ---------- Animator ----------

        static AnimatorController CrearAnimador()
        {
            string ruta = Generado + "/RoyalAvatar.controller";
            AssetDatabase.DeleteAsset(ruta);
            var controlador = AnimatorController.CreateAnimatorControllerAtPath(ruta);
            controlador.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
            controlador.AddParameter("Saludando", AnimatorControllerParameterType.Bool);
            controlador.AddParameter("Bailando", AnimatorControllerParameterType.Bool);

            var moverse = controlador.CreateBlendTreeInController("Moverse", out var mezcla, 0);
            mezcla.blendType = BlendTreeType.Simple1D;
            mezcla.blendParameter = "Velocidad";
            mezcla.useAutomaticThresholds = false;
            mezcla.AddChild(Clip(Modelo), 0f);
            mezcla.AddChild(Clip(Animaciones + "Walking.fbx"), ControlAvatar.VelocidadCaminar);
            mezcla.AddChild(Clip(Animaciones + "Running.fbx"), ControlAvatar.VelocidadCorrer);
            moverse.iKOnFeet = true;

            var cuerpo = controlador.layers[0].stateMachine;
            cuerpo.defaultState = moverse;
            var bailar = cuerpo.AddState("Bailar");
            bailar.motion = Clip(Animaciones + "HipHopDancing.fbx");
            bailar.iKOnFeet = true;
            Conectar(moverse, bailar, "Bailando", 0.25f);

            // El saludo mueve solo el brazo derecho: se puede saludar caminando.
            string rutaMascara = Generado + "/BrazoDerecho.mask";
            AssetDatabase.DeleteAsset(rutaMascara);
            var mascara = new AvatarMask();
            for (var parte = AvatarMaskBodyPart.Root; parte < AvatarMaskBodyPart.LastBodyPart; parte++)
                mascara.SetHumanoidBodyPartActive(parte,
                    parte == AvatarMaskBodyPart.RightArm || parte == AvatarMaskBodyPart.RightFingers);
            AssetDatabase.CreateAsset(mascara, rutaMascara);

            var gestos = new AnimatorStateMachine { name = "Gestos", hideFlags = HideFlags.HideInHierarchy };
            AssetDatabase.AddObjectToAsset(gestos, controlador);
            controlador.AddLayer(new AnimatorControllerLayer
            {
                name = "Gestos",
                defaultWeight = 1f,
                avatarMask = mascara,
                blendingMode = AnimatorLayerBlendingMode.Override,
                stateMachine = gestos
            });
            var nada = gestos.AddState("Nada");
            gestos.defaultState = nada;
            var saludar = gestos.AddState("Saludar");
            saludar.motion = Clip(Animaciones + "Waving.fbx");
            Conectar(nada, saludar, "Saludando", 0.25f);

            EditorUtility.SetDirty(controlador);
            return controlador;
        }

        static void Conectar(AnimatorState reposo, AnimatorState accion, string parametro, float duracion)
        {
            var ida = reposo.AddTransition(accion);
            ida.AddCondition(AnimatorConditionMode.If, 0f, parametro);
            var vuelta = accion.AddTransition(reposo);
            vuelta.AddCondition(AnimatorConditionMode.IfNot, 0f, parametro);
            foreach (var t in new[] { ida, vuelta })
            {
                t.hasExitTime = false;
                t.hasFixedDuration = true;
                t.duration = duracion;
            }
        }

        // ---------- Escena ----------

        static void CrearEscena(AnimatorController controlador)
        {
            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CrearLuz();
            CrearPlaza();
            var jugador = CrearJugador(controlador);
            var camara = CrearCamara(jugador.transform);
            Asignar(jugador.GetComponent<ControlAvatar>(), "camara", camara.transform);
            CrearAyuda();

            EditorSceneManager.SaveScene(escena, Escena);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Escena, true) };
        }

        static GameObject CrearJugador(AnimatorController controlador)
        {
            var jugador = new GameObject("Jugador");
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(Modelo));
            modelo.name = "Avatar";
            modelo.transform.SetParent(jugador.transform, false);

            var animador = modelo.GetComponent<Animator>();
            if (animador == null) animador = modelo.AddComponent<Animator>();
            // Unity 2022.3 importa el modelo con "Copy From Other" pero sin Animator ni Avatar
            // (quizás porque el nodo de la malla se llama igual que la raíz). Se usa el Avatar
            // de referencia, que es el mismo que tendría que haber copiado.
            if (animador.avatar == null)
                animador.avatar = AssetDatabase.LoadAllAssetsAtPath(Animaciones + "Walking.fbx")
                    .OfType<Avatar>().FirstOrDefault();
            animador.runtimeAnimatorController = controlador;
            animador.applyRootMotion = false;
            if (animador.avatar == null || !animador.avatar.isHuman)
                throw new Exception("El avatar no quedó como humanoide.");

            float alto = modelo.GetComponentInChildren<SkinnedMeshRenderer>().bounds.size.y;
            Debug.Log($"[RoyalGames] Altura del avatar: {alto:0.00} m");
            if (alto < 1.6f || alto > 1.9f)
                throw new Exception($"La altura del avatar es {alto:0.00} m y debería ser cercana a 1,75 m.");

            var cuerpo = jugador.AddComponent<CharacterController>();
            cuerpo.height = 1.75f;
            cuerpo.radius = 0.28f;
            cuerpo.skinWidth = 0.03f;
            cuerpo.center = new Vector3(0f, 1.75f / 2f + 0.03f, 0f);
            cuerpo.stepOffset = 0.3f;
            jugador.AddComponent<ControlAvatar>();
            foreach (var t in jugador.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;

            // SaveAsPrefabAssetAndConnect devuelve el prefab guardado, no el objeto de la
            // escena: la cámara y ControlAvatar tienen que apuntar al de la escena.
            PrefabUtility.SaveAsPrefabAssetAndConnect(
                jugador, Generado + "/Jugador.prefab", InteractionMode.AutomatedAction);
            return jugador;
        }

        static Camera CrearCamara(Transform jugador)
        {
            var objeto = new GameObject("Camara") { tag = "MainCamera" };
            var camara = objeto.AddComponent<Camera>();
            camara.fieldOfView = 50f;
            camara.nearClipPlane = 0.1f;
            camara.farClipPlane = 200f;
            objeto.AddComponent<AudioListener>();
            objeto.transform.position = jugador.position + new Vector3(0f, 2.1f, -3.5f);
            objeto.transform.LookAt(jugador.position + Vector3.up * 1.35f);
            Asignar(objeto.AddComponent<CamaraOrbital>(), "objetivo", jugador);
            return camara;
        }

        static void CrearLuz()
        {
            var sol = new GameObject("Sol").AddComponent<Light>();
            sol.type = LightType.Directional;
            sol.color = new Color(1f, 0.95f, 0.86f);
            sol.intensity = 1.6f;
            sol.shadows = LightShadows.Soft;
            sol.transform.rotation = Quaternion.Euler(48f, 32f, 0f);
            RenderSettings.sun = sol;

            string ruta = Generado + "/Cielo.mat";
            var cielo = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (cielo == null)
            {
                cielo = new Material(Shader.Find("Skybox/Procedural"));
                AssetDatabase.CreateAsset(cielo, ruta);
            }
            RenderSettings.skybox = cielo;
            RenderSettings.ambientMode = AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.62f, 0.66f, 0.76f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.46f, 0.46f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.24f, 0.24f);
        }

        static void CrearPlaza()
        {
            var plaza = new GameObject("Plaza").transform;
            var oscuro = CrearMaterial("Oscuro", Oscuro, 0.5f, 0f);
            var dorado = CrearMaterial("Dorado", Dorado, 0.7f, 0.85f);
            var alfombra = CrearMaterial("Alfombra", new Color(0.52f, 0.06f, 0.1f), 0.1f, 0f);

            Bloque(plaza, "Piso", new Vector3(0f, -0.1f, 0f), new Vector3(40f, 0.2f, 40f), CrearPiso());
            Bloque(plaza, "Alfombra", new Vector3(0f, 0.005f, 4f), new Vector3(2.4f, 0.01f, 10f), alfombra);

            foreach (int lado in new[] { -1, 1 })
            {
                Bloque(plaza, "Borde", new Vector3(lado * 20f, 0.5f, 0f), new Vector3(0.4f, 1f, 40.4f), oscuro);
                Bloque(plaza, "Borde", new Vector3(0f, 0.5f, lado * 20f), new Vector3(40.4f, 1f, 0.4f), oscuro);
            }

            // Escenario con escalones de 20 cm para probar subidas.
            for (int i = 0; i < 3; i++)
                Bloque(plaza, "Escalon", new Vector3(0f, 0.1f + i * 0.2f, 12f + i * 0.2f),
                    new Vector3(8f - i * 0.8f, 0.2f, 6f - i * 0.4f), i == 2 ? alfombra : oscuro);

            var rampa = Bloque(plaza, "Rampa", new Vector3(9f, 0.45f, 3f), new Vector3(3f, 0.2f, 6f), oscuro);
            rampa.transform.rotation = Quaternion.Euler(-12f, 0f, 0f);

            foreach (int x in new[] { -1, 1 })
            foreach (int z in new[] { -1, 1 })
            {
                var pie = new Vector3(x * 6f, 0f, 2f + z * 5f);
                Bloque(plaza, "Base", pie + Vector3.up * 0.2f, new Vector3(1.1f, 0.4f, 1.1f), dorado);
                Bloque(plaza, "Columna", pie + Vector3.up * 2.2f, new Vector3(0.7f, 1.8f, 0.7f), oscuro,
                    PrimitiveType.Cylinder);
                Bloque(plaza, "Capitel", pie + Vector3.up * 4.15f, new Vector3(1.1f, 0.3f, 1.1f), dorado);
            }
        }

        static GameObject Bloque(Transform padre, string nombre, Vector3 posicion, Vector3 medida, Material material,
            PrimitiveType forma = PrimitiveType.Cube)
        {
            var objeto = GameObject.CreatePrimitive(forma);
            objeto.name = nombre;
            objeto.transform.SetParent(padre, false);
            objeto.transform.localPosition = posicion;
            objeto.transform.localScale = medida;
            objeto.GetComponent<Renderer>().sharedMaterial = material;
            objeto.isStatic = true;
            return objeto;
        }

        static void CrearAyuda()
        {
            var lienzo = new GameObject("Ayuda").AddComponent<Canvas>();
            lienzo.renderMode = RenderMode.ScreenSpaceOverlay;
            var escala = lienzo.gameObject.AddComponent<CanvasScaler>();
            escala.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            escala.referenceResolution = new Vector2(1280f, 720f);
            escala.matchWidthOrHeight = 0.5f;

            var panel = new GameObject("Panel").AddComponent<Image>();
            panel.color = new Color(0.05f, 0.05f, 0.08f, 0.78f);
            var marco = panel.rectTransform;
            marco.SetParent(lienzo.transform, false);
            marco.anchorMin = marco.anchorMax = marco.pivot = Vector2.zero;
            marco.anchoredPosition = new Vector2(20f, 20f);
            marco.sizeDelta = new Vector2(330f, 158f);

            var texto = new GameObject("Texto").AddComponent<Text>();
            texto.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
            texto.fontSize = 17;
            texto.lineSpacing = 1.15f;
            texto.color = new Color(0.96f, 0.94f, 0.9f);
            texto.alignment = TextAnchor.MiddleLeft;
            texto.text =
                "<b>WASD o flechas</b>  caminar\n" +
                "<b>Shift</b>  correr\n" +
                "<b>H</b>  saludar\n" +
                "<b>B</b>  bailar o parar\n" +
                "<b>Arrastrar el mouse</b>  girar la cámara\n" +
                "<b>Rueda</b>  acercar o alejar";
            var caja = texto.rectTransform;
            caja.SetParent(marco, false);
            caja.anchorMin = Vector2.zero;
            caja.anchorMax = Vector2.one;
            caja.offsetMin = new Vector2(16f, 8f);
            caja.offsetMax = new Vector2(-12f, -8f);
        }

        // ---------- Utilidades ----------

        static void Asignar(Component destino, string campo, UnityEngine.Object valor)
        {
            var serializado = new SerializedObject(destino);
            var propiedad = serializado.FindProperty(campo);
            if (propiedad == null) throw new Exception($"{destino.GetType().Name} no tiene el campo {campo}");
            propiedad.objectReferenceValue = valor;
            serializado.ApplyModifiedPropertiesWithoutUndo();
        }

        static void CrearCarpeta(string ruta)
        {
            if (AssetDatabase.IsValidFolder(ruta)) return;
            string padre = Path.GetDirectoryName(ruta).Replace('\\', '/');
            CrearCarpeta(padre);
            AssetDatabase.CreateFolder(padre, Path.GetFileName(ruta));
        }
    }
}
