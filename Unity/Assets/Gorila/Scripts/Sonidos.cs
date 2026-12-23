// Todos los sonidos del juego. Los del monstruo y la electricidad son grabaciones (Resources/Sonidos/*.wav):
// rugido, grito, gruñidos, ataque, chispas y apagón. El resto se crea por código: pasos, zumbido de luces,
// latido, goteo, música de ambiente y de persecución. Si falta un archivo, se usa el sonido creado por código.
using System.Collections.Generic;
using UnityEngine;

public static class Sonidos
{
    public const int HZ = 22050;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    /// Muestras de cada sonido (las usa la grabadora del video para mezclar el audio).
    public static readonly Dictionary<string, float[]> Datos = new Dictionary<string, float[]>();

    public static AudioClip Rugido => Obtener("Rugido", () => Archivo("rugido", 0.3f) ?? GenRugido(), 0.95f);
    public static AudioClip Grito => Obtener("Grito", () => Archivo("grito", 0.3f) ?? GenGrito(), 0.95f);
    public static AudioClip Grunido => Variante("Grunido", v => Archivo("grunido_" + (v + 1), 0.3f) ?? GenGrunido(), 0.9f, 2);
    public static AudioClip Paso => Obtener("Paso", GenPaso, 0.9f);
    public static AudioClip PasoMano => Variante("PasoMano", GenPasoMano, 0.9f);
    public static AudioClip PasoPie => Variante("PasoPie", GenPasoPie, 0.9f);
    public static AudioClip Palmada => Variante("Palmada", GenPalmada, 0.8f);
    public static AudioClip Tic => Obtener("Tic", GenTic, 0.6f);

    static AudioClip Variante(string nombre, System.Func<int, float[]> generar, float pico, int cuantas = 4)
    {
        int v = Random.Range(0, cuantas);
        return Obtener(nombre + v, () => generar(v), pico);
    }
    public static AudioClip Zumbido => Obtener("Zumbido", GenZumbido, 0.5f);
    public static AudioClip Chispa => Variante("Chispa", v => Archivo("chispa_" + (v + 1), 0.15f) ?? GenChispa(), 0.8f, 3);
    public static AudioClip Apagon => Obtener("Apagon", () => Archivo("apagon", 0.1f) ?? GenApagon(), 0.95f);   // se va la luz
    public static AudioClip Bajada => Obtener("Bajada", GenApagon, 0.9f);   // al bajar por la salida
    public static AudioClip Encendido => Obtener("Encendido", GenEncendido, 0.8f);
    public static AudioClip Latido => Obtener("Latido", GenLatido, 0.9f);
    public static AudioClip Goteo => Obtener("Goteo", GenGoteo, 0.6f);
    public static AudioClip Rotura => Obtener("Rotura", GenRotura, 0.95f);
    public static AudioClip Golpe => Obtener("Golpe", GenGolpe, 0.8f);
    public static AudioClip Ambiente => Obtener("Ambiente", GenAmbiente, 0.7f);
    public static AudioClip Persecucion => Obtener("Persecucion", GenPersecucion, 0.85f);
    public static AudioClip Susto => Variante("Susto", GenSusto, 1f, 2);
    public static AudioClip Pitido => Obtener("Pitido", GenPitido, 0.7f);

    /// Carga una grabación de Resources/Sonidos (mono, 22050 Hz) con un poco de eco de túnel; null si no está.
    static float[] Archivo(string nombre, float eco)
    {
        var c = Resources.Load<AudioClip>("Sonidos/" + nombre);
        if (c == null || c.frequency != HZ) { Debug.LogWarning("GORILA: falta el sonido " + nombre); return null; }
        var d = new float[c.samples * c.channels];
        if (!c.GetData(d, 0)) { Debug.LogWarning("GORILA: no se puede leer el sonido " + nombre); return null; }
        if (c.channels > 1)
        {
            var mono = new float[c.samples];
            for (int i = 0; i < d.Length; i++) mono[i / c.channels] += d[i] / c.channels;
            d = mono;
        }
        return Eco(d, eco, 0.75f, 0.9f);
    }

