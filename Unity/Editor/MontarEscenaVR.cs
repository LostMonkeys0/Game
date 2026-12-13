// Menu "Gorila VR > Montar escena VR": deja todo listo para jugar con las Meta Quest.
//  1. Ajusta la importacion de los FBX (colisiones del mapa, animaciones con nombre y en bucle).
//  2. Crea el Animator del monstruo con sus 7 animaciones.
//  3. Crea la escena EscenaVR: mapa, luz, NavMesh, jugador VR (XR Origin + manos de gorila +
//     movimiento con los brazos) y el monstruo con su IA, cada uno en su punto de aparicion.
//
// Antes: instala los paquetes "XR Interaction Toolkit" (con el sample "Starter Assets")
// y "AI Navigation" desde Window > Package Manager.
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
#if GORILA_NAV
using Unity.AI.Navigation;
#endif

public static class MontarEscenaVR
{
    public const int CAPA_JUGADOR = 2;   // "Ignore Raycast": el cuerpo del jugador no cuenta como suelo para las manos

    static readonly string[] LOOPS = { "Idle", "Caminar", "Correr" };

    [MenuItem("Gorila VR/Montar escena VR")]
    public static void Montar()
    {
        string mapaRuta = Buscar("Mapa_Bunker", ".fbx");
        string monstruoRuta = Buscar("Monstruo", ".fbx");
        string manosRuta = Buscar("Manos_VR", ".fbx");
        if (mapaRuta == null || monstruoRuta == null || manosRuta == null)
        {
            Aviso("No encuentro Mapa_Bunker.fbx, Monstruo.fbx o Manos_VR.fbx.\nArrastra la carpeta 'Unity' del proyecto dentro de Assets.");
            return;
        }
        string carpeta = System.IO.Path.GetDirectoryName(mapaRuta).Replace('\\', '/');

        GameObject xrPrefab = BuscarXROrigin();
        if (xrPrefab == null)
        {
            Aviso("No encuentro el prefab 'XR Origin (XR Rig)'.\n\nInstala XR Interaction Toolkit en Window > Package Manager " +
                  "y en su pestana Samples importa 'Starter Assets'.");
            return;
        }

        // ---------- 1. importacion
        AjustarModelo(mapaRuta, colisiones: true, animado: false);
        AjustarModelo(manosRuta, colisiones: false, animado: false);
        AjustarModelo(monstruoRuta, colisiones: false, animado: true);

        // ---------- 2. animator del monstruo
        var ctrl = CrearAnimator(monstruoRuta, carpeta);

        // ---------- 3. escena
        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        var mapa = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(mapaRuta));
        mapa.name = "Mapa";
        foreach (var t in mapa.GetComponentsInChildren<Transform>(true)) t.gameObject.isStatic = true;
        Transform spawnJugador = BuscarHijo(mapa.transform, "Spawn_Jugador");
        Transform spawnMonstruo = BuscarHijo(mapa.transform, "Spawn_Monstruo");

        // luz: ambiente suave (el laberinto tiene techo) + paneles de luz que ya brillan
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.55f, 0.57f, 0.55f);
        var sol = new GameObject("Luz").AddComponent<Light>();
        sol.type = LightType.Directional; sol.intensity = 0.35f; sol.shadows = LightShadows.None;
        sol.transform.rotation = Quaternion.Euler(55f, -30f, 0f);

        // NavMesh para que el monstruo encuentre el camino
#if GORILA_NAV
        var superficie = mapa.AddComponent<NavMeshSurface>();
        superficie.collectObjects = CollectObjects.Children;
        superficie.BuildNavMesh();
#else
        Debug.LogWarning("Gorila VR: instala el paquete 'AI Navigation' y vuelve a pulsar Montar escena VR para que el monstruo pueda perseguirte.");
#endif

        // ---------- jugador VR
        var rig = CrearJugador(xrPrefab, manosRuta, spawnJugador ? spawnJugador.position : Vector3.zero, out var izq, out var der);

        // ---------- monstruo
        var monstruo = new GameObject("Monstruo");
        if (spawnMonstruo) monstruo.transform.position = spawnMonstruo.position;
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(monstruoRuta));
        modelo.transform.SetParent(monstruo.transform, false);
        var animator = modelo.GetComponent<Animator>();
        if (animator == null) animator = modelo.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl; animator.applyRootMotion = false;
        var agente = monstruo.AddComponent<NavMeshAgent>();
        agente.radius = 0.5f; agente.height = 2.2f; agente.angularSpeed = 400f; agente.acceleration = 14f; agente.stoppingDistance = 0.5f;
        var ia = monstruo.AddComponent<MonstruoIA>();
        ia.animator = animator;

        // ---------- guardar
        string escenaRuta = carpeta + "/EscenaVR.unity";
        EditorSceneManager.SaveScene(escena, escenaRuta);
        AgregarEscena(escenaRuta, false);
        AssetDatabase.SaveAssets();
        Selection.activeGameObject = rig;

        string faltan = "";
        if (!spawnJugador || !spawnMonstruo) faltan += "\n- No encontre los puntos Spawn_Jugador / Spawn_Monstruo en el mapa.";
        if (izq == null || der == null) faltan += "\n- No encontre los mandos izquierdo/derecho dentro del XR Origin.";
#if !GORILA_NAV
        faltan += "\n- Falta el paquete 'AI Navigation': el monstruo no podra moverse.";
