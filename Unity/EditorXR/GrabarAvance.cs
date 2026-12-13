// Menú "Gorila VR > Grabar video de avance": monta un nivel de prueba (nivel -2), pone una cámara
// que recorre el laberinto como un jugador, y graba fotogramas + audio en Builds/Avance.
// Mientras graba se desactiva el arranque de VR en el PC (se vuelve a activar solo al terminar).
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;

public static class GrabarAvance
{
    const string FLAG = "Gorila_RestaurarXR";

    [MenuItem("Gorila VR/Grabar video de avance")]
    public static void Grabar()
    {
        var r = MontarNiveles.Preparar();
        if (r == null) return;

        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var gen = MontarNiveles.CrearGenerador(r);
        gen.nivelForzado = 2; gen.semilla = 4242; gen.modoAvance = true;
        var ap = gen.gameObject.AddComponent<GestorApagones>();
        ap.primerApagon = 7f; ap.duracionMin = 4.5f; ap.duracionMax = 4.5f;
        gen.gameObject.AddComponent<GestorMusica>();

        var go = new GameObject("Camara Avance");
        go.tag = "MainCamera";
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 74f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        go.AddComponent<AudioListener>();
        var cam2 = go.AddComponent<CaminanteAvance>();
        var rec = go.AddComponent<GrabadoraAvance>();
        rec.cam = cam;
        rec.carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Avance"));

        // manos de gorila delante de la cámara
        var manos = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(r.manosRuta));
        PrefabUtility.UnpackPrefabInstance(manos, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);
        cam2.manoIzquierda = MontarEscenaVR.BuscarHijo(manos.transform, "Mano_L");
        cam2.manoDerecha = MontarEscenaVR.BuscarHijo(manos.transform, "Mano_R");
        foreach (var m in new[] { cam2.manoIzquierda, cam2.manoDerecha })
            if (m) { m.SetParent(go.transform, false); foreach (var c in m.GetComponentsInChildren<Collider>()) Object.DestroyImmediate(c); }
        Object.DestroyImmediate(manos);

        DesactivarXR();
        string carpeta = r.carpeta + "/Avance";
        if (!AssetDatabase.IsValidFolder(carpeta)) AssetDatabase.CreateFolder(r.carpeta, "Avance");
        EditorSceneManager.SaveScene(escena, carpeta + "/Avance.unity");
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA AVANCE: empezando a grabar en " + rec.carpeta);
        EditorApplication.EnterPlaymode();
    }

    static void DesactivarXR()
    {
        var s = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (s != null && s.InitManagerOnStart)
        {
            s.InitManagerOnStart = false;
            EditorUtility.SetDirty(s);
            EditorPrefs.SetBool(FLAG, true);
        }
    }

    [InitializeOnLoadMethod]
    static void AlCargar()
    {
        EditorApplication.playModeStateChanged += e => { if (e == PlayModeStateChange.EnteredEditMode) RestaurarXR(); };
        if (!EditorApplication.isPlayingOrWillChangePlaymode) EditorApplication.delayCall += RestaurarXR;
    }

    public static void RestaurarXR()
    {
        if (!EditorPrefs.GetBool(FLAG, false) || EditorApplication.isPlayingOrWillChangePlaymode) return;
        var s = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (s != null) { s.InitManagerOnStart = true; EditorUtility.SetDirty(s); AssetDatabase.SaveAssets(); }
        EditorPrefs.SetBool(FLAG, false);
        Debug.Log("GORILA: VR del PC reactivado");
    }
}