    /// Prepara las grabaciones al cargar el nivel, para que no haya un tirón la primera vez que suenan.
    public static void Preparar()
    {
        _ = Rugido; _ = Grito;
        for (int v = 0; v < 3; v++)
        {
            int n = v;
            Obtener("Chispa" + n, () => Archivo("chispa_" + (n + 1), 0.15f) ?? GenChispa(), 0.8f);
            if (n > 1) continue;
            Obtener("Grunido" + n, () => Archivo("grunido_" + (n + 1), 0.3f) ?? GenGrunido(), 0.9f);
            Obtener("Susto" + n, () => GenSusto(n), 1f);
        }
        _ = Apagon; _ = Bajada; _ = Rotura;
    }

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
    /// true tras la pantalla negra: no suena nada más hasta el siguiente nivel.
    public static bool Mudo;
    /// Lo usa la grabación de video del editor para mezclar el sonido; en el juego queda vacío.
    public static System.Action<AudioSource> AlReproducir;
    static AudioSource[] pool;
    static int indice;

    public static void Reproducir(AudioClip clip, Vector3 pos, float volumen = 1f, float tono = 1f, float alcance = 30f, bool hastaCero = false)
    {
        if (clip == null || Mudo) return;
        var s = Fuente();
        s.transform.position = pos;
        s.spatialBlend = 1f; s.maxDistance = alcance; s.rolloffMode = hastaCero ? AudioRolloffMode.Linear : AudioRolloffMode.Logarithmic;
        s.clip = clip; s.volume = volumen; s.pitch = tono;
        s.Play();
        AlReproducir?.Invoke(s);
    }

    public static void Reproducir2D(AudioClip clip, float volumen = 1f, float tono = 1f)
    {
        if (clip == null || Mudo) return;
        var s = Fuente();
        s.spatialBlend = 0f;
        s.clip = clip; s.volume = volumen; s.pitch = tono;
        s.Play();
        AlReproducir?.Invoke(s);
    }

    /// Corta en seco todos los sonidos (pantalla negra al ser atrapado).
    public static void CortarTodo()
    {
        Mudo = true;
        foreach (var s in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None)) s.Stop();
        if (GestorMusica.Inst) GestorMusica.Inst.Silenciar();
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

    // eco de túnel (reverb Schroeder): 4 filtros peine + 2 pasa-todo
    static float[] Eco(float[] x, float mezcla, float cola, float largo = 1f)
    {
        int n = x.Length + (int)(largo * HZ);
        var sal = new float[n];
        foreach (int c in new[] { 778, 808, 745, 711 })
        {
            var buf = new float[c]; int k = 0; float filt = 0f;
            for (int i = 0; i < n; i++)
            {
                float entrada = i < x.Length ? x[i] : 0f;
                float b = buf[k];
                filt = filt * 0.35f + b * 0.65f;           // las paredes absorben los agudos
                buf[k] = entrada + filt * cola;
                sal[i] += b;
                k = (k + 1) % c;
            }
        }
        foreach (int c in new[] { 278, 111 })
        {
            var buf = new float[c]; int k = 0;
            for (int i = 0; i < n; i++)
            {
                float b = buf[k], v = sal[i];
                float y = -0.5f * v + b;
                buf[k] = v + 0.5f * y;
                sal[i] = y;
                k = (k + 1) % c;
            }
        }
        for (int i = 0; i < n; i++) sal[i] = (i < x.Length ? x[i] : 0f) * (1f - mezcla * 0.5f) + sal[i] * mezcla * 0.22f;
        return sal;
    }

