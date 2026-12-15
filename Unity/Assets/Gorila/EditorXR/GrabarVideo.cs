// Graba un video corto del juego (batch mode, sin visor): entra al búnker y guarda cuadros JPG a 30 fps
// en Builds/Video/cuadros, con tomas de cine: el búnker, el monstruo patrullando, su boca de cerca,
// el monstruo asomándose desde una esquina y una persecución. Builds/Video/tomas.txt dice dónde empieza cada toma.
//   Unity.exe -batchmode -projectPath <proyecto> -executeMethod GrabarVideo.Grabar -logFile <log>
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEditor.XR.Management;
using UnityEngine;
using UnityEngine.AI;

public static class GrabarVideo
{
    const int FPS = 30, ANCHO = 1280, ALTO = 720;
    const BindingFlags PRIV = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;

    static string carpeta;
    static int cuadro, ultimoFrame = -1, errores;
    static int toma;                    // índice de la toma actual
    static float inicioToma;            // Time.time al empezar la toma
    static readonly List<string> tomas = new List<string>();
    static Camera cam; static RenderTexture rt; static Texture2D tex;
    static MonstruoIA mon; static NavMeshAgent agente; static Transform ojosJugador;
    static Vector3 camPos, camMira; static bool camLista;
    static int intentosAsomo; static bool asomado;

    public static void Grabar()
    {
        string ruta = MontarEscenaVR.Buscar(Partida.ESCENA_BUNKER, ".unity");
        if (ruta == null) { Debug.LogError("GORILA VIDEO: no hay EscenaBunker"); EditorApplication.Exit(1); return; }
        PonerXR(false);
        EditorSceneManager.OpenScene(ruta);
        carpeta = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Builds", "Video", "cuadros"));
        if (Directory.Exists(carpeta)) Directory.Delete(carpeta, true);
        Directory.CreateDirectory(carpeta);
        cuadro = 0; ultimoFrame = -1; puntoFijo = null; errores = 0; toma = -1; tomas.Clear(); camLista = false; intentosAsomo = 0; asomado = false;
        Application.logMessageReceived += (m, p, t) => { if (t == LogType.Exception || t == LogType.Error) { errores++; if (errores < 5) Debug.Log("GORILA VIDEO error: " + m); } };
        EditorApplication.update += Paso;
        EditorApplication.EnterPlaymode();
    }

    static void Paso()
    {
        if (!EditorApplication.isPlaying || Time.frameCount == ultimoFrame) return;
        ultimoFrame = Time.frameCount;
        if (cam == null && !Preparar()) return;

        try { Dirigir(); }
        catch (System.Exception e) { Debug.LogError("GORILA VIDEO fallo: " + e); Terminar(); return; }
        if (toma >= 0 && toma < 99) Capturar();
    }

    static bool Preparar()
    {
        if (Time.frameCount < 3 || MonstruoIA.Todos.Count == 0 || NivelBunker.Instancia == null) return false;
        Time.captureFramerate = FPS;                  // el juego avanza 1/30 s por cuadro, tarde lo que tarde en dibujarse
        mon = MonstruoIA.Todos[0];
        agente = mon.GetComponent<NavMeshAgent>();
        ojosJugador = NivelBunker.Instancia.jugador;
        if (Camera.main) mon.objetivo = Camera.main.transform;

        var go = new GameObject("Camara video");
        cam = go.AddComponent<Camera>();
        cam.fieldOfView = 70f; cam.nearClipPlane = 0.05f; cam.farClipPlane = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black;
        cam.stereoTargetEye = StereoTargetEyeMask.None;
        go.AddComponent<UnityEngine.Rendering.Universal.UniversalAdditionalCameraData>().renderPostProcessing = true;
        foreach (var c in Object.FindObjectsByType<Camera>()) if (c != cam) c.enabled = false;
        rt = new RenderTexture(ANCHO, ALTO, 24); cam.targetTexture = rt;
        tex = new Texture2D(ANCHO, ALTO, TextureFormat.RGB24, false);
        Empezar(0, "El búnker");
        return true;
    }

    static Vector3? puntoFijo;      // donde se dejó al jugador (su física no lo mueve durante las tomas)
    static Vector3 Ojos => (puntoFijo ?? ojosJugador.position) + Vector3.up * 1.55f;
    static float T => Time.time - inicioToma;

    static void Empezar(int n, string titulo)
    {
        toma = n; inicioToma = Time.time; camLista = false;
        tomas.Add(cuadro + "\t" + titulo);
        Debug.Log("GORILA VIDEO toma " + n + " (" + titulo + ") en el cuadro " + cuadro + ", monstruo " + mon.estado);
    }

