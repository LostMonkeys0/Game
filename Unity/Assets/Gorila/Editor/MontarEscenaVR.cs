// Ayudas para montar el juego VR: jugador XR con manos de gorila y movimiento con los brazos,
// importación de los FBX (animaciones con nombre y en bucle) y el Animator del monstruo.
// La escena del juego la crea MontarBunker ("Gorila VR > Montar nivel búnker").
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

    public static void AgregarEscena(string ruta, bool primera)
    {
        var lista = EditorBuildSettings.scenes.Where(s => s.path != ruta).ToList();
        var nueva = new EditorBuildSettingsScene(ruta, true);
        if (primera) lista.Insert(0, nueva); else lista.Add(nueva);
        EditorBuildSettings.scenes = lista.ToArray();
    }

    public static AnimatorController CrearAnimator(string monstruoRuta, string carpeta, string nombre = "Monstruo")
    {
        string ctrlRuta = carpeta + "/" + nombre + ".controller";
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

        // fuera los punteros de serie (rayo rojo, teletransporte, toque): aquí te mueves con los brazos
        int quitados = 0;
        foreach (var t in rig.GetComponentsInChildren<Transform>(true))
            if (t && t.gameObject.activeSelf && (t.name.Contains("Interactor") || t.name.Contains("Teleport") || t.name == "LineVisual" || t.name == "NearFar" || t.name.StartsWith("Poke")
                || t.name.EndsWith("Controller Visual") || t.name == "UniversalController" || t.name == "XRController"))   // y el modelo del mando: solo se ven las manos de gorila
            { t.gameObject.SetActive(false); quitados++; }
        foreach (var l in rig.GetComponentsInChildren<LineRenderer>(true)) l.enabled = false;
        Debug.Log("GORILA punteros de los mandos quitados: " + quitados);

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
        mano.localRotation = Quaternion.Euler(0f, 180f, 0f);   // en la malla los dedos miran a -Z: dedos hacia delante, antebrazo hacia ti
        mano.localScale = Vector3.one * 0.6f;                  // tamaño de una mano de verdad (a escala 1 tapan la vista)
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