    // rugido grave de bestia: tres voces desafinadas, garganta rasposa y aliento
    static float[] GenRugido()
    {
        float dur = 3f; var d = Nuevo(dur); var r = new System.Random(11);
        var fA = new PasaBanda(330f, 1.3f); var fB = new PasaBanda(850f, 2f); var fC = new PasaBanda(2300f, 3f);
        var fRes = new PasaBanda(650f, 1.5f);
        float[] fases = new float[3]; float[] mult = { 1f, 1.063f, 1.49f };
        float jit = 0f, lp = 0f, ras = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            jit += 0.003f * (R(r) - jit);
            float contorno = Mathf.Sin(Mathf.PI * Mathf.Clamp01(t / 2.2f));
            float f0 = 48f + 52f * contorno + 260f * jit;
            float voz = 0f;
            for (int k = 0; k < 3; k++) { fases[k] += f0 * mult[k] / HZ; voz += Sierra(fases[k]) / (k + 1); }
            ras += 0.02f * (R(r) - ras);
            float am = 0.55f + 0.45f * Mathf.Sin(2f * Mathf.PI * (27f + 9f * ras) * t);   // garganta que vibra
            lp += Coef(900f) * (R(r) - lp);
            float aliento = fRes.P(lp) * 2.5f;
            float x = voz * am + aliento;
            float y = fA.P(x) * 1.5f + fB.P(x) * 0.9f + fC.P(x) * 0.35f + x * 0.25f;
            float env = Mathf.Min(1f, t / 0.35f) * (t > 1.9f ? Mathf.Exp(-(t - 1.9f) * 3f) : 1f);
            d[i] = (float)System.Math.Tanh(3f * y) * env;
        }
        return Eco(d, 0.45f, 0.82f, 1.4f);
    }

    // grito con VOZ DE PERSONA: pulso de cuerdas vocales (Rosenberg) + formantes de la vocal "AAA" gritada,
    // con aire al empezar, temblor, voz rota (subarmónicos) y quiebre al final
    static float[] GenGrito()
    {
        float dur = 2.1f; var d = Nuevo(dur); var r = new System.Random(23);
        float[] F = { 880f, 1320f, 2750f, 3600f, 4500f };
        float[] Q = { 6f, 8f, 12f, 14f, 16f };
        float[] G = { 1f, 0.75f, 0.45f, 0.25f, 0.15f };
        var formantes = new PasaBanda[F.Length];
        for (int k = 0; k < F.Length; k++) formantes[k] = new PasaBanda(F[k], Q[k]);
        var aireF = new PasaBanda(1600f, 1.2f);
        float fase = 0f, jit = 0f, prev = 0f, ampCiclo = 1f; int ciclo = 0;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            // tono: sube rápido (pánico), se sostiene temblando y al final se quiebra hacia abajo
            float tono = t < 0.12f ? 0f : t < 0.4f ? Mathf.Lerp(380f, 820f, (t - 0.12f) / 0.28f)
                       : t < 1.45f ? 820f + 60f * Mathf.Sin(2f * Mathf.PI * 0.7f * (t - 0.4f))
                       : Mathf.Lerp(820f, 430f, (t - 1.45f) / 0.5f);
            jit += 0.004f * (R(r) - jit);
            float f0 = tono * (1f + 0.025f * Mathf.Sin(2f * Mathf.PI * 6.2f * t) + 0.5f * jit);
            fase += f0 / HZ;
            if (fase >= 1f)
            {
                fase -= 1f; ciclo++;
                ampCiclo = 0.85f + 0.3f * (float)r.NextDouble();                       // shimmer
                if (t > 0.5f && t < 1.5f && (ciclo & 1) == 1) ampCiclo *= 0.55f;     // voz rota (ronca)
            }
            // pulso glotal de Rosenberg y su derivada (sonido de boca abierta)
            float g = fase < 0.42f ? 0.5f * (1f - Mathf.Cos(Mathf.PI * fase / 0.42f))
                    : fase < 0.58f ? Mathf.Cos(Mathf.PI * (fase - 0.42f) / 0.32f) : 0f;
            float pulso = (g - prev) * 12f * ampCiclo; prev = g;
            float voz = tono > 0f ? pulso : 0f;
            // aire: inspiración/ataque y soplo durante el grito
            float aire = R(r) * (t < 0.15f ? 0.9f : 0.22f + (t > 1.6f ? 0.4f : 0f));
            float x = voz + aire * 0.6f;
            float y = 0f;
            for (int k = 0; k < F.Length; k++) y += formantes[k].P(x) * G[k];
            y += aireF.P(aire) * 0.15f;
            float env = Mathf.Min(1f, t / 0.18f) * (t > 1.55f ? Mathf.Exp(-(t - 1.55f) * 5f) : 1f);
            d[i] = (float)System.Math.Tanh(2.2f * y) * env;                          // garganta forzada
        }
        return Eco(d, 0.45f, 0.8f, 1.2f);
    }

    // gruñido de garganta (rasposo, a golpes irregulares)
    static float[] GenGrunido()
    {
        float dur = 1.6f; var d = Nuevo(dur); var r = new System.Random(5);
        var f1 = new PasaBanda(280f, 1.4f); var f2 = new PasaBanda(720f, 2.5f);
        float fase = 0f, pulso = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float f = 34f + 12f * Mathf.Sin(2f * Mathf.PI * 0.9f * t) + 6f * R(r);
            fase += f / HZ;
            if (fase >= 1f) { fase -= 1f; pulso = 1f; }      // cada golpe de la garganta
            pulso *= 0.985f;
            float x = pulso * (0.6f + 0.4f * R(r)) + 0.15f * Sierra(fase * 2f);
            float y = f1.P(x) * 2f + f2.P(x) * 1.2f;
            d[i] = (float)System.Math.Tanh(2.5f * y) * Env(t, 0.2f, dur, 0.6f);
        }
        return Eco(d, 0.3f, 0.75f, 0.8f);
    }

    // pisada pesada de gorila: golpe grave de nudillos + palmada + polvo
    static float[] GenPaso()
    {
        float dur = 0.4f; var d = Nuevo(dur); var r = new System.Random(7);
        var palmada = new PasaBanda(1100f, 1.2f); float lp = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            lp += Coef(300f) * (R(r) - lp);
            float golpe = Mathf.Sin(2f * Mathf.PI * 42f * t * (1f + 2.5f * Mathf.Exp(-t * 35f))) * Mathf.Exp(-t * 16f);
            float palma = palmada.P(R(r)) * 3f * Mathf.Exp(-t * 60f);
            float polvo = (t > 0.05f && t < 0.2f && r.NextDouble() < 0.004) ? R(r) * 0.5f : 0f;
            d[i] = golpe * 1.2f + palma + lp * 1.5f * Mathf.Exp(-t * 25f) + polvo;
        }
        return Eco(d, 0.3f, 0.7f, 0.5f);
    }

    // susto: golpe de orquesta disonante + chillido, a la cara
    static float[] GenSusto(int v)
    {
        float dur = 1.6f; var d = Nuevo(dur); var r = new System.Random(41);
        float[] notas = { 98f, 103.8f, 138.6f, 207.7f, 220f, 311f, 329.6f };
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float s = 0f;
            foreach (var f in notas) s += Sierra(f * t + f * 0.001f);
            float golpe = Mathf.Sin(2f * Mathf.PI * 38f * t * (1f + 3f * Mathf.Exp(-t * 25f))) * Mathf.Exp(-t * 6f);
            d[i] = (float)System.Math.Tanh(s * 0.35f) * Mathf.Exp(-t * 2.2f) + golpe * 1.5f + R(r) * Mathf.Exp(-t * 18f) * 0.8f;
        }
        // encima, el ataque grabado del monstruo, más fuerte que la orquesta
        var ataque = Archivo("ataque_" + (v + 1), 0.15f) ?? GenGrito();
        for (int i = 0; i < d.Length && i < ataque.Length; i++) d[i] = d[i] * 0.55f + ataque[i] * 1.6f;
        return Eco(d, 0.35f, 0.78f, 1f);
    }

    // después de la pantalla negra: pitido en los oídos y un latido que se apaga
    static float[] GenPitido()
    {
        float dur = 4f; var d = Nuevo(dur);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float pitido = (Mathf.Sin(2f * Mathf.PI * 3700f * t) + 0.6f * Mathf.Sin(2f * Mathf.PI * 3711f * t)) * 0.18f
                         * Mathf.Min(1f, t / 0.15f) * Mathf.Exp(-t * 0.6f);
            float latido = 0f;
            foreach (var (ini, a) in new[] { (0.4f, 1f), (0.68f, 0.7f), (1.8f, 0.6f), (2.08f, 0.4f), (3.4f, 0.3f) })
            {
                float u = t - ini;
                if (u >= 0f) latido += a * Mathf.Sin(2f * Mathf.PI * 45f * u * (1f + Mathf.Exp(-u * 25f))) * Mathf.Exp(-u * 15f);
            }
            d[i] = pitido + latido * 0.8f;
        }
        return d;
    }

    // zumbido de fluorescente (red de 60 Hz -> zumbido a 120 Hz) con el pitido fino de la reactancia.
    // 1 s exacto: se repite sin cortes
    static float[] GenZumbido()
    {
        var d = Nuevo(1f); var r = new System.Random(3);
        var aire = new PasaBanda(3500f, 3f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float fase = 120f * t;
            float zumbido = 0.6f * Mathf.Sin(2f * Mathf.PI * fase) + 0.35f * Mathf.Sin(2f * Mathf.PI * 2f * fase + 0.7f)
                          + 0.2f * Mathf.Sin(2f * Mathf.PI * 3f * fase + 1.3f) + 0.12f * Mathf.Sin(2f * Mathf.PI * 5f * fase);
            // vibración de la chapa: zumbido "sucio", un poco recortado
            zumbido = (float)System.Math.Tanh(1.8f * zumbido);
            float vaiven = 0.85f + 0.15f * Mathf.Sin(2f * Mathf.PI * 2f * t);
            float reactancia = 0.05f * Mathf.Sin(2f * Mathf.PI * 9000f * t);
            float siseo = aire.P(R(r)) * 0.15f * (0.6f + 0.4f * Mathf.Abs(Mathf.Sin(2f * Mathf.PI * fase)));
            d[i] = zumbido * 0.6f * vaiven + reactancia + siseo;
        }
        return d;
    }

    // chisporroteo de un tubo que falla: arco eléctrico a golpes de 120 Hz
    static float[] GenChispa()
    {
        var d = Nuevo(0.6f); var r = new System.Random(9);
        var brillo = new PasaBanda(2500f, 0.8f);
        int pos = 0;
        while (pos < d.Length)
        {
            float amp = 0.3f + 0.7f * (float)r.NextDouble();
            int largo = 400 + r.Next(2500);
            for (int k = 0; k < largo && pos + k < d.Length; k++)
            {
                float t = (pos + k) / (float)HZ;
                float compuerta = Mathf.Pow(Mathf.Abs(Mathf.Sin(2f * Mathf.PI * 120f * t)), 6f);   // el arco salta con la corriente
                d[pos + k] += brillo.P(R(r)) * amp * compuerta * Mathf.Exp(-k / 1500f) * 2f;
            }
            pos += largo + r.Next(2000);
        }
        return Eco(d, 0.15f, 0.6f, 0.2f);
    }

    // "tic-tic" del cebador cuando un tubo intenta encenderse
    static float[] GenTic()
    {
        var d = Nuevo(0.25f); var r = new System.Random(19);
        foreach (float ini in new[] { 0f, 0.07f })
            for (int i = (int)(ini * HZ); i < d.Length; i++)
            {
                float t = i / (float)HZ - ini;
                d[i] += (R(r) * Mathf.Exp(-t * 900f) + Mathf.Sin(2f * Mathf.PI * 2600f * t) * Mathf.Exp(-t * 120f) * 0.4f) * (ini > 0f ? 0.6f : 1f);
            }
        return d;
    }

    // ---------------- pisadas (cada una tiene 4 versiones para que no suenen todas iguales)
    // nudillos/palma del monstruo sobre cemento
    static float[] GenPasoMano(int v)
    {
        float dur = 0.35f; var d = Nuevo(dur); var r = new System.Random(100 + v);
        var cuero = new PasaBanda(700f + 150f * v, 1.5f); var clic = new PasaBanda(3200f, 2f);
        float graves = 58f + 6f * v;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float golpe = Mathf.Sin(2f * Mathf.PI * graves * t * (1f + 1.5f * Mathf.Exp(-t * 40f))) * Mathf.Exp(-t * 22f);
            float palma = cuero.P(R(r)) * 2.2f * Mathf.Exp(-t * 45f);
            float contacto = clic.P(R(r)) * 1.5f * Mathf.Exp(-t * 250f);
            float arenilla = (t > 0.02f && t < 0.16f && r.NextDouble() < 0.006) ? R(r) * 0.4f : 0f;
            d[i] = golpe + palma + contacto + arenilla;
        }
        return Eco(d, 0.25f, 0.7f, 0.5f);
    }

    // pie trasero: golpe más grave y arrastre (roce) sobre el suelo
    static float[] GenPasoPie(int v)
    {
        float dur = 0.5f; var d = Nuevo(dur); var r = new System.Random(200 + v);
        var roce = new PasaBanda(1400f + 200f * v, 1.1f);
        float graves = 44f + 4f * v;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float golpe = Mathf.Sin(2f * Mathf.PI * graves * t * (1f + 2f * Mathf.Exp(-t * 35f))) * Mathf.Exp(-t * 15f) * 1.3f;
            float arrastre = roce.P(R(r)) * 1.1f * Mathf.Clamp01((t - 0.03f) / 0.05f) * Mathf.Exp(-Mathf.Max(0f, t - 0.08f) * 14f);
            d[i] = golpe + arrastre;
        }
        return Eco(d, 0.25f, 0.7f, 0.5f);
    }

    // palmada de tus manos de gorila contra el suelo o la pared
    static float[] GenPalmada(int v)
    {
        float dur = 0.25f; var d = Nuevo(dur); var r = new System.Random(300 + v);
        var piel = new PasaBanda(1300f + 180f * v, 1.3f); var aire = new PasaBanda(4000f, 1.5f);
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            float n = R(r);
            d[i] = piel.P(n) * 2.5f * Mathf.Exp(-t * 70f) + aire.P(n) * Mathf.Exp(-t * 200f)
                 + Mathf.Sin(2f * Mathf.PI * 90f * t) * Mathf.Exp(-t * 35f) * 0.5f;
        }
        return Eco(d, 0.2f, 0.65f, 0.4f);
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
        var elec = Archivo("electricidad", 0.15f);
        if (elec != null) for (int i = 0; i < d.Length && i < elec.Length; i++) d[i] += elec[i] * 0.9f * Env(i / (float)HZ, 0f, dur, 0.3f);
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

    // algo que se hace pedazos: golpe grave, crujidos de madera y trozos que caen
    static float[] GenRotura()
    {
        float dur = 1.3f; var d = Nuevo(dur); var r = new System.Random(77);
        var madera = new PasaBanda(850f, 1.6f); var astilla = new PasaBanda(2600f, 1.8f); float cruje = 0f;
        for (int i = 0; i < d.Length; i++)
        {
            float t = i / (float)HZ;
            if (r.NextDouble() < (t < 0.35f ? 0.004 : 0.0011)) cruje = Mathf.Exp(-t * 1.8f) * (0.5f + 0.5f * (float)r.NextDouble());
            cruje *= 0.9965f;
            float n = R(r);
            d[i] = Mathf.Sin(2f * Mathf.PI * 62f * t * (1f + Mathf.Exp(-t * 30f))) * Mathf.Exp(-t * 13f) * 1.4f
                 + madera.P(n) * (2.2f * Mathf.Exp(-t * 11f) + cruje * 2f) + astilla.P(n) * cruje * 1.6f;
        }
        return Eco(d, 0.3f, 0.75f, 0.8f);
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
        d = Eco(d, 0.4f, 0.82f, 0f);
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