    static void Dirigir()
    {
        Vector3 m = mon.transform.position, f = mon.transform.forward, der = mon.transform.right;
        switch (toma)
        {
            case 0:   // el búnker desde los ojos del jugador, girando despacio
            {
                float giro = Mathf.Lerp(-35f, 35f, Mathf.SmoothStep(0f, 1f, T / 6f));
                Poner(Ojos, Ojos + Quaternion.Euler(0f, giro, 0f) * Plano(ojosJugador.forward) * 5f - Vector3.up * 0.3f, true);
                if (T >= 6f) Empezar(1, "Patrulla a cuatro patas");
                break;
            }
            case 1:   // detrás y a un lado del monstruo mientras patrulla
                Poner(m - f * 4.2f + der * 2.2f + Vector3.up * 2.0f, m + f * 2f + Vector3.up * 0.9f, false);
                if (T >= 12f) Empezar(2, "La boca del pecho respira");
                break;
            case 2:   // de frente, cerca: ojos y boca
                Poner(m + f * 2.6f + der * 0.5f + Vector3.up * 1.7f, m + Vector3.up * 1.45f, false);
                if (T >= 7f) { EmpezarAsomo(); }
                break;
            case 3:   // el jugador lo ve asomarse por una esquina
            {
                int fase = (int)Campo("faseAsomo");
                Vector3 asomo = (Vector3)Campo("asomo");
                if (mon.estado != MonstruoIA.Estado.Asomarse && T < 2f && intentosAsomo < 6) { EmpezarAsomo(); break; }
                if (fase >= 1 && mon.estado == MonstruoIA.Estado.Asomarse) asomado = true;
                Vector3 mira = asomado ? m + Vector3.up * 1.4f : asomo + Vector3.up * 1.2f;
                Poner(Ojos, mira, false, 0.06f);
                bool fin = asomado && (fase >= 3 || mon.estado != MonstruoIA.Estado.Asomarse) || T > 40f;
                if (fin || (!asomado && T > 25f)) EmpezarPersecucion();
                break;
            }
            case 4:   // persecución: de lado, corriendo
                SeguirPersiguiendo();
                Poner(m + der * 3.5f - f * 1.5f + Vector3.up * 1.4f, m + f * 1.5f + Vector3.up * 0.9f, false);
                if ((agente.hasPath && agente.remainingDistance < 9f && T > 2f) || T > 12f) Empezar(5, "Te alcanza");
                break;
            case 5:   // y llega a ti
                SeguirPersiguiendo();
                Poner(Ojos, m + Vector3.up * 1.5f, false, 0.25f);
                if (Plano(m - ojosJugador.position).magnitude < 2.4f || T > 6f) { Debug.Log("GORILA VIDEO final"); Terminar(); }
                break;
        }
    }

    // la sala del inicio está cerrada y no tiene esquinas a 6-13 m: el jugador pasa a un sitio del laberinto
    // donde el monstruo sí encuentra esquina, y el monstruo empieza ya detrás de ella
    static void EmpezarAsomo()
    {
        intentosAsomo++;
        if (toma != 3) Empezar(3, "Se asoma desde una esquina");
        var buscar = typeof(MonstruoIA).GetMethod("BuscarEsquina", PRIV);
        var jug = NivelBunker.Instancia.jugador;
        for (int i = 0; i < 80; i++)
        {
            var p = NivelBunker.Instancia.PuntoAleatorio();
            jug.position = p;
            var rb = jug.GetComponent<Rigidbody>(); if (rb) { rb.isKinematic = true; rb.position = p; }
            puntoFijo = p;
            Physics.SyncTransforms();
            var args = new object[] { Vector3.zero, Vector3.zero };
            if (!(bool)buscar.Invoke(mon, args)) continue;
            Vector3 esc = (Vector3)args[0], aso = (Vector3)args[1];
            // que el jugador mire hacia la esquina
            jug.rotation = Quaternion.LookRotation(Plano(aso - p).normalized);
            agente.Warp(esc);
            typeof(MonstruoIA).GetField("escondite", PRIV).SetValue(mon, esc);
            typeof(MonstruoIA).GetField("asomo", PRIV).SetValue(mon, aso);
            typeof(MonstruoIA).GetField("faseAsomo", PRIV).SetValue(mon, 0);
            typeof(MonstruoIA).GetField("tAsomo", PRIV).SetValue(mon, 30f);
            mon.estado = MonstruoIA.Estado.Asomarse;
            agente.SetDestination(esc);
            Debug.Log("GORILA VIDEO esquina encontrada en el intento " + (i + 1) + ": jugador " + p.ToString("F1") + " escondite " + esc.ToString("F1") + " asomo " + aso.ToString("F1"));
            return;
        }
        Debug.Log("GORILA VIDEO sin esquina tras 80 sitios");
    }

