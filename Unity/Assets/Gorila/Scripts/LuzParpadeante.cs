// Luz del techo: normal, rota (parpadea, chisporrotea y zumba) o muerta (apagada).
// Todas se apagan juntas en los apagones (Energia = 0).
using UnityEngine;

public class LuzParpadeante : MonoBehaviour
{
    /// 1 = hay luz, 0 = apagón. La controla GestorApagones.
    public static float Energia = 1f;

    public Light luz;
    public Renderer lampara;
    public Material encendida, apagada;
    public bool rota, muerta;

    float intensidadBase, nivel = 1f, objetivo = 1f, proximo, volZumbido, apagadaDesde;
    bool estabaApagada;
    AudioSource zumbido;

    public static readonly System.Collections.Generic.List<LuzParpadeante> Todas = new System.Collections.Generic.List<LuzParpadeante>();
    void OnEnable() { Todas.Add(this); }
    void OnDisable() { Todas.Remove(this); }
    /// Cuánto zumba ahora mismo y hasta dónde se oye (para el audio del video).
    public float ZumbidoAhora => zumbido ? zumbido.volume : 0f;
    public float ZumbidoAlcance => zumbido ? zumbido.maxDistance : 0f;

    void Start()
    {
        intensidadBase = luz ? luz.intensity : 1f;
        proximo = Time.time + Random.Range(0f, 2f);
        if (!muerta)
        {
            // todos los tubos zumban bajito; los rotos, más fuerte y se oyen desde más lejos
            volZumbido = rota ? 0.3f : 0.1f;
            zumbido = gameObject.AddComponent<AudioSource>();
            zumbido.clip = Sonidos.Zumbido; zumbido.loop = true; zumbido.volume = volZumbido;
            zumbido.spatialBlend = 1f; zumbido.rolloffMode = AudioRolloffMode.Linear;
            zumbido.minDistance = 0.4f; zumbido.maxDistance = rota ? 8f : 4.5f; zumbido.dopplerLevel = 0f;
            zumbido.pitch = Random.Range(0.985f, 1.015f);
            zumbido.time = Random.Range(0f, 0.9f);
            zumbido.Play();
        }
    }

    // las luces lejanas se apagan poco a poco: hay más de 300 y las Quest solo admiten 32 a la vez
    static Transform camara;
    float Cerca()
    {
        if (!camara) { var c = Camera.main; if (!c) return 1f; camara = c.transform; }
        Vector3 d = transform.position - camara.position;
        float lejos = Application.isMobilePlatform ? 24f : 50f;
        return Mathf.InverseLerp(lejos, lejos * 0.75f, d.magnitude);
    }

    void Update()
    {
        if (muerta) objetivo = 0f;
        else if (Time.time >= proximo)
        {
            if (rota)
            {
                // parpadeo irregular: a veces se queda a oscuras un rato
                float r = Random.value;
                if (r < 0.12f) { objetivo = 0f; proximo = Time.time + Random.Range(0.6f, 2.5f); }
                else if (r < 0.55f) { objetivo = Random.Range(0f, 0.35f); proximo = Time.time + Random.Range(0.03f, 0.12f); }
                else { objetivo = Random.Range(0.8f, 1.1f); proximo = Time.time + Random.Range(0.05f, 0.9f); }
                if (objetivo > 0.7f && Random.value < 0.25f && Energia > 0.5f)
                    Sonidos.Reproducir(Sonidos.Chispa, transform.position, 0.35f, Random.Range(0.9f, 1.2f), 10f);
            }
            else
            {
                // las buenas también fallan de vez en cuando
                if (objetivo < 1f) { objetivo = 1f; proximo = Time.time + Random.Range(8f, 30f); }
                else { objetivo = Random.Range(0.2f, 0.6f); proximo = Time.time + Random.Range(0.04f, 0.1f); }
            }
        }
        nivel = objetivo;
        float f = nivel * Energia;
        if (luz) { float g = f * Cerca(); luz.intensity = intensidadBase * g; luz.enabled = g > 0.02f; }
        if (lampara)
        {
            var m = f > 0.35f ? encendida : apagada;
            if (m && lampara.sharedMaterial != m) lampara.sharedMaterial = m;
        }
        // el zumbido sigue a la luz: si se apaga, calla; al volver a encender suena el "tic" del cebador
        if (zumbido) zumbido.volume = volZumbido * Mathf.Clamp01(f * 1.3f);
        bool aOscuras = f < 0.15f;
        if (aOscuras && !estabaApagada) apagadaDesde = Time.time;
        if (!aOscuras && estabaApagada && Time.time - apagadaDesde > 0.25f && !muerta)
            Sonidos.Reproducir(Sonidos.Tic, transform.position, rota ? 0.5f : 0.3f, Random.Range(0.9f, 1.1f), 8f);
        estabaApagada = aOscuras;
    }
}
