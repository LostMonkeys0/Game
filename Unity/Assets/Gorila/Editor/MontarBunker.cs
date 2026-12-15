// Menú "Gorila VR > Montar nivel búnker": convierte el mapa UndergroundBunker (Assets/UndergroundBunker)
// en el nivel del juego: jugador VR con manos de gorila, NavMesh horneado, el monstruo, luces que fallan
// y la salida al fondo de las minas. Cada salida vuelve a cargar el búnker, más oscuro y más difícil.
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;
using Unity.AI.Navigation;

public static class MontarBunker
{
    const string RAIZ = "Assets/UndergroundBunker";

    [MenuItem("Gorila VR/Montar nivel búnker")]
    public static void Montar()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RAIZ + "/Models/UndergroundBunker.fbx") == null)
        {
            MontarEscenaVR.Aviso("No encuentro " + RAIZ + "/Models/UndergroundBunker.fbx");
            return;
        }
        string monstruoRuta = MontarEscenaVR.Buscar("Monstruo", ".fbx");
        string manosRuta = MontarEscenaVR.Buscar("Manos_VR", ".fbx");
        var xrPrefab = MontarEscenaVR.BuscarXROrigin();
        if (monstruoRuta == null || manosRuta == null) { MontarEscenaVR.Aviso("No encuentro Monstruo.fbx o Manos_VR.fbx dentro de Assets."); return; }
        if (xrPrefab == null) { MontarEscenaVR.Aviso("No encuentro el prefab 'XR Origin (XR Rig)'. Pulsa antes 'Configurar todo para Meta Quest'."); return; }
        string carpeta = System.IO.Path.GetDirectoryName(monstruoRuta).Replace('\\', '/');
        string mat = carpeta + "/Materiales";
        if (!AssetDatabase.IsValidFolder(mat)) AssetDatabase.CreateFolder(carpeta, "Materiales");
        mat += "/";

        var prefabMonstruo = CrearPrefabMonstruo(monstruoRuta, carpeta);
        AjustarGraficos();
        PonerFiltroVHS(mat);
        var perfil = PerfilImagen(mat + "Efectos_imagen.asset");

        // 1) el botón del propio paquete: materiales, colisiones, luces y escaleras
        if (!EditorApplication.ExecuteMenuItem("Tools/Underground Bunker/Build Scene"))
        {
            MontarEscenaVR.Aviso("No pude ejecutar 'Tools > Underground Bunker > Build Scene'.");
            return;
        }
        var escena = EditorSceneManager.GetActiveScene();

        // 2) fuera el jugador de teclado y ratón del paquete
        var viejo = GameObject.Find("Player");
        if (viejo) Object.DestroyImmediate(viejo);
        var mapa = GameObject.Find("UndergroundBunker");
        if (mapa == null) { MontarEscenaVR.Aviso("No encuentro el mapa en la escena."); return; }
        foreach (var t in mapa.GetComponentsInChildren<Transform>(true))
        {
            var lz = t.GetComponent("LadderZone");
            if (lz) Object.DestroyImmediate(lz);
        }

        // cajas, barriles, conos y TNT: objetos sueltos que el monstruo rompe si se atora
        SepararRompibles.Separar(mapa, carpeta + "/EscenaBunker_Rompibles.asset");
        Physics.SyncTransforms();

        // 3) NavMesh horneado ahora (en las Quest tardaría mucho hornearlo al empezar)
        var sup = mapa.GetComponent<NavMeshSurface>();
        if (sup == null) sup = mapa.AddComponent<NavMeshSurface>();
        sup.collectObjects = CollectObjects.Children;
        sup.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        sup.BuildNavMesh();
        string rutaNav = carpeta + "/EscenaBunker_NavMesh.asset";
        AssetDatabase.DeleteAsset(rutaNav);
        AssetDatabase.CreateAsset(sup.navMeshData, rutaNav);

        // 4) jugador VR con manos de gorila
        var rig = MontarEscenaVR.CrearJugador(xrPrefab, manosRuta, Vector3.zero, out _, out _);
        var cam = rig.GetComponentInChildren<Camera>(true);
        if (cam)
        {
            cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.farClipPlane = 60f;
            cam.GetUniversalAdditionalCameraData().renderPostProcessing = true;
        }

        // 5) el nivel: luces que fallan, el monstruo, la salida, apagones y música
        var nivel = new GameObject("Nivel búnker").AddComponent<NivelBunker>();
        nivel.mapa = mapa.transform;
        nivel.jugador = rig.transform;
        nivel.puntoInicio = MontarEscenaVR.BuscarHijo(mapa.transform, "SPAWN_POINT");
        nivel.escaleraMinas = MontarEscenaVR.BuscarHijo(mapa.transform, "LADDERZONE_Mines");
        nivel.prefabMonstruo = prefabMonstruo;
        nivel.salida = AssetDatabase.LoadAssetAtPath<Material>(RAIZ + "/Materials/Hazard_Stripes.mat");
        nivel.perfilImagen = perfil;

        string ruta = carpeta + "/" + Partida.ESCENA_BUNKER + ".unity";
        EditorSceneManager.SaveScene(escena, ruta);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ruta, true) };   // el juego es solo el búnker
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA búnker: escena creada " + ruta + " (navmesh " + rutaNav + ")");
        if (!Application.isBatchMode)
            MontarEscenaVR.Aviso("Nivel búnker creado: " + ruta + "\n\nBajando por la salida de las minas vuelves al búnker, más oscuro y más difícil.");
    }

    static GameObject CrearPrefabMonstruo(string monstruoRuta, string carpeta)
    {
        // siempre: el FBX puede traer animaciones con otra duración (si no, Unity sigue usando los rangos viejos)
        MontarEscenaVR.AjustarModelo(monstruoRuta, colisiones: false, animado: true);
        MaterialesMonstruo(monstruoRuta, carpeta);
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(carpeta + "/Monstruo.controller");
        if (ctrl == null) ctrl = MontarEscenaVR.CrearAnimator(monstruoRuta, carpeta);
        var raiz = new GameObject("Monstruo");
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(monstruoRuta));
        modelo.transform.SetParent(raiz.transform, false);
        var animator = modelo.GetComponent<Animator>();
        if (animator == null) animator = modelo.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl; animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var agente = raiz.AddComponent<NavMeshAgent>();
        agente.radius = 0.45f; agente.height = 2.2f; agente.angularSpeed = 420f; agente.acceleration = 16f; agente.stoppingDistance = 0.4f;
        raiz.AddComponent<MonstruoIA>().animator = animator;
        var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, carpeta + "/Monstruo.prefab");
        Object.DestroyImmediate(raiz);
        return prefab;
    }

    /// Unity no saca las texturas que van dentro del FBX: el cuerpo quedaba blanco y las luces lo teñían.
    /// Aquí cada material del monstruo pasa a ser un material propio con su textura pixelada
    /// (Texturas_monstruo/Monstruo_pelo.png y Monstruo_pecho.png) y los ojos brillan.
    static void MaterialesMonstruo(string fbx, string carpeta)
    {
        string texDir = carpeta + "/Texturas_monstruo", matDir = carpeta + "/Materiales/Monstruo";
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(carpeta + "/Materiales", "Monstruo");
        Texture2D Tex(string n)
        {
            string r = texDir + "/" + n + ".png";
            var ti = AssetImporter.GetAtPath(r) as TextureImporter;
            if (ti == null) { Debug.LogWarning("GORILA búnker: falta " + r); return null; }
            if (ti.filterMode != FilterMode.Point || ti.mipmapEnabled)
            { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(r);
        }
        var pelo = Tex("Monstruo_pelo"); var pecho = Tex("Monstruo_pecho");

        // quitar los cambios anteriores para leer los materiales tal como vienen en el FBX
        var imp = (ModelImporter)AssetImporter.GetAtPath(fbx);
        foreach (var k in imp.GetExternalObjectMap().Keys.ToList()) imp.RemoveRemap(k);
        imp.SaveAndReimport();

        foreach (var src in AssetDatabase.LoadAllAssetsAtPath(fbx).OfType<Material>().ToList())
        {
            string ruta = matDir + "/" + src.name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
            if (m == null) { m = new Material(src); AssetDatabase.CreateAsset(m, ruta); }
            else m.CopyPropertiesFromMaterial(src);
            m.name = src.name;
            var tex = src.name == "Cara" ? pecho : (src.name == "Cuerpo" || src.name == "Pelo" || src.name == "Muneca") ? pelo : null;
            if (tex) { m.SetTexture("_BaseMap", tex); m.SetColor("_BaseColor", Color.white); }
            m.SetFloat("_Smoothness", 0.12f);
            if (src.name == "Ojo_brillo")
            { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", Color.white * 2f); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
            EditorUtility.SetDirty(m);
            imp.AddRemap(new AssetImporter.SourceAssetIdentifier(src), m);
        }
        AssetDatabase.SaveAssets();
        imp.SaveAndReimport();
    }

    /// Solo brillo, filtro y calidad, sin volver a montar la escena.
    [MenuItem("Gorila VR/Ajustar brillo y calidad")]
    public static void SoloImagen()
    {
        string mat = AssetDatabase.GUIDToAssetPath(AssetDatabase.FindAssets("Efectos_imagen t:VolumeProfile")[0]);
        mat = mat.Substring(0, mat.LastIndexOf('/') + 1);
        AjustarGraficos(); PonerFiltroVHS(mat); PerfilImagen(mat + "Efectos_imagen.asset");
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA imagen ajustada en " + mat);
    }

    // más luces por objeto; en PC sombras suaves de las luces del techo (en las Quest no, para que vaya fluido)
    static void AjustarGraficos()
    {
        foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Select(AssetDatabase.GUIDToAssetPath))
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(g);
            if (urp == null) continue;
            urp.maxAdditionalLightsCount = Mathf.Max(urp.maxAdditionalLightsCount, 8);
            var so = new SerializedObject(urp);
            bool pc = g.Contains("PC");
            var p1 = so.FindProperty("m_AdditionalLightShadowsSupported"); if (p1 != null) p1.boolValue = pc;
            var p2 = so.FindProperty("m_AdditionalLightsShadowmapResolution"); if (p2 != null && pc) p2.intValue = 4096;
            var p3 = so.FindProperty("m_SoftShadowsSupported"); if (p3 != null && pc) p3.boolValue = true;
            so.ApplyModifiedProperties();
            urp.renderScale = 1f; urp.msaaSampleCount = pc ? 4 : 2;      // resolución completa y bordes sin dientes de sierra
            EditorUtility.SetDirty(urp);
        }
    }

    /// Efectos de imagen: las luces brillan (bloom), color de cine y un poco más de contraste.
    static UnityEngine.Rendering.VolumeProfile PerfilImagen(string ruta)
    {
        var p = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>(ruta);
        if (p == null) { p = ScriptableObject.CreateInstance<UnityEngine.Rendering.VolumeProfile>(); AssetDatabase.CreateAsset(p, ruta); }
        if (!p.TryGet(out Bloom bloom)) { bloom = p.Add<Bloom>(true); AssetDatabase.AddObjectToAsset(bloom, p); }
        bloom.active = true;
        bloom.threshold.Override(0.85f); bloom.intensity.Override(0.6f); bloom.scatter.Override(0.65f);
        if (!p.TryGet(out Tonemapping tono)) { tono = p.Add<Tonemapping>(true); AssetDatabase.AddObjectToAsset(tono, p); }
        tono.mode.Override(TonemappingMode.Neutral);
        if (!p.TryGet(out ColorAdjustments color)) { color = p.Add<ColorAdjustments>(true); AssetDatabase.AddObjectToAsset(color, p); }
        color.postExposure.Override(0.65f); color.contrast.Override(12f); color.saturation.Override(6f);
        EditorUtility.SetDirty(p);
        return p;
    }

    /// Añade el filtro de cinta VHS a la pantalla (en todos los renderizadores: PC y Quest).
    static void PonerFiltroVHS(string carpetaMat)
    {
        var shader = Shader.Find("Gorila/VHS");
        if (shader == null) { Debug.LogWarning("GORILA: no encuentro el shader Gorila/VHS"); return; }
        string ruta = carpetaMat + "Filtro_VHS.mat";
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, ruta); }
        m.shader = shader;
        m.SetFloat("_Intensidad", 0.12f);   // solo un toque: más fuerte emborrona y oscurece
        EditorUtility.SetDirty(m);

        foreach (var g in AssetDatabase.FindAssets("t:UniversalRendererData").Select(AssetDatabase.GUIDToAssetPath).Where(p => p.StartsWith("Assets/")))
        {
            var datos = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(g);
            if (datos == null) continue;
            var f = datos.rendererFeatures.OfType<FullScreenPassRendererFeature>().FirstOrDefault(x => x && x.name == "VHS");
            if (f == null)
            {
                f = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                f.name = "VHS";
                AssetDatabase.AddObjectToAsset(f, datos);
                AssetDatabase.TryGetGUIDAndLocalFileIdentifier(f, out string _, out long id);
                var so = new SerializedObject(datos);
                var lista = so.FindProperty("m_RendererFeatures");
                var mapa = so.FindProperty("m_RendererFeatureMap");
                lista.arraySize++; lista.GetArrayElementAtIndex(lista.arraySize - 1).objectReferenceValue = f;
                mapa.arraySize++; mapa.GetArrayElementAtIndex(mapa.arraySize - 1).longValue = id;
                so.ApplyModifiedProperties();
            }
            f.passMaterial = m;
            f.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.AfterRenderingPostProcessing;
            f.fetchColorBuffer = true;
            f.SetActive(true);
            EditorUtility.SetDirty(f);
            EditorUtility.SetDirty(datos);
        }
    }
}