    // lo pone a 20-30 m y lo manda directo a por el jugador
    static void EmpezarPersecucion()
    {
        Empezar(4, "Te persigue");
        Vector3 mejor = mon.transform.position; float mejorD = 0f, mejorFalla = 0f; Vector3 falla = mejor;
        Vector3 pie = puntoFijo ?? ojosJugador.position;
        if (NavMesh.SamplePosition(pie, out var hp, 3f, NavMesh.AllAreas)) pie = hp.position;
        for (int i = 0; i < 400; i++)
        {
            var p = NivelBunker.Instancia.PuntoAleatorio();
            var camino = new NavMeshPath();
            if (!NavMesh.CalculatePath(p, pie, NavMesh.AllAreas, camino) || camino.status != NavMeshPathStatus.PathComplete) continue;
            float largo = 0f; for (int k = 1; k < camino.corners.Length; k++) largo += Vector3.Distance(camino.corners[k - 1], camino.corners[k]);
            float recta = Plano(p - pie).magnitude;
            if (largo >= 20f && largo <= 34f && recta >= 14f) { mejor = p; mejorD = largo; break; }
            if (largo <= 40f && recta > mejorFalla) { mejorFalla = recta; falla = p; }   // si no, el más lejano en línea recta
        }
        if (mejorD == 0f && mejorFalla > 0f) { mejor = falla; mejorD = mejorFalla; }
        agente.Warp(mejor);
        typeof(MonstruoIA).GetMethod("EmpezarPersecucion", PRIV).Invoke(mon, null);
        Debug.Log("GORILA VIDEO persecución desde " + mejorD.ToString("F0") + " m");
    }

    // que no lo pierda de vista en la toma: siempre sabe dónde está el jugador
    static void SeguirPersiguiendo()
    {
        typeof(MonstruoIA).GetField("tiempoSinVer", PRIV).SetValue(mon, 0f);
        typeof(MonstruoIA).GetField("ultimaVista", PRIV).SetValue(mon, ojosJugador.position);
        if (mon.estado != MonstruoIA.Estado.Perseguir && mon.estado != MonstruoIA.Estado.Atacar)
            typeof(MonstruoIA).GetMethod("EmpezarPersecucion", PRIV).Invoke(mon, null);
    }

    static object Campo(string n) => typeof(MonstruoIA).GetField(n, PRIV).GetValue(mon);

    static void Poner(Vector3 pos, Vector3 mira, bool fijo, float suave = 0.12f)
    {
        // no atravesar paredes: si hay una entre el objetivo y la cámara, la cámara se acerca
        if (!fijo && Physics.Linecast(mira, pos, out var h, mon.capasParedes))
        {
            pos = h.point + (mira - pos).normalized * 0.3f;
            // demasiado cerca: se metería dentro del monstruo; mejor desde arriba
            if ((pos - mira).magnitude < 2.2f) pos = mira + Plano(pos - mira).normalized * 1.2f + Vector3.up * 2.4f;
        }
        if (!camLista) { camPos = pos; camMira = mira; camLista = true; }
        camPos = Vector3.Lerp(camPos, pos, fijo ? 1f : suave);
        camMira = Vector3.Lerp(camMira, mira, fijo ? 1f : suave * 1.5f);
        cam.transform.position = camPos;
        cam.transform.LookAt(camMira);
    }

    static Vector3 Plano(Vector3 v) { v.y = 0f; return v; }

    static void Capturar()
    {
        if (cuadro == 0) MezclaAudio.Iniciar();
        cam.Render();
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, ANCHO, ALTO), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        File.WriteAllBytes(Path.Combine(carpeta, cuadro.ToString("D5") + ".jpg"), tex.EncodeToJPG(92));
        MezclaAudio.Cuadro(cam.transform, FPS);
        cuadro++;
        if (cuadro > FPS * 75) { Debug.Log("GORILA VIDEO límite de duración"); Terminar(); }
    }

    static void Terminar()
    {
        toma = 99;
        EditorApplication.update -= Paso;
        File.WriteAllLines(Path.Combine(carpeta, "..", "tomas.txt"), tomas);
        MezclaAudio.Guardar(Path.Combine(carpeta, "..", "audio.wav"));
        Debug.Log("GORILA VIDEO listo: " + cuadro + " cuadros (" + (cuadro / (float)FPS).ToString("F1") + " s), errores=" + errores + ", asomado=" + asomado);
        Time.captureFramerate = 0;
        PonerXR(true);
        EditorApplication.Exit(0);
    }

    static void PonerXR(bool activo)
    {
        var x = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        if (x == null || x.InitManagerOnStart == activo) return;
        x.InitManagerOnStart = activo;
        EditorUtility.SetDirty(x);
        if (activo) AssetDatabase.SaveAssets();
    }
}
