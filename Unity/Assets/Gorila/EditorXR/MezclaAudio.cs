// Mezcla el sonido del juego mientras GrabarVideo graba, cuadro a cuadro (1/30 s de juego cada vez),
// así el audio va igual que la imagen aunque Unity grabe más lento que en tiempo real.
// Oye desde la cámara del video: pasos, gruñidos, ambiente, música de persecución, zumbido de las luces...
using System.Collections.Generic;
using System.IO;
using UnityEngine;

public static class MezclaAudio
{
    const int HZ = 48000;
    class Voz { public AudioSource s; public float pos; public float tono; public float vol; public bool unaVez; }

    static readonly List<Voz> voces = new List<Voz>();
    static readonly Dictionary<AudioClip, float[]> muestras = new Dictionary<AudioClip, float[]>();
    static readonly List<float> izq = new List<float>(), der = new List<float>();
    static AudioSource[] bucles = new AudioSource[0];
    static int cuadros; static bool mudoAntes;

    public static void Iniciar()
    {
        voces.Clear(); izq.Clear(); der.Clear(); cuadros = 0; mudoAntes = Sonidos.Mudo;
        Sonidos.AlReproducir = s => {
            voces.RemoveAll(v => v.s == s);
            voces.Add(new Voz { s = s, pos = 0f, tono = s.pitch, vol = s.volume, unaVez = true });
        };
    }

    static float[] Muestras(AudioClip c)
    {
        if (muestras.TryGetValue(c, out var d)) return d;
        d = new float[c.samples * c.channels];
        c.GetData(d, 0);
        if (c.channels > 1)   // a mono
        {
            var m = new float[c.samples];
            for (int i = 0; i < c.samples; i++) { float a = 0f; for (int k = 0; k < c.channels; k++) a += d[i * c.channels + k]; m[i] = a / c.channels; }
            d = m;
        }
        return muestras[c] = d;
    }

    // ganancia y panorama (-1 izquierda, 1 derecha) de una fuente para un oyente
    static void Espacio(AudioSource s, Transform oyente, out float g, out float pan)
    {
        g = 1f; pan = 0f;
        if (s.spatialBlend <= 0f) return;
        Vector3 d = s.transform.position - oyente.position;
        float dist = Mathf.Min(d.magnitude, s.maxDistance), min = Mathf.Max(0.01f, s.minDistance), g3;
        if (s.rolloffMode == AudioRolloffMode.Linear) g3 = Mathf.Clamp01(1f - (dist - min) / Mathf.Max(0.01f, s.maxDistance - min));
        else g3 = Mathf.Min(1f, min / Mathf.Max(dist, min));
        float p3 = d.sqrMagnitude > 1e-4f ? Vector3.Dot(oyente.right, d.normalized) * 0.75f : 0f;
        g = Mathf.Lerp(1f, g3, s.spatialBlend); pan = p3 * s.spatialBlend;
    }

    /// Un cuadro de video: mezcla 1/30 s.
    public static void Cuadro(Transform oyente, int fps)
    {
        if (cuadros % fps == 0)   // las fuentes en bucle (ambiente, persecución, zumbidos) se buscan cada segundo
        {
            var l = new List<AudioSource>();
            foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) if (s.loop) l.Add(s);
            bucles = l.ToArray();
            foreach (var s in bucles) if (!voces.Exists(v => v.s == s)) voces.Add(new Voz { s = s, unaVez = false });
            voces.RemoveAll(v => v.s == null);
        }
        if (Sonidos.Mudo && !mudoAntes) voces.RemoveAll(v => v.unaVez);   // pantalla negra: todo se corta en seco
        mudoAntes = Sonidos.Mudo;

        int n = HZ / fps, ini = izq.Count;
        for (int i = 0; i < n; i++) { izq.Add(0f); der.Add(0f); }
        float maestro = AudioListener.volume;
        for (int vi = voces.Count - 1; vi >= 0; vi--)
        {
            var v = voces[vi]; var s = v.s;
            if (s == null || s.clip == null) { voces.RemoveAt(vi); continue; }
            // los bucles se crean ya sonando y solo se paran con la pantalla negra (en batch mode isPlaying no es fiable)
            bool suena = v.unaVez || (s.enabled && s.gameObject.activeInHierarchy && !Sonidos.Mudo);
            if (!suena || s.mute) continue;
            var d = Muestras(s.clip);
            if (d.Length < 2) continue;
            float vol = (v.unaVez ? v.vol : s.volume) * maestro, tono = v.unaVez ? v.tono : s.pitch;
            if (vol <= 0f) { if (!v.unaVez) v.pos += n * tono * s.clip.frequency / HZ; continue; }
            Espacio(s, oyente, out float g, out float pan);
            float gl = vol * g * Mathf.Sqrt(0.5f * (1f - pan)) * 1.41f, gr = vol * g * Mathf.Sqrt(0.5f * (1f + pan)) * 1.41f;
            float paso = tono * s.clip.frequency / HZ, p = v.pos;
            for (int i = 0; i < n; i++, p += paso)
            {
                int k = (int)p;
                if (k >= d.Length - 1)
                {
                    if (v.unaVez) break;
                    p %= (d.Length - 1); k = (int)p;
                }
                float f = p - k, x = d[k] + (d[k + 1] - d[k]) * f;
                izq[ini + i] += x * gl; der[ini + i] += x * gr;
            }
            v.pos = p;
            if (v.unaVez && v.pos >= d.Length - 1) voces.RemoveAt(vi);
        }
        cuadros++;
    }

    /// Guarda un WAV estéreo de 16 bits (con un limitador suave para que no sature).
    public static void Guardar(string ruta)
    {
        Sonidos.AlReproducir = null;
        int n = izq.Count;
        float pico = 1e-6f;
        for (int i = 0; i < n; i++) pico = Mathf.Max(pico, Mathf.Abs(izq[i]), Mathf.Abs(der[i]));
        using (var w = new BinaryWriter(File.Create(ruta)))
        {
            int datos = n * 4;
            w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write(36 + datos);
            w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)2);
            w.Write(HZ); w.Write(HZ * 4); w.Write((short)4); w.Write((short)16);
            w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write(datos);
            for (int i = 0; i < n; i++)
            {
                w.Write((short)(Limitar(izq[i]) * 32000f));
                w.Write((short)(Limitar(der[i]) * 32000f));
            }
        }
        Debug.Log("GORILA VIDEO audio: " + (n / (float)HZ).ToString("F1") + " s, pico " + pico.ToString("F2") + " -> " + ruta);
    }

    static float Limitar(float x) => x > 0.8f || x < -0.8f ? Mathf.Sign(x) * (0.8f + 0.2f * (float)System.Math.Tanh((Mathf.Abs(x) - 0.8f) / 0.2f)) : x;
}
