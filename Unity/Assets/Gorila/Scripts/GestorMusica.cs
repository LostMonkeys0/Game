// Música dinámica: ambiente inquietante siempre, y música de persecución cuando un monstruo te persigue.
// Además, sustos aleatorios: gritos y rugidos lejanos, goteos, golpes metálicos.
using System.Collections;
using UnityEngine;

public class GestorMusica : MonoBehaviour
{
    public static GestorMusica Inst;
    public float volumenAmbiente = 0.55f, volumenPersecucion = 0.8f;
    public float VolAmb { get; private set; }
    public float VolPers { get; private set; }

    AudioSource amb, pers, latido;
    float tLatido;

    void Awake() { Inst = this; }

    void Start()
    {
        amb = Fuente(Sonidos.Ambiente); amb.volume = volumenAmbiente; amb.Play();
        pers = Fuente(Sonidos.Persecucion); pers.volume = 0f; pers.Play();
        StartCoroutine(Sustos());
    }

    AudioSource Fuente(AudioClip c)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = c; s.loop = true; s.spatialBlend = 0f; s.playOnAwake = false;
        return s;
    }

    bool silencio;

    public void Silenciar()
    {
        silencio = true; VolAmb = 0f; VolPers = 0f;
        StopAllCoroutines();
        if (amb) amb.Stop();
        if (pers) pers.Stop();
    }

    void Update()
    {
        if (silencio) return;
        bool caza = MonstruoIA.AlguienPersigue;
        VolPers = Mathf.MoveTowards(VolPers, caza ? volumenPersecucion : 0f, Time.deltaTime * (caza ? 1.6f : 0.25f));
        VolAmb = volumenAmbiente * (1f - 0.6f * VolPers / Mathf.Max(volumenPersecucion, 0.01f));
        pers.volume = VolPers; amb.volume = VolAmb;

        // latido cuando un monstruo está cerca
        float cerca = float.MaxValue;
        var cam = Camera.main;
        if (cam) foreach (var m in MonstruoIA.Todos) if (m) cerca = Mathf.Min(cerca, Vector3.Distance(m.transform.position, cam.transform.position));
        if (cerca < 12f && Time.time >= tLatido && !Partida.Atrapado)
        {
            tLatido = Time.time + Mathf.Lerp(0.45f, 1.1f, cerca / 12f);
            Sonidos.Reproducir2D(Sonidos.Latido, Mathf.Lerp(0.9f, 0.3f, cerca / 12f));
        }
    }

    IEnumerator Sustos()
    {
        int nivel = Mathf.Max(1, Partida.Nivel);
        yield return new WaitForSeconds(Random.Range(6f, 12f));
        while (true)
        {
            SustoLejano(false);
            yield return new WaitForSeconds(Random.Range(14f, 34f) / Mathf.Min(1f + 0.15f * (nivel - 1), 1.8f));
        }
    }

    /// Un sonido que da miedo, lejos, en una dirección al azar.
    public static void SustoLejano(bool fuerte)
    {
        var cam = Camera.main;
        if (cam == null) return;
        Vector3 dir = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward;
        Vector3 lejos = cam.transform.position + dir * Random.Range(12f, 22f);
        float r = Random.value;
        if (fuerte || r < 0.3f) Sonidos.Reproducir(Sonidos.Grito, lejos, 0.8f, Random.Range(0.75f, 1.2f), 60f);
        else if (r < 0.5f) Sonidos.Reproducir(Sonidos.Rugido, lejos, 0.8f, Random.Range(0.8f, 1.05f), 60f);
        else if (r < 0.75f) Sonidos.Reproducir(Sonidos.Goteo, cam.transform.position + dir * 2.5f, 0.6f, Random.Range(0.85f, 1.2f), 10f);
        else Sonidos.Reproducir(Sonidos.Golpe, lejos, 0.9f, Random.Range(0.7f, 1.1f), 60f);
    }
}
