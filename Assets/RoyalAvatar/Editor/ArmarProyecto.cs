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
    /// Configura los FBX de los avatares y arma los materiales, los Animator, el prefab y la escena de prueba.
    /// Se puede volver a correr desde el menú RoyalGames cuando cambie un modelo.
    /// </summary>
    public static class ArmarProyecto
    {
        /// <summary>
        /// Archivos y medidas de un avatar. Cada uno usa sus propios clips: la mujer tiene la cadera
        /// más ancha y otro porte, y con los del hombre las manos se le meten en el cuerpo.
        /// </summary>
        class Ficha
        {
            public string Nombre;
            public string Archivo;
            public string Textura;
            public string Piel;
            // En m/s, medidas sobre el pie apoyado de sus clips de caminar y correr.
            public float Caminar;
            public float Correr;

            public string Modelo => $"{Raiz}/Modelo/{Archivo}.fbx";
            public string Animacion(string clip) => $"{Raiz}/Animaciones/{Archivo}@{clip}.fbx";
        }

        // La escena arranca con el primero.
        static readonly Ficha[] Fichas =
        {
            new Ficha
            {
                Nombre = "Mujer", Archivo = "RoyalAvatarMujer", Textura = "avatar_mujer", Piel = "PielMujer",
                Caminar = 1.58f, Correr = 3.34f
            },
            new Ficha
            {
                Nombre = "Hombre", Archivo = "RoyalAvatar", Textura = "avatar", Piel = "Piel",
                Caminar = 1.55f, Correr = 4f
            }
        };

        const string Raiz = "Assets/RoyalAvatar";
        const string Generado = Raiz + "/Generado";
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

            var mascara = CrearMascara();
            var controladores = new AnimatorController[Fichas.Length];
            for (int i = 0; i < Fichas.Length; i++)
            {
                ConfigurarModelos(Fichas[i]);
                UsarPiel(Fichas[i], CrearPiel(Fichas[i]));
                controladores[i] = CrearAnimador(Fichas[i], mascara);
            }
            CrearEscena(controladores);

            PlayerSettings.companyName = "RoyalGames";
            PlayerSettings.productName = "RoyalMundo3D";
            AssetDatabase.SaveAssets();
            Debug.Log("[RoyalGames] Escena de prueba lista: " + Escena);
        }

        // ---------- Modelos ----------

        static void ConfigurarModelos(Ficha ficha)
        {
            // Los FBX sin malla vienen en pose T exacta y el del hombre con malla, en pose A.
            // El Avatar humanoide se define con la pose T y lo comparten todos los archivos
            // del mismo personaje: si se creara desde la pose A, los brazos quedarían corridos.
            string referencia = ficha.Animacion("Walking");
            Configurar(referencia, "Caminar", null, false);
            var avatar = AvatarDe(ficha);
            if (avatar == null || !avatar.isValid || !avatar.isHuman)
                throw new Exception("Unity no pudo crear el Avatar humanoide desde " + referencia);

            Configurar(ficha.Animacion("Running"), "Correr", avatar, false);
            Configurar(ficha.Animacion("Waving"), "Saludar", avatar, false);
            Configurar(ficha.Animacion("HipHopDancing"), "Bailar", avatar, false);
            Configurar(ficha.Modelo, "Quieto", avatar, true);
            ArmarCuerpo.RevisarModelo(ficha.Modelo);
        }

        static Avatar AvatarDe(Ficha ficha) =>
            AssetDatabase.LoadAllAssetsAtPath(ficha.Animacion("Walking")).OfType<Avatar>().FirstOrDefault();

        static void Configurar(string ruta, string nombreClip, Avatar avatar, bool conMalla)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ruta);
            if (importador == null) throw new Exception("No se encontró " + ruta);

            importador.animationType = ModelImporterAnimationType.Human;
            importador.avatarSetup = avatar == null
                ? ModelImporterAvatarSetup.CreateFromThisModel
                : ModelImporterAvatarSetup.CopyFromOther;
            if (avatar != null) importador.sourceAvatar = avatar;
            importador.importCameras = false;
            importador.importLights = false;
            // El modelo con malla trae las formas del cuerpo (gordo, delgado, musculoso).
            if (conMalla) ArmarCuerpo.PrepararModelo(importador);
            // Los huesos quedan expuestos para poder colgarles prendas y accesorios.
            importador.optimizeGameObjects = false;
            // El vestidor recorta en el juego la piel que queda debajo de la ropa.
            importador.isReadable = conMalla;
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

        static Material CrearPiel(Ficha ficha)
        {
            string textura = $"{Raiz}/Texturas/{ficha.Textura}";
            string rutaNormal = textura + "_normal.png";
            var normal = (TextureImporter)AssetImporter.GetAtPath(rutaNormal);
            if (normal.textureType != TextureImporterType.NormalMap)
            {
                normal.textureType = TextureImporterType.NormalMap;
                normal.SaveAndReimport();
            }

            var piel = CrearMaterial(ficha.Piel, Color.white, 0.32f, 0f);
            piel.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textura + "_color.jpg"));
            piel.SetTexture("_BumpMap", AssetDatabase.LoadAssetAtPath<Texture2D>(rutaNormal));
            piel.SetFloat("_BumpScale", 0.8f);
            piel.EnableKeyword("_NORMALMAP");
            return piel;
        }

        static void UsarPiel(Ficha ficha, Material piel)
        {
            var importador = (ModelImporter)AssetImporter.GetAtPath(ficha.Modelo);
            var nombres = AssetDatabase.LoadAllAssetsAtPath(ficha.Modelo)
                .OfType<Material>().Select(m => m.name).ToArray();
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

        static AnimatorController CrearAnimador(Ficha ficha, AvatarMask mascara)
        {
            string ruta = $"{Generado}/{ficha.Archivo}.controller";
            AssetDatabase.DeleteAsset(ruta);
            var controlador = AnimatorController.CreateAnimatorControllerAtPath(ruta);
            controlador.AddParameter("Velocidad", AnimatorControllerParameterType.Float);
            controlador.AddParameter("Saludando", AnimatorControllerParameterType.Bool);
            controlador.AddParameter("Bailando", AnimatorControllerParameterType.Bool);

            var moverse = controlador.CreateBlendTreeInController("Moverse", out var mezcla, 0);
            mezcla.blendType = BlendTreeType.Simple1D;
            mezcla.blendParameter = "Velocidad";
            mezcla.useAutomaticThresholds = false;
            mezcla.AddChild(Clip(ficha.Modelo), 0f);
            mezcla.AddChild(Clip(ficha.Animacion("Walking")), ficha.Caminar);
            mezcla.AddChild(Clip(ficha.Animacion("Running")), ficha.Correr);
            moverse.iKOnFeet = true;

            var cuerpo = controlador.layers[0].stateMachine;
            cuerpo.defaultState = moverse;
            var bailar = cuerpo.AddState("Bailar");
            bailar.motion = Clip(ficha.Animacion("HipHopDancing"));
            bailar.iKOnFeet = true;
            Conectar(moverse, bailar, "Bailando", 0.25f);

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
            saludar.motion = Clip(ficha.Animacion("Waving"));
            Conectar(nada, saludar, "Saludando", 0.25f);

            EditorUtility.SetDirty(controlador);
            return controlador;
        }

        /// <summary>El saludo mueve solo el brazo derecho: se puede saludar caminando.</summary>
        static AvatarMask CrearMascara()
        {
            string ruta = Generado + "/BrazoDerecho.mask";
            AssetDatabase.DeleteAsset(ruta);
            var mascara = new AvatarMask();
            for (var parte = AvatarMaskBodyPart.Root; parte < AvatarMaskBodyPart.LastBodyPart; parte++)
                mascara.SetHumanoidBodyPartActive(parte,
                    parte == AvatarMaskBodyPart.RightArm || parte == AvatarMaskBodyPart.RightFingers);
            AssetDatabase.CreateAsset(mascara, ruta);
            return mascara;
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

        static void CrearEscena(AnimatorController[] controladores)
        {
            var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

            CrearLuz();
            CrearPlaza();
            var jugador = CrearJugador(controladores);
            var camara = CrearCamara(jugador.transform);
            Asignar(jugador.GetComponent<ControlAvatar>(), "camara", camara.transform);
            CrearAyuda();

            EditorSceneManager.SaveScene(escena, Escena);
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Escena, true) };
        }

        static GameObject CrearJugador(AnimatorController[] controladores)
        {
            var jugador = new GameObject("Jugador");
            var cuerpo = jugador.AddComponent<CharacterController>();
            cuerpo.height = 1.75f;
            cuerpo.radius = 0.28f;
            cuerpo.skinWidth = 0.03f;
            cuerpo.center = new Vector3(0f, 1.75f / 2f + 0.03f, 0f);
            cuerpo.stepOffset = 0.3f;

            var control = new SerializedObject(jugador.AddComponent<ControlAvatar>());
            var personajes = control.FindProperty("personajes");
            personajes.arraySize = Fichas.Length;
            for (int i = 0; i < Fichas.Length; i++)
            {
                var animador = CrearAvatar(Fichas[i], controladores[i], jugador.transform);
                animador.gameObject.SetActive(i == 0);
                var personaje = personajes.GetArrayElementAtIndex(i);
                personaje.FindPropertyRelative("nombre").stringValue = Fichas[i].Nombre;
                personaje.FindPropertyRelative("animador").objectReferenceValue = animador;
                personaje.FindPropertyRelative("velocidadCaminar").floatValue = Fichas[i].Caminar;
                personaje.FindPropertyRelative("velocidadCorrer").floatValue = Fichas[i].Correr;
            }
            control.ApplyModifiedPropertiesWithoutUndo();
            foreach (var t in jugador.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = 2;
            ArmarVestidor.Agregar(jugador);
            ArmarCuerpo.Agregar(jugador);

            // SaveAsPrefabAssetAndConnect devuelve el prefab guardado, no el objeto de la
            // escena: la cámara y ControlAvatar tienen que apuntar al de la escena.
            PrefabUtility.SaveAsPrefabAssetAndConnect(
                jugador, Generado + "/Jugador.prefab", InteractionMode.AutomatedAction);
            return jugador;
        }

        static Animator CrearAvatar(Ficha ficha, AnimatorController controlador, Transform jugador)
        {
            var modelo = (GameObject)PrefabUtility.InstantiatePrefab(
                AssetDatabase.LoadAssetAtPath<GameObject>(ficha.Modelo));
            modelo.name = ficha.Nombre;
            modelo.transform.SetParent(jugador, false);

            var animador = modelo.GetComponent<Animator>();
            if (animador == null) animador = modelo.AddComponent<Animator>();
            // Unity 2022.3 importa el modelo con "Copy From Other" pero sin Animator ni Avatar
            // (quizás porque el nodo de la malla se llama igual que la raíz). Se usa el Avatar
            // de referencia, que es el mismo que tendría que haber copiado.
            if (animador.avatar == null) animador.avatar = AvatarDe(ficha);
            animador.runtimeAnimatorController = controlador;
            animador.applyRootMotion = false;
            if (animador.avatar == null || !animador.avatar.isHuman)
                throw new Exception($"El avatar {ficha.Nombre} no quedó como humanoide.");

            // Se mide la malla en su pose original: los bounds del renderer dan de más.
            var piel = modelo.GetComponentInChildren<SkinnedMeshRenderer>();
            float alto = Mathf.Abs(piel.transform.TransformVector(piel.sharedMesh.bounds.size).y);
            Debug.Log($"[RoyalGames] Altura de {ficha.Nombre}: {alto:0.00} m");
            if (alto < 1.6f || alto > 1.9f)
                throw new Exception($"La altura de {ficha.Nombre} es {alto:0.00} m y debería ser cercana a 1,75 m.");
            return animador;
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
            marco.sizeDelta = new Vector2(330f, 426f);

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
                "<b>C</b>  cambiar entre mujer y hombre\n" +
                "<b>V</b>  poner o sacar la corona\n" +
                "<b>R</b>  poner o sacar la remera\n" +
                "<b>T</b>  poner o sacar el pantalón\n" +
                "<b>Z</b>  poner o sacar las zapatillas\n" +
                "<b>L</b>  cambiar el peinado\n" +
                "<b>K</b>  cambiar el color del pelo\n" +
                "<b>Y</b>  probar las remeras del vestidor\n" +
                "<b>U</b>  probar gorros y gorras\n" +
                "<b>I</b>  probar lentes, barbas y máscaras\n" +
                "<b>O</b>  probar camperas, tops y cadenas\n" +
                "<b>P</b>  panel para cambiar el cuerpo\n" +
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
