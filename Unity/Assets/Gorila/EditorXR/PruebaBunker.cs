// Prueba automática del nivel búnker (para batch mode): abre EscenaBunker, le da Play sin VR,
// espera unos segundos, escribe en el log qué se creó (jugador, luces, monstruos, salida, errores)
// y guarda fotos desde el inicio, el laberinto, un monstruo y la salida en Builds/PruebaBunker.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;

public static class PruebaBunker
{
    static int frames, errores;
    static string ultimoEstado = "";
    static bool vioAsomarse;
    static float tAsomo;
    static string carpeta;

    public static void Probar()
    {
        string ruta = MontarEscenaVR.Buscar(Partida.ESCENA_BUNKER, ".unity");
        if (ruta == null) { Debug.LogError("GORILA PRUEBA: no hay EscenaBunker"); EditorApplication.Exit(1); return; }
        PonerXR(false);     // sin visor: se juega con la cámara normal
        EditorSceneManager.OpenScene(ruta);
        carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "PruebaBunker"));
        Directory.CreateDirectory(carpeta);
        frames = 0; errores = 0; ultimoEstado = ""; vioAsomarse = false; tAsomo = 0f;
        Application.logMessageReceived += (msg, pila, tipo) =>
        {
            if (tipo == LogType.Exception || tipo == LogType.Error) { errores++; }
        };
        EditorApplication.update += Paso;
        EditorApplication.EnterPlaymode();
    }

    static void Paso()
    {
        if (!EditorApplication.isPlaying) return;
        frames++;
        foreach (var m in MonstruoIA.Todos)
            if (m && m.estado.ToString() != ultimoEstado)
            {
                ultimoEstado = m.estado.ToString();
                Debug.Log("GORILA PRUEBA t=" + Time.time.ToString("F1") + " monstruo " + ultimoEstado + " en " + m.transform.position.ToString("F1"));
                if (m.estado == MonstruoIA.Estado.Asomarse) vioAsomarse = true;
            }
        if (Time.time < 70f && !(vioAsomarse && Time.time > tAsomo + 12f)) { if (vioAsomarse && tAsomo == 0f) tAsomo = Time.time; return; }
        EditorApplication.update -= Paso;
        try { Revisar(); }
        catch (System.Exception e) { Debug.LogError("GORILA PRUEBA fallo: " + e); }
        PonerXR(true);
        EditorApplication.Exit(0);
    }

    static void Revisar()
    {
        var nivel = NivelBunker.Instancia;
        var jug = nivel ? nivel.jugador : null;
        var salida = GameObject.Find("SALIDA");
        var luces = Object.FindObjectsByType<LuzParpadeante>();
        int rotas = 0, muertas = 0;
        foreach (var l in luces) { if (l.rota) rotas++; if (l.muerta) muertas++; }
        Debug.Log("GORILA PRUEBA nivel=" + (nivel ? nivel.Nivel.ToString() : "NULL")
                  + " jugador=" + (jug ? jug.position.ToString("F1") : "NULL")
                  + " salida=" + (salida ? salida.transform.position.ToString("F1") : "NULL")
                  + " luces=" + luces.Length + " rotas=" + rotas + " muertas=" + muertas
                  + " monstruos=" + MonstruoIA.Todos.Count + " errores=" + errores);
        foreach (var m in MonstruoIA.Todos)
            if (m) Debug.Log("GORILA PRUEBA monstruo " + m.name + " en " + m.transform.position.ToString("F1") + " estado=" + m.estado
                             + " navmesh=" + (m.GetComponent<UnityEngine.AI.NavMeshAgent>()?.isOnNavMesh ?? false));
        foreach (var m in MonstruoIA.Todos)
            foreach (var r in m.GetComponentsInChildren<SkinnedMeshRenderer>())
                if (r.sharedMesh && r.sharedMesh.blendShapeCount > 0)
                    Debug.Log("GORILA PRUEBA boca " + r.name + " abrir=" + r.GetBlendShapeWeight(0).ToString("F0"));

        var go = new GameObject("Camara prueba");
        var cam = go.AddComponent<Camera>();
        cam.fieldOfView = 75f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 60f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        var datos = go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>();
        datos.renderPostProcessing = true;
        foreach (var c in Object.FindObjectsByType<Camera>()) if (c != cam) c.enabled = false;

        var tomas = new List<(string, Vector3, Vector3)>();
        if (jug) tomas.Add(("1_inicio", jug.position + Vector3.up * 1.2f, jug.position + Vector3.up * 1.1f + jug.forward * 5f));
        if (salida)
        {
            var p = salida.transform.position;
            Vector3 desde = p + new Vector3(2.5f, 1.4f, 2.5f);
            if (UnityEngine.AI.NavMesh.SamplePosition(p + new Vector3(3f, 0f, 0f), out var h, 3f, UnityEngine.AI.NavMesh.AllAreas)) desde = h.position + Vector3.up * 1.3f;
            tomas.Add(("4_salida", desde, p + Vector3.up * 0.8f));
        }
        var mon = MonstruoIA.Todos.Count > 0 ? MonstruoIA.Todos[0] : null;
        if (mon)
        {
            var p = mon.transform.position;
            tomas.Add(("3_monstruo", p + mon.transform.forward * 3f + Vector3.up * 1.4f, p + Vector3.up * 1f));
            if (mon.objetivo) tomas.Add(("5_desde_jugador", mon.objetivo.position, p + Vector3.up * 1.5f));
        }
        if (nivel)
            for (int i = 0; i < 2; i++)
            {
                var p = nivel.PuntoAleatorio();
                tomas.Add(("2_mapa" + i, p + Vector3.up * 1.2f, p + Vector3.up * 1.1f + Quaternion.Euler(0f, i * 137f, 0f) * Vector3.forward * 5f));
            }

        var rt = new RenderTexture(1280, 720, 24);
        cam.targetTexture = rt;
        var tex = new Texture2D(1280, 720, TextureFormat.RGB24, false);
        foreach (var (nombre, desde, mira) in tomas)
        {
            go.transform.position = desde;
            go.transform.LookAt(mira);
            cam.Render();
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, 1280, 720), 0, 0);
            tex.Apply();
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), tex.EncodeToPNG());
        }
        RenderTexture.active = null;
        Debug.Log("GORILA PRUEBA fotos en " + carpeta);
    }

    static void PonerXR(bool activo)
    {
        var x = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (x == null || x.InitManagerOnStart == activo) return;
        x.InitManagerOnStart = activo;
        EditorUtility.SetDirty(x);
        if (activo) AssetDatabase.SaveAssets();   // al apagar no se guarda: guardar a mitad del Play recarga los scripts
    }
}
