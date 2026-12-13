// Todos los sonidos del juego, creados por código (sin archivos): rugidos, gritos, gruñidos,
// pasos, zumbido de luces, chispas, apagón, latido, goteo, música de ambiente y de persecución.
// Si más adelante pones archivos de audio reales, se pueden asignar en vez de estos.
using System.Collections.Generic;
using UnityEngine;

public static class Sonidos
{
    public const int HZ = 22050;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    /// Muestras de cada sonido (las usa la grabadora del video para mezclar el audio).
    public static readonly Dictionary<string, float[]> Datos = new Dictionary<string, float[]>();

    public static AudioClip Rugido => Obtener("Rugido", GenRugido, 0.95f);
    public static AudioClip Grito => Obtener("Grito", GenGrito, 0.9f);
    public static AudioClip Grunido => Obtener("Grunido", GenGrunido, 0.8f);
    public static AudioClip Paso => Obtener("Paso", GenPaso, 0.9f);
    public static AudioClip Zumbido => Obtener("Zumbido", GenZumbido, 0.5f);
    public static AudioClip Chispa => Obtener("Chispa", GenChispa, 0.7f);
    public static AudioClip Apagon => Obtener("Apagon", GenApagon, 0.9f);
    public static AudioClip Encendido => Obtener("Encendido", GenEncendido, 0.8f);
    public static AudioClip Latido => Obtener("Latido", GenLatido, 0.9f);
    public static AudioClip Goteo => Obtener("Goteo", GenGoteo, 0.6f);
    public static AudioClip Golpe => Obtener("Golpe", GenGolpe, 0.8f);
    public static AudioClip Ambiente => Obtener("Ambiente", GenAmbiente, 0.7f);
    public static AudioClip Persecucion => Obtener("Persecucion", GenPersecucion, 0.85f);

    static AudioClip Obtener(string nombre, System.Func<float[]> generar, float pico)
    {
        if (clips.TryGetValue(nombre, out var c) && c != null) return c;
        if (!Datos.TryGetValue(nombre, out var d))
        {
            d = generar();
            float max = 1e-6f;
            foreach (var s in d) max = Mathf.Max(max, Mathf.Abs(s));
            for (int i = 0; i < d.Length; i++) d[i] *= pico / max;
            Datos[nombre] = d;
        }
        c = AudioClip.Create(nombre, d.Length, 1, HZ, false);
        c.SetData(d, 0);
        clips[nombre] = c;
        return c;
    }

    // ------------------------------------------------------------------ reproducir
    static AudioSource[] pool;
    static int indice;

    public static void Reproducir(AudioClip clip, Vector3 pos, float volumen = 1f, float tono = 1f, float alcance = 30f)
    {
        if (clip == null) return;
        RegistroAudio.Evento(clip.name, pos, volumen, tono, alcance, false);
        var s = Fuente();
        s.transform.position = pos;
        s.spatialBlend = 1f; s.maxDistance = alcance;
        s.clip = clip; s.volume = volumen; s.pitch = tono;
        s.Play();
    }

    public static void Reproducir2D(AudioClip clip, float volumen = 1f, float tono = 1f)
    {
        if (clip == null) return;
        RegistroAudio.Evento(clip.name, Vector3.zero, volumen, tono, 0f, true);
        var s = Fuente();
        s.spatialBlend = 0f;
        s.clip = clip; s.volume = volumen; s.pitch = tono;
        s.Play();
    }

    static AudioSource Fuente()
    {
        if (pool == null || pool[0] == null)
        {
            var raiz = new GameObject("Sonidos");
            Object.DontDestroyOnLoad(raiz);
            pool = new AudioSource[24];
            for (int i = 0; i < pool.Length; i++)
            {
                var s = new GameObject("Fuente").AddComponent<AudioSource>();
                s.transform.SetParent(raiz.transform);
                s.playOnAwake = false; s.dopplerLevel = 0f;
                s.rolloffMode = AudioRolloffMode.Logarithmic; s.minDistance = 2f;
                pool[i] = s;
            }
        }
        var f = pool[indice];
        indice = (indice + 1) % pool.Length;
        return f;
    }