#endif
        Aviso("Escena creada: " + escenaRuta + (faltan.Length > 0 ? "\n\nRevisa:" + faltan : "\n\nConecta las Quest y pulsa Play."));
    }

    /// Añade la escena a Build Settings (primera = la que arranca el juego).
    public static void AgregarEscena(string ruta, bool primera)
    {
        var lista = EditorBuildSettings.scenes.Where(s => s.path != ruta).ToList();
        var nueva = new EditorBuildSettingsScene(ruta, true);
        if (primera) lista.Insert(0, nueva); else lista.Add(nueva);
        EditorBuildSettings.scenes = lista.ToArray();
    }

    public static AnimatorController CrearAnimator(string monstruoRuta, string carpeta)
    {
        string ctrlRuta = carpeta + "/Monstruo.controller";
        AssetDatabase.DeleteAsset(ctrlRuta);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlRuta);
        var maquina = ctrl.layers[0].stateMachine;
        foreach (var clip in AssetDatabase.LoadAllAssetsAtPath(monstruoRuta).OfType<AnimationClip>()
                     .Where(c => !c.name.StartsWith("__preview__")))
        {
            var estado = maquina.AddState(clip.name);
            estado.motion = clip;
            if (clip.name == "Idle") maquina.defaultState = estado;
        }
        return ctrl;
    }

    /// Jugador VR: XR Origin sin locomoción de serie + cuerpo físico + movimiento con los brazos + manos de gorila.
    public static GameObject CrearJugador(GameObject xrPrefab, string manosRuta, Vector3 posicion, out Transform izq, out Transform der)
    {
        var rig = (GameObject)PrefabUtility.InstantiatePrefab(xrPrefab);
        PrefabUtility.UnpackPrefabInstance(rig, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        rig.name = "Jugador VR";
        rig.transform.SetPositionAndRotation(posicion, Quaternion.identity);
        // quitar la locomocion de serie (joystick/teletransporte): aqui te mueves con los brazos
        foreach (var cc in rig.GetComponentsInChildren<CharacterController>(true)) cc.enabled = false;
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            if (t != rig.transform && t.name.Contains("Locomotion")) t.gameObject.SetActive(false);

        foreach (var t in rig.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = CAPA_JUGADOR;   // ni el cuerpo ni los mandos cuentan como suelo
        var cuerpo = rig.AddComponent<Rigidbody>(); cuerpo.mass = 1f;
        var col = rig.AddComponent<SphereCollider>(); col.radius = 0.25f; col.center = new Vector3(0f, 0.25f, 0f);

        Camera cam = rig.GetComponentInChildren<Camera>(true);
        if (cam) { cam.nearClipPlane = 0.05f; cam.tag = "MainCamera"; }
        izq = BuscarMando(rig.transform, "Left"); der = BuscarMando(rig.transform, "Right");

        var mov = rig.AddComponent<MovimientoBrazosVR>();
        mov.cabeza = cam ? cam.transform : null;
        mov.mandoIzquierdo = izq; mov.mandoDerecho = der;
        mov.capasSuelo = ~(1 << CAPA_JUGADOR);

        // manos de gorila en los mandos
        var manos = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(manosRuta));
        PrefabUtility.UnpackPrefabInstance(manos, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        PonerMano(BuscarHijo(manos.transform, "Mano_L"), izq);
        PonerMano(BuscarHijo(manos.transform, "Mano_R"), der);
        Object.DestroyImmediate(manos);

        return rig;
    }

    // ------------------------------------------------------------------ ayudas
    public static void AjustarModelo(string ruta, bool colisiones, bool animado)
    {
        var imp = (ModelImporter)AssetImporter.GetAtPath(ruta);
        imp.addCollider = colisiones;
        if (animado)
        {
            imp.animationType = ModelImporterAnimationType.Generic;
            imp.importAnimation = true;
            imp.SaveAndReimport();   // para que Unity lea los clips
            var clips = imp.defaultClipAnimations;
            foreach (var c in clips)
            {
                c.name = c.name.Split('|').Last();          // "Monstruo|Correr" -> "Correr"
                c.loopTime = LOOPS.Contains(c.name);
            }
            imp.clipAnimations = clips;
        }
        else
        {
            imp.animationType = ModelImporterAnimationType.None;
            imp.importAnimation = false;
        }
        imp.SaveAndReimport();
    }

    static void PonerMano(Transform mano, Transform mando)
    {
        if (mano == null || mando == null) return;
        mano.SetParent(mando, false);
        mano.localPosition = Vector3.zero;
        mano.localRotation = Quaternion.Euler(-90f, 0f, 0f);   // dedos hacia delante, antebrazo hacia ti
        foreach (var c in mano.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c);
    }

    public static string Buscar(string nombre, string extension)
    {
        return AssetDatabase.FindAssets(nombre)
            .Select(AssetDatabase.GUIDToAssetPath)
            .FirstOrDefault(p => System.IO.Path.GetFileName(p) == nombre + extension);
    }

    public static GameObject BuscarXROrigin()
    {
        var rutas = AssetDatabase.FindAssets("XR Origin t:Prefab").Select(AssetDatabase.GUIDToAssetPath).ToList();
        string ruta = rutas.FirstOrDefault(p => p.EndsWith("XR Origin (XR Rig).prefab"))
                      ?? rutas.FirstOrDefault(p => p.Contains("XR Origin") && !p.Contains("Device Simulator"));
        return ruta == null ? null : AssetDatabase.LoadAssetAtPath<GameObject>(ruta);
    }

    public static Transform BuscarHijo(Transform raiz, string nombre)
    {
        return raiz.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == nombre);
    }

    static Transform BuscarMando(Transform raiz, string lado)
    {
        var todos = raiz.GetComponentsInChildren<Transform>(true);
        return todos.FirstOrDefault(t => t.name.Contains(lado) && t.name.Contains("Controller") && !t.name.Contains("Stabilized"))
            ?? todos.FirstOrDefault(t => t.name.Contains(lado) && t.name.Contains("Hand"));
    }

    public static void Aviso(string texto) => EditorUtility.DisplayDialog("Gorila VR", texto, "OK");
}
