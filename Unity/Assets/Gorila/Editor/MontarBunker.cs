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

        var prefabMonstruo = CrearPrefabMonstruo(monstruoRuta, carpeta, "Monstruo");
        // la araña de las minas (si falta el modelo, en las minas sale el monstruo de siempre)
        string aranaRuta = MontarEscenaVR.Buscar("Arana", ".fbx");
        var prefabArana = aranaRuta != null ? CrearPrefabMonstruo(aranaRuta, carpeta, "Arana") : null;
        AjustarGraficos();
        PonerFiltroVHS(mat);
        var perfil = PerfilImagen(mat + "Efectos_imagen.asset");

        // los materiales de una versión anterior del mapa pueden traer relieves que ya no van con su textura nueva
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { RAIZ + "/Materials" }))
        {
            var viejoMat = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (!viejoMat.HasProperty("_BumpMap") || !viejoMat.GetTexture("_BumpMap")) continue;
            viejoMat.SetTexture("_BumpMap", null); viejoMat.DisableKeyword("_NORMALMAP");
        }

        // 1) el botón del propio paquete: materiales, colisiones, luces y escaleras
        if (!EditorApplication.ExecuteMenuItem("Tools/Underground Bunker/Build Scene"))
        {
            MontarEscenaVR.Aviso("No pude ejecutar 'Tools > Underground Bunker > Build Scene'.");
            return;
        }
        var escena = EditorSceneManager.GetActiveScene();
        TexturasTerror();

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

        // llaves, monedas y trampas del laberinto, con los scripts de este juego
        ContenidoLaberinto.Adaptar(mapa, carpeta + "/EscenaBunker_Brillos.asset");

        // cajas, barriles, conos y TNT: objetos sueltos que el monstruo rompe si se atora
        SepararRompibles.Separar(mapa, carpeta + "/EscenaBunker_Rompibles.asset");
        Physics.SyncTransforms();

        TechosSolidos(mapa.transform, carpeta + "/EscenaBunker_Techos.asset");
        TaparSalidaLaberinto(mapa.transform);
        ZonaLava(mapa.transform);
        TrocearMapa.Trocear(mapa, carpeta + "/EscenaBunker_Trozos.asset");
        PlayerSettings.bakeCollisionMeshes = true;      // las colisiones ya preparadas: si no, las Quest tardan al cargar

        // 3) NavMesh horneado ahora (en las Quest tardaría mucho hornearlo al empezar)
        var sup = mapa.GetComponent<NavMeshSurface>();
        if (sup == null) sup = mapa.AddComponent<NavMeshSurface>();
        sup.collectObjects = CollectObjects.Children;
        sup.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        // las vigas de las minas quedan a 2 m del suelo: el monstruo, a cuatro patas, pasa por debajo
        var ajustes = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/NavMeshAreas.asset")[0]);
        var agente = ajustes.FindProperty("m_Settings").GetArrayElementAtIndex(0);
        agente.FindPropertyRelative("agentHeight").floatValue = 1.5f;
        agente.FindPropertyRelative("agentRadius").floatValue = 0.4f;
        agente.FindPropertyRelative("agentClimb").floatValue = 0.75f;
        ajustes.ApplyModifiedPropertiesWithoutUndo();
        sup.BuildNavMesh();
        string rutaNav = carpeta + "/EscenaBunker_NavMesh.asset";
        AssetDatabase.DeleteAsset(rutaNav);
        AssetDatabase.CreateAsset(sup.navMeshData, rutaNav);
        Debug.Log("GORILA pasos del monstruo: " + SaltosMonstruo.Poner(mapa.transform, sup));

        // 4) jugador VR con manos de gorila
        var rig = MontarEscenaVR.CrearJugador(xrPrefab, manosRuta, Vector3.zero, out _, out _);
        // el cuerpo del gorila con brazos (solo lo usa la versión de PC; en las gafas se queda apagado)
        string cuerpoRuta = MontarEscenaVR.Buscar("Jugador", ".fbx");
        if (cuerpoRuta != null)
        {
            var cuerpo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(cuerpoRuta));
            PrefabUtility.UnpackPrefabInstance(cuerpo, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
            cuerpo.name = "CuerpoGorila"; cuerpo.transform.SetParent(rig.transform, false);
            foreach (var t in cuerpo.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = MontarEscenaVR.CAPA_JUGADOR;
            cuerpo.AddComponent<BrazosGorila>(); cuerpo.SetActive(false);
        }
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
        nivel.prefabMonstruo = prefabMonstruo; nivel.prefabArana = prefabArana;
        nivel.salida = AssetDatabase.LoadAssetAtPath<Material>(RAIZ + "/Materials/Hazard_Stripes.mat");
        nivel.perfilImagen = perfil;
        nivel.puntos = PuntosAlcanzables(mapa.transform, nivel.puntoInicio.position);

        string ruta = carpeta + "/" + Partida.ESCENA_BUNKER + ".unity";
        EditorSceneManager.SaveScene(escena, ruta);
        // qué se ve desde dónde: lo que queda detrás de las paredes no se dibuja
        StaticOcclusionCulling.smallestOccluder = 3f; StaticOcclusionCulling.smallestHole = 0.25f; StaticOcclusionCulling.backfaceThreshold = 100f;
        bool oclusion = StaticOcclusionCulling.Compute();
        EditorSceneManager.SaveScene(escena, ruta);
        Debug.Log("GORILA oclusión: " + oclusion + ", " + StaticOcclusionCulling.umbraDataSize / 1024 + " KB");
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ruta, true) };   // el juego es solo el búnker
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA búnker: escena creada " + ruta + " (navmesh " + rutaNav + ")");
        if (!Application.isBatchMode)
            MontarEscenaVR.Aviso("Nivel búnker creado: " + ruta + "\n\nBajando por la salida de las minas vuelves al búnker, más oscuro y más difícil.");
    }

    /// Lava: quema al jugador (Lava.cs) y el monstruo no camina por ella.
    static void ZonaLava(Transform mapa)
    {
        Bounds b = default; bool hay = false;
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>())
        {
            var m = r.GetComponent<MeshFilter>().sharedMesh; var mats = r.sharedMaterials; Vector3[] v = null;
            for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
            {
                if (!mats[s] || mats[s].name != "Lava") continue;
                v ??= m.vertices;
                foreach (int i in m.GetTriangles(s))
                { var p = r.transform.TransformPoint(v[i]); if (hay) b.Encapsulate(p); else { b = new Bounds(p, Vector3.zero); hay = true; } }
            }
        }
        if (!hay) { Debug.Log("GORILA lava: este mapa no tiene"); return; }
        var go = new GameObject("Lava_quema"); go.transform.SetParent(mapa, true); go.layer = 2;
        go.transform.SetPositionAndRotation(b.center, Quaternion.identity);
        var caja = go.AddComponent<BoxCollider>(); caja.isTrigger = true;
        caja.size = new Vector3(b.size.x, 1.2f, b.size.z); caja.center = Vector3.down * 0.2f;      // hasta 40 cm por encima
        go.AddComponent<Lava>();
        var no = go.AddComponent<NavMeshModifierVolume>(); no.area = 1;      // 1 = Not Walkable
        no.size = new Vector3(b.size.x + 0.4f, 1.6f, b.size.z + 0.4f); no.center = Vector3.zero;
        Debug.Log("GORILA lava: " + b.center.ToString("F1") + " tamaño " + b.size.ToString("F1"));
    }

    /// Puntos del suelo a los que se puede llegar andando y por las escaleras: ahí van el monstruo y la salida.
    static Vector3[] PuntosAlcanzables(Transform mapa, Vector3 inicio)
    {
        var bases = new System.Collections.Generic.List<Vector3>();
        void Base(Vector3 p) { if (NavMesh.SamplePosition(p, out var h, 2.5f, NavMesh.AllAreas)) bases.Add(h.position); else Debug.LogWarning("GORILA: sin suelo cerca de " + p); }
        Base(inicio);
        foreach (var c in mapa.GetComponentsInChildren<BoxCollider>())
            if (c.name.StartsWith("LADDERZONE") && !c.name.EndsWith("MazeExit"))
            { var b = c.bounds; Base(new Vector3(b.center.x, b.min.y + 0.2f, b.center.z)); Base(new Vector3(b.center.x, b.max.y - 1.5f, b.center.z)); }
        var nav = NavMesh.CalculateTriangulation(); int n = nav.indices.Length / 3;
        var suma = new float[n]; float total = 0f;
        for (int i = 0; i < n; i++)
        {
            Vector3 a = nav.vertices[nav.indices[i * 3]], b = nav.vertices[nav.indices[i * 3 + 1]], c = nav.vertices[nav.indices[i * 3 + 2]];
            suma[i] = total += Vector3.Cross(b - a, c - a).magnitude * 0.5f;
        }
        var rnd = new System.Random(7); var res = new System.Collections.Generic.List<Vector3>(); var camino = new NavMeshPath(); int fuera = 0;
        for (int k = 0; k < 1400; k++)
        {
            int i = System.Array.BinarySearch(suma, (float)rnd.NextDouble() * total); if (i < 0) i = ~i; i = Mathf.Min(i, n - 1);
            float u = (float)rnd.NextDouble(), w = (float)rnd.NextDouble(); if (u + w > 1f) { u = 1f - u; w = 1f - w; }
            Vector3 a = nav.vertices[nav.indices[i * 3]], b = nav.vertices[nav.indices[i * 3 + 1]], c = nav.vertices[nav.indices[i * 3 + 2]];
            if (!NavMesh.SamplePosition(a + (b - a) * u + (c - a) * w, out var h, 1f, NavMesh.AllAreas)) continue;
            if (bases.Any(q => NavMesh.CalculatePath(q, h.position, NavMesh.AllAreas, camino) && camino.status == NavMeshPathStatus.PathComplete)) res.Add(h.position); else fuera++;
        }
        var minas = res.Where(p => p.y < -9f).ToList();
        Debug.Log("GORILA puntos: " + res.Count + " alcanzables, " + fuera + " no; suelo " + total.ToString("F0") + " m2; minas " + minas.Count
            + (minas.Count > 0 ? " en x " + minas.Min(p => p.x).ToString("F0") + ".." + minas.Max(p => p.x).ToString("F0") + " z " + minas.Min(p => p.z).ToString("F0") + ".." + minas.Max(p => p.z).ToString("F0") : ""));
        return res.ToArray();
    }

    /// En el paquete los techos (Ceiling_Panels, Maze_Ceiling) solo se ven: se les pone colisión para que nadie salga del mapa trepando.
    /// Los huecos de las escaleras siguen abiertos porque la malla ya los trae.
    static void TechosSolidos(Transform mapa, string ruta)
    {
        AssetDatabase.DeleteAsset(ruta);
        var almacen = ScriptableObject.CreateInstance<MallasRompibles>();
        AssetDatabase.CreateAsset(almacen, ruta);
        int n = 0;
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>())
        {
            if (r.GetComponent<Collider>()) continue;
            var m = r.GetComponent<MeshFilter>().sharedMesh; var mats = r.sharedMaterials;
            var t = new System.Collections.Generic.List<int>();
            for (int s = 0; s < m.subMeshCount && s < mats.Length; s++)
                if (mats[s] && (mats[s].name.StartsWith("Ceiling_Panels") || mats[s].name.EndsWith("_Ceiling"))) t.AddRange(m.GetTriangles(s));
            if (t.Count == 0) continue;
            var techo = new Mesh { name = r.name + "_Techo", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32, vertices = m.vertices, triangles = t.ToArray() };
            techo.Optimize(); techo.RecalculateBounds();
            AssetDatabase.AddObjectToAsset(techo, almacen);
            var go = new GameObject(techo.name); go.transform.SetParent(r.transform, false);
            go.AddComponent<MeshCollider>().sharedMesh = techo;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;      // que nadie "camine" por encima del techo
            n++;
        }
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        Debug.Log("GORILA techos sólidos: " + n);
    }

    /// La escalera LADDERZONE_MazeExit sube a un hueco que da fuera del mapa: se cierra con una tapa.
    static void TaparSalidaLaberinto(Transform mapa)
    {
        var zona = MontarEscenaVR.BuscarHijo(mapa, "LADDERZONE_MazeExit");
        if (zona == null) { Debug.LogWarning("GORILA búnker: no encuentro LADDERZONE_MazeExit"); return; }
        Physics.SyncTransforms();
        var z = zona.GetComponent<BoxCollider>().bounds;
        // por dónde se ve el vacío mirando hacia arriba desde el suelo
        Bounds hueco = default; int n = 0;
        for (float x = z.min.x - 4f; x <= z.max.x + 0.5f; x += 0.1f)
            for (float w = z.min.z - 3f; w <= z.max.z + 3f; w += 0.1f)
            {
                var p = new Vector3(x, z.min.y + 0.6f, w);
                if (!Physics.Raycast(p, Vector3.down, 1.5f, 1, QueryTriggerInteraction.Ignore)) continue;      // fuera del laberinto
                if (Physics.Raycast(p, Vector3.up, 30f, 1, QueryTriggerInteraction.Ignore)) continue;
                if (n++ == 0) hueco = new Bounds(p, Vector3.zero); else hueco.Encapsulate(p);
            }
        if (n == 0) { Debug.Log("GORILA búnker: la salida del laberinto ya está cerrada"); return; }
        var tapa = GameObject.CreatePrimitive(PrimitiveType.Cube);
        tapa.name = "Tapa_salida_laberinto"; tapa.transform.SetParent(mapa, true);
        tapa.transform.position = new Vector3(hueco.center.x, z.max.y - 0.45f, hueco.center.z);
        tapa.transform.localScale = new Vector3(hueco.size.x + 0.3f, 0.2f, hueco.size.z + 0.3f);
        tapa.GetComponent<Renderer>().sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(RAIZ + "/Materials/Iron_Dark.mat");
        tapa.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
        Debug.Log("GORILA tapa: " + tapa.transform.position.ToString("F2") + " tamaño " + tapa.transform.localScale.ToString("F2") + " (" + n + " puntos abiertos)");
    }

    static GameObject CrearPrefabMonstruo(string monstruoRuta, string carpeta, string nombre)
    {
        // siempre: el FBX puede traer animaciones con otra duración (si no, Unity sigue usando los rangos viejos)
        MontarEscenaVR.AjustarModelo(monstruoRuta, colisiones: false, animado: true);
        MaterialesMonstruo(monstruoRuta, carpeta, nombre);
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(carpeta + "/" + nombre + ".controller");
        if (ctrl == null) ctrl = MontarEscenaVR.CrearAnimator(monstruoRuta, carpeta, nombre);
        var raiz = new GameObject(nombre);
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(monstruoRuta));
        modelo.transform.SetParent(raiz.transform, false);
        var animator = modelo.GetComponent<Animator>();
        if (animator == null) animator = modelo.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl; animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var agente = raiz.AddComponent<NavMeshAgent>();
        agente.radius = 0.45f; agente.height = 2.2f; agente.angularSpeed = 420f; agente.acceleration = 16f; agente.stoppingDistance = 0.4f;
        var ia = raiz.AddComponent<MonstruoIA>(); ia.animator = animator;
        if (nombre == "Arana")
        {
            ia.arana = true; ia.alturaOjos = 1.5f;
            // que no desaparezca con las patas estiradas: la caja de la malla, con sitio para todas las posturas
            foreach (var r in modelo.GetComponentsInChildren<SkinnedMeshRenderer>()) { var b = r.localBounds; b.Expand(b.size * 0.6f); r.localBounds = b; }
        }
        var prefab = PrefabUtility.SaveAsPrefabAsset(raiz, carpeta + "/" + nombre + ".prefab");
        Object.DestroyImmediate(raiz);
        return prefab;
    }

    /// Unity no saca las texturas que van dentro del FBX: el cuerpo quedaba blanco y las luces lo teñían.
    /// Aquí cada material del monstruo pasa a ser un material propio con su textura pixelada
    /// (Texturas_monstruo/Monstruo_pelo.png y Monstruo_pecho.png) y los ojos brillan.
    static void MaterialesMonstruo(string fbx, string carpeta, string nombre)
    {
        string texDir = carpeta + "/Texturas_monstruo", matDir = carpeta + "/Materiales/" + nombre;
        if (!AssetDatabase.IsValidFolder(matDir)) AssetDatabase.CreateFolder(carpeta + "/Materiales", nombre);
        Texture2D Tex(string n)
        {
            string r = texDir + "/" + n + ".png";
            var ti = AssetImporter.GetAtPath(r) as TextureImporter;
            if (ti == null) { Debug.LogWarning("GORILA búnker: falta " + r); return null; }
            if (ti.filterMode != FilterMode.Point || ti.mipmapEnabled)
            { ti.filterMode = FilterMode.Point; ti.mipmapEnabled = false; ti.SaveAndReimport(); }
            return AssetDatabase.LoadAssetAtPath<Texture2D>(r);
        }
        var pelo = Tex(nombre + "_pelo"); var pecho = Tex(nombre + "_pecho");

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

    /// Estilo de terror: cambia la textura de cada material del mapa por su versión sucia (Gorila/TexturasTerror),
    /// hecha a partir de la original con suciedad, humedad, óxido, moho y sangre seca. Las originales no se tocan.
    static void TexturasTerror()
    {
        int n = 0;
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { RAIZ + "/Materials" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (!m || !m.HasProperty("_BaseMap") || !m.GetTexture("_BaseMap")) continue;
            var t = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Gorila/TexturasTerror/" + m.GetTexture("_BaseMap").name + ".jpg");
            if (!t) continue;
            m.SetTexture("_BaseMap", t); if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", t);
            EditorUtility.SetDirty(m); n++;
        }
        int manchas = ManchasGrandes();
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA texturas de terror puestas: " + n + ", con manchas grandes encima: " + manchas);
    }

    /// Encima de paredes, suelos y techos va un dibujo de suciedad de 11 m (Detalle_pared / Detalle_suelo): como no mide
    /// lo mismo que la textura de debajo, las manchas dejan de repetirse cada 2 o 3 metros.
    static int ManchasGrandes()
    {
        const float METROS = 11f;
        Texture2D Tex(string n)
        {
            string r = "Assets/Gorila/TexturasTerror/" + n + ".jpg"; var ti = AssetImporter.GetAtPath(r) as TextureImporter;
            if (ti == null) return null;
            if (ti.sRGBTexture) { ti.sRGBTexture = false; ti.SaveAndReimport(); }      // 0,5 = no cambia nada
            return AssetDatabase.LoadAssetAtPath<Texture2D>(r);
        }
        var pared = Tex("Detalle_pared"); var suelo = Tex("Detalle_suelo"); if (!pared || !suelo) return 0;
        var datos = System.IO.File.ReadAllText(RAIZ + "/Data/materials.json"); int n = 0;
        string[] si = { "Wall", "Floor", "Ceiling", "Tiles", "Plates", "Concrete", "Brick", "Stone", "Plaster", "Cave", "Ground", "Base" };
        foreach (var g in AssetDatabase.FindAssets("t:Material", new[] { RAIZ + "/Materials" }))
        {
            var m = AssetDatabase.LoadAssetAtPath<Material>(AssetDatabase.GUIDToAssetPath(g));
            if (!m || !m.HasProperty("_DetailAlbedoMap") || !m.GetTexture("_BaseMap") || m.name.StartsWith("Pic") || !si.Any(m.name.Contains)) continue;
            var d = System.Text.RegularExpressions.Regex.Match(datos, "\"" + m.name + "\"\\s*:\\s*\\{[^}]*\"tile\"\\s*:\\s*([0-9.]+)[^}]*\\}");
            if (!d.Success || System.Text.RegularExpressions.Regex.IsMatch(d.Value, "\"uvmapped\"\\s*:\\s*1")) continue;
            float k = float.Parse(d.Groups[1].Value, System.Globalization.CultureInfo.InvariantCulture) / METROS;
            m.SetTexture("_DetailAlbedoMap", m.name.Contains("Floor") || m.name.Contains("Ground") || m.name.Contains("Plates") ? suelo : pared);
            m.SetTextureScale("_DetailAlbedoMap", Vector2.one * k); m.SetFloat("_DetailAlbedoMapScale", 1f);
            m.EnableKeyword("_DETAIL_MULX2"); EditorUtility.SetDirty(m); n++;
        }
        return n;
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
