// Solo para el video de avance: apunta cada sonido que suena (cuándo, dónde, volumen)
// y al final los mezcla en un archivo WAV estéreo, como los oiría la cámara.
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class RegistroAudio
{
    public static bool Activo;
    struct Ev { public float t; public string clip; public Vector3 pos; public float vol, tono, alcance; public bool d2; }
    struct Fot { public float t; public Vector3 pos, der; public float amb, pers; }
    static readonly List<Ev> eventos = new List<Ev>();
    static readonly List<Fot> fotos = new List<Fot>();
    static float t0;

    public static void Empezar() { Activo = true; eventos.Clear(); fotos.Clear(); t0 = Time.time; }

    public static void Evento(string clip, Vector3 pos, float vol, float tono, float alcance, bool d2)
    {
        if (!Activo) return;
        eventos.Add(new Ev { t = Time.time - t0, clip = clip, pos = pos, vol = vol, tono = tono, alcance = alcance, d2 = d2 });
    }

    public static void Fotograma(Transform oyente, float amb, float pers)
    {
        if (!Activo) return;
        fotos.Add(new Fot { t = Time.time - t0, pos = oyente.position, der = oyente.right, amb = amb, pers = pers });
    }

    public static void GuardarWav(string ruta, float duracion)
    {
        Activo = false;
        int hz = Sonidos.HZ, n = Mathf.CeilToInt(duracion * hz);
        var L = new float[n]; var Rr = new float[n];

        // música
        var amb = Sonidos.Datos.TryGetValue("Ambiente", out var a) ? a : null;
        var pers = Sonidos.Datos.TryGetValue("Persecucion", out var p) ? p : null;
        for (int i = 0; i < n; i++)
        {
            var f = FotoEn(i / (float)hz);
            float s = 0f;
            if (amb != null) s += amb[i % amb.Length] * f.amb;
            if (pers != null) s += pers[i % pers.Length] * f.pers;
            L[i] += s; Rr[i] += s;
        }

        // efectos
        foreach (var e in eventos)
        {
            if (!Sonidos.Datos.TryGetValue(e.clip, out var d)) continue;
            var f = FotoEn(e.t);
            float gl = e.vol, gr = e.vol;
            if (!e.d2)
            {
                Vector3 v = e.pos - f.pos;
                float dist = v.magnitude;
                if (dist > e.alcance) continue;
                float g = e.vol * Mathf.Min(1f, 2f / Mathf.Max(dist, 0.01f)) * Mathf.Clamp01((e.alcance - dist) / (e.alcance * 0.3f));
                float pan = dist > 0.01f ? Vector3.Dot(v / dist, f.der) : 0f;
                gl = g * Mathf.Sqrt(0.5f * (1f - pan * 0.8f)) * 1.41f;
                gr = g * Mathf.Sqrt(0.5f * (1f + pan * 0.8f)) * 1.41f;
            }
            int b = Mathf.RoundToInt(e.t * hz);
            int largo = Mathf.FloorToInt(d.Length / e.tono);
            for (int k = 0; k < largo && b + k < n; k++)
            {
                if (b + k < 0) continue;
                float x = d[Mathf.Min(d.Length - 1, (int)(k * e.tono))];
                L[b + k] += x * gl; Rr[b + k] += x * gr;
            }
        }

        using (var bw = new BinaryWriter(File.Create(ruta)))
        {
            int bytes = n * 4;
            bw.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); bw.Write(36 + bytes);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); bw.Write(16); bw.Write((short)1); bw.Write((short)2);
            bw.Write(hz); bw.Write(hz * 4); bw.Write((short)4); bw.Write((short)16);
            bw.Write(System.Text.Encoding.ASCII.GetBytes("data")); bw.Write(bytes);
            for (int i = 0; i < n; i++)
            {
                bw.Write((short)(System.Math.Tanh(L[i] * 0.9f) * 32000));
                bw.Write((short)(System.Math.Tanh(Rr[i] * 0.9f) * 32000));
            }
        }
    }

    static Fot FotoEn(float t)
    {
        if (fotos.Count == 0) return new Fot { der = Vector3.right };
        int lo = 0, hi = fotos.Count - 1;
        while (lo < hi) { int m = (lo + hi + 1) / 2; if (fotos[m].t <= t) lo = m; else hi = m - 1; }
        return fotos[lo];
    }
}