    // ------------------------------------------------------------------ síntesis
    static float R(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
    static float Coef(float fc) => 1f - Mathf.Exp(-2f * Mathf.PI * fc / HZ);
    static float[] Nuevo(float seg) => new float[Mathf.CeilToInt(seg * HZ)];
    static float Sierra(float fase) => 2f * (fase - Mathf.Floor(fase)) - 1f;
    static float Env(float t, float ataque, float dur, float soltar)
    {
        if (t < ataque) return t / ataque;
        if (t > dur - soltar) return Mathf.Clamp01((dur - t) / soltar);
        return 1f;
    }

    class PasaBanda
    {
        float a0, a1, a2, b1, b2, x1, x2, y1, y2;
        public PasaBanda(float f, float q)
        {
            float w = 2f * Mathf.PI * f / HZ, al = Mathf.Sin(w) / (2f * q), n = 1f + al;
            a0 = al / n; a1 = 0f; a2 = -al / n; b1 = -2f * Mathf.Cos(w) / n; b2 = (1f - al) / n;
        }
        public float P(float x)
        {
            float y = a0 * x + a1 * x1 + a2 * x2 - b1 * y1 - b2 * y2;
            x2 = x1; x1 = x; y2 = y1; y1 = y; return y;
        }
    }

    static float[] GenRugido()
    {
        float dur = 2.4f; var d = Nuevo(dur); var r = new System.Random(11);
        var f1 = new PasaBanda(420f, 1.5f); var f2 = new PasaBanda(1100f, 2.5f);
        float fase = 0f, lp = 0f, jit = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            jit += 0.002f * (R(r) - jit);
            float f0 = 62f + 48f * Mathf.Sin(Mathf.PI * Mathf.Min(t / 1.6f, 1f)) + 7f * Mathf.Sin(2f * Mathf.PI * 6.5f * t) + 300f * jit;
            fase += f0 / HZ;
            float am = 0.65f + 0.35f * Mathf.Sin(2f * Mathf.PI * 29f * t + 3f * Mathf.Sin(2f * Mathf.PI * 2.3f * t));
            lp += Coef(380f) * (R(r) - lp);
            float x = Sierra(fase) * am + lp * 3f;
            float y = f1.P(x) * 1.4f + f2.P(x) * 0.6f + x * 0.35f;
            d[i] = (float)System.Math.Tanh(2.6f * y) * Env(t, 0.22f, dur, 0.9f);
        }
        return d;
    }

