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

    float intensidadBase, nivel = 1f, objetivo = 1f, proximo;
    AudioSource zumbido;

    void Start()
    {
        intensidadBase = luz ? luz.intensity : 1f;
        proximo = Time.time + Random.Range(0f, 2f);
        if (rota)
        {
            zumbido = gameObject.AddComponent<AudioSource>();
            zumbido.clip = Sonidos.Zumbido; zumbido.loop = true; zumbido.volume = 0.22f;
            zumbido.spatialBlend = 1f; zumbido.rolloffMode = AudioRolloffMode.Linear;
            zumbido.minDistance = 0.5f; zumbido.maxDistance = 7f; zumbido.dopplerLevel = 0f;
            zumbido.time = Random.Range(0f, 0.9f);
            zumbido.Play();
        }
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
        if (luz) { luz.intensity = intensidadBase * f; luz.enabled = f > 0.02f; }
        if (lampara)
        {
            var m = f > 0.35f ? encendida : apagada;
            if (m && lampara.sharedMaterial != m) lampara.sharedMaterial = m;
        }
        if (zumbido) zumbido.volume = 0.22f * (f > 0.3f ? 1f : 0.25f) * Energia;
    }
}
