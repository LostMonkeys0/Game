// Solo para el video de avance: guarda cada fotograma de la cámara como imagen (30 por segundo)
// y al terminar mezcla el audio en un WAV. Luego se juntan en un video.
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;

public class GrabadoraAvance : MonoBehaviour
{
    public Camera cam;
    public int ancho = 1280, alto = 720, fps = 30;
    public float duracionMax = 50f;
    public string carpeta;

    static GrabadoraAvance inst;
    RenderTexture rt;
    Texture2D tex;
    int fotograma;
    float fin = -1f;
    bool terminado;

    void Awake()
    {
        inst = this;
        Partida.EnAvance = true;
        Time.captureFramerate = fps;
        Directory.CreateDirectory(carpeta);
        foreach (var f in Directory.GetFiles(carpeta, "f_*.jpg")) File.Delete(f);
        rt = new RenderTexture(ancho, alto, 24, RenderTextureFormat.ARGB32);
        rt.antiAliasing = 4;
        tex = new Texture2D(ancho, alto, TextureFormat.RGB24, false);
        // la cámara sigue activa (Camera.main la necesita: los monstruos y el texto la buscan)
        cam.aspect = ancho / (float)alto;
        RegistroAudio.Empezar();
    }

    public static void Terminar(float tras)
    {
        if (inst && inst.fin < 0f) inst.fin = Time.time + tras;
    }

    void LateUpdate()
    {
        if (terminado) return;
        Canvas.ForceUpdateCanvases();
        var req = new RenderPipeline.StandardRequest { destination = rt };
        if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
        else { cam.targetTexture = rt; cam.Render(); cam.targetTexture = null; }

        var antes = RenderTexture.active;
        RenderTexture.active = rt;
        tex.ReadPixels(new Rect(0, 0, ancho, alto), 0, 0);
        tex.Apply(false);
        RenderTexture.active = antes;
        File.WriteAllBytes(Path.Combine(carpeta, $"f_{fotograma:D5}.jpg"), tex.EncodeToJPG(92));
        fotograma++;

        var m = GestorMusica.Inst;
        RegistroAudio.Fotograma(cam.transform, m ? m.VolAmb : 0f, m ? m.VolPers : 0f);

        if (fotograma % 90 == 0)
        {
            string s = "";
            foreach (var mo in MonstruoIA.Todos) if (mo) s += $" {mo.tipo}:{mo.estado}@{Vector3.Distance(mo.transform.position, cam.transform.position):F0}m";
            Debug.Log($"GORILA AVANCE fotograma {fotograma}{s}");
        }
        if (Time.time >= duracionMax || (fin > 0f && Time.time >= fin)) Acabar();
    }

    void Acabar()
    {
        terminado = true;
        RegistroAudio.GuardarWav(Path.Combine(carpeta, "audio.wav"), fotograma / (float)fps);
        File.WriteAllText(Path.Combine(carpeta, "listo.txt"), fotograma.ToString());
        Debug.Log($"GORILA AVANCE listo: {fotograma} fotogramas");
#if UNITY_EDITOR
        if (Application.isBatchMode) UnityEditor.EditorApplication.Exit(0);
        else UnityEditor.EditorApplication.isPlaying = false;
#endif
    }
}