    static float[] GenGrito()
    {
        float dur = 1.6f; var d = Nuevo(dur); var r = new System.Random(23);
        var f1 = new PasaBanda(2300f, 2f); var f2 = new PasaBanda(1250f, 3f); var f3 = new PasaBanda(3600f, 4f);
        float fase = 0f, fase2 = 0f, jit = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            jit += 0.01f * (R(r) - jit);
            float f0 = 480f + 330f * Mathf.Sin(Mathf.PI * Mathf.Min(t / 1.2f, 1f)) + 45f * Mathf.Sin(2f * Mathf.PI * 23f * t) + 600f * jit;
            fase += f0 / HZ; fase2 += f0 * 1.51f / HZ;
            float x = Sierra(fase) + 0.6f * Sierra(fase2) + 0.5f * R(r);
            float y = f1.P(x) * 1.2f + f2.P(x) + f3.P(x) * 0.6f;
            d[i] = (float)System.Math.Tanh(3.5f * y) * Env(t, 0.04f, dur, 0.55f);
        }
        return d;
    }

    static float[] GenGrunido()
    {
        float dur = 1.4f; var d = Nuevo(dur); var r = new System.Random(5);
        var f1 = new PasaBanda(300f, 1.2f);
        float fase = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float f0 = 52f + 10f * Mathf.Sin(2f * Mathf.PI * 0.8f * t);
            fase += f0 / HZ;
            float trem = 0.5f + 0.5f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 11f * t));
            lp += Coef(250f) * (R(r) - lp);
            float x = (Sierra(fase) + lp * 2.5f) * trem;
            d[i] = (float)System.Math.Tanh(2.2f * (f1.P(x) * 1.5f + x * 0.5f)) * Env(t, 0.25f, dur, 0.5f);
        }
        return d;
    }

    static float[] GenPaso()
    {
        float dur = 0.35f; var d = Nuevo(dur); var r = new System.Random(7); float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            lp += Coef(500f) * (R(r) - lp);
            d[i] = Mathf.Sin(2f * Mathf.PI * 55f * t * (1f + 2f * Mathf.Exp(-t * 30f))) * Mathf.Exp(-t * 14f)
                 + lp * 2.5f * Mathf.Exp(-t * 35f);
        }
        return d;
    }

    static float[] GenZumbido()
    {
        var d = Nuevo(1f); var r = new System.Random(3);   // 1 s exacto: se repite sin cortes
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float s = Mathf.Sin(2f * Mathf.PI * 100f * t);
            d[i] = 0.5f * Mathf.Sin(2f * Mathf.PI * 50f * t) + 0.3f * Mathf.Sign(s) * 0.5f + 0.2f * Mathf.Sin(2f * Mathf.PI * 150f * t)
                 + 0.12f * Mathf.Sin(2f * Mathf.PI * 1200f * t) * (0.5f + 0.5f * s) + 0.03f * R(r);
        }
        return d;
    }

    static float[] GenChispa()
    {
        var d = Nuevo(0.45f); var r = new System.Random(9);
        int pos = 0;
        while (pos < d.Length)
        {
            float amp = 0.3f + 0.7f * (float)r.NextDouble();
            int largo = 60 + r.Next(400);
            for (int k = 0; k < largo && pos + k < d.Length; k++) d[pos + k] += R(r) * amp * Mathf.Exp(-k / 80f);
            pos += largo + r.Next(1500);
        }
        float prev = 0f;
        for (int i = 0; i < d.Length; i++) { float x = d[i]; d[i] = x - prev; prev = x; }   // agudo
        return d;
    }

    static float[] GenApagon()
    {
        float dur = 2f; var d = Nuevo(dur); var r = new System.Random(13); float fase = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            lp += Coef(800f) * (R(r) - lp);
            float golpe = (Mathf.Sin(2f * Mathf.PI * 170f * t) * 0.6f + lp * 2f) * Mathf.Exp(-t * 18f);
            float f = 20f + 110f * Mathf.Exp(-t * 1.6f);
            fase += f / HZ;
            float baja = (Mathf.Sin(2f * Mathf.PI * fase) + 0.4f * Sierra(fase * 2f)) * Mathf.Exp(-t * 1.3f) * 0.7f;
            d[i] = golpe + baja;
        }
        return d;
    }

    static float[] GenEncendido()
    {
        float dur = 1.3f; var d = Nuevo(dur); var r = new System.Random(17); float fase = 0f, lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            lp += Coef(900f) * (R(r) - lp);
            float golpe = (Mathf.Sin(2f * Mathf.PI * 140f * t) * 0.6f + lp * 2f) * Mathf.Exp(-t * 20f);
            float f = 100f - 70f * Mathf.Exp(-t * 5f);
            fase += f / HZ;
            float clic = (i % 5000 < 300 && t < 0.7f) ? R(r) * 0.6f : 0f;
            d[i] = golpe + 0.45f * Sierra(fase) * Mathf.Min(1f, t * 3f) * Env(t, 0.01f, dur, 0.5f) + clic;
        }
        return d;
    }

    static float[] GenLatido()
    {
        var d = Nuevo(0.9f);
        foreach (var (ini, amp) in new[] { (0f, 1f), (0.28f, 0.7f) })
            for (int i = (int)(ini * HZ); i < d.Length; i++)
            {
                float t = i / (float)HZ - ini;
                d[i] += amp * Mathf.Sin(2f * Mathf.PI * 48f * t * (1f + Mathf.Exp(-t * 25f))) * Mathf.Exp(-t * 16f);
            }
        return d;
    }

    static float[] GenGoteo()
    {
        var d = Nuevo(0.6f);
        float fase = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float f = 900f + 1100f * Mathf.Min(t / 0.04f, 1f);
            fase += f / HZ;
            float gota = Mathf.Sin(2f * Mathf.PI * fase) * Mathf.Exp(-t * 45f);
            d[i] = gota;
        }
        // eco del túnel
        for (int i = d.Length - 1; i >= 0; i--)
            foreach (var (ret, g) in new[] { (0.11f, 0.4f), (0.23f, 0.25f), (0.37f, 0.15f) })
            {
                int j = i - (int)(ret * HZ);
                if (j >= 0) d[i] += d[j] * g * 0.5f;
            }
        return d;
    }

    static float[] GenGolpe()   // golpe metálico lejano con eco
    {
        float dur = 3f; var d = Nuevo(dur);
        float[] fr = { 196f, 523f, 873f, 1310f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float s = 0f;
            for (int k = 0; k < fr.Length; k++) s += Mathf.Sin(2f * Mathf.PI * fr[k] * t) * Mathf.Exp(-t * (1.5f + k)) / (k + 1);
            d[i] = s;
        }
        for (int i = d.Length - 1; i >= 0; i--)
        {
            int j = i - (int)(0.33f * HZ);
            if (j >= 0) d[i] += d[j] * 0.35f;
        }
        return d;
    }

    // música de fondo: zumbido grave inquietante (20 s que se repiten sin corte)
    static float[] GenAmbiente()
    {
        float dur = 20f; int n = Mathf.RoundToInt(dur * HZ), cruce = HZ * 2;
        var d = new float[n + cruce]; var r = new System.Random(21);
        float lp = 0f, lp2 = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float lfo = 0.6f + 0.4f * Mathf.Sin(2f * Mathf.PI * t / 20f);
            float lfo2 = 0.5f + 0.5f * Mathf.Sin(2f * Mathf.PI * 2f * t / 20f + 1f);
            float tono = Mathf.Sin(2f * Mathf.PI * 41f * t) + Mathf.Sin(2f * Mathf.PI * 41.3f * t)
                       + 0.6f * Mathf.Sin(2f * Mathf.PI * 61.6f * t) * lfo2 + 0.25f * Mathf.Sin(2f * Mathf.PI * 123.15f * t) * lfo;
            lp += Coef(180f) * (R(r) - lp); lp2 += Coef(60f) * (lp - lp2);
            d[i] = tono * 0.35f * lfo + lp2 * 6f * (0.5f + 0.5f * lfo2);
        }
        // golpes metálicos lejanos
        var golpe = GenGolpe();
        foreach (float tg in new[] { 3.1f, 11.7f, 16.2f })
        {
            int b = (int)(tg * HZ);
            for (int k = 0; k < golpe.Length && b + k < d.Length; k++) d[b + k] += golpe[k] * 0.12f;
        }
        // fundido del final sobre el principio para que el bucle no se note
        var res = new float[n];
        System.Array.Copy(d, res, n);
        for (int k = 0; k < cruce; k++) { float a = k / (float)cruce; res[k] = res[k] * a + d[n + k] * (1f - a); }
        return res;
    }

    // música de persecución: bombo a 120 bpm + cuerdas disonantes (8 s en bucle)
    static float[] GenPersecucion()
    {
        float dur = 8f; var d = Nuevo(dur); var r = new System.Random(31);
        float lp = 0f, lpR = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float tb = t % 0.5f, tc = (t + 0.25f) % 0.5f;
            float bombo = Mathf.Sin(2f * Mathf.PI * 50f * tb * (1f + 1.5f * Mathf.Exp(-tb * 30f))) * Mathf.Exp(-tb * 9f);
            float contra = 0.5f * Mathf.Sin(2f * Mathf.PI * 40f * tc) * Mathf.Exp(-tc * 14f);
            float cuerdas = Sierra(220f * t) + Sierra(311f * t) + 0.5f * Sierra(466f * t);
            lp += Coef(1300f) * (cuerdas - lp);
            float trem = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * 8f * t);
            float ts = t % 2f;
            lpR += Coef(3000f) * (R(r) - lpR);
            float golpe = (ts < 0.25f ? (Sierra(880f * t) * 0.5f + lpR) * Mathf.Exp(-ts * 12f) : 0f);
            d[i] = bombo * 1.1f + contra + lp * 0.22f * trem + golpe * 0.35f;
        }
        return d;
    }
}
