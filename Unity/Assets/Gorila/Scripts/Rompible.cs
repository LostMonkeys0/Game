// Objeto del mapa que el monstruo puede destrozar cuando se queda atorado (cajas, barriles, conos, TNT).
// Los crea SepararRompibles.cs al montar la escena. Mientras está entero corta el NavMesh (NavMeshObstacle);
// al romperse se abre el paso, y a los 5 minutos vuelve a aparecer.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class Rompible : MonoBehaviour
{
    /// Segundos que tarda en volver a aparecer (5 minutos).
    public static float SegundosReaparecer = 300f;
    public static readonly List<Rompible> Todos = new List<Rompible>();

    public Vector3 tamano = Vector3.one;      // caja que ocupa, centrada en el objeto
    public bool Roto { get; private set; }
    public Bounds Caja => new Bounds(transform.position, tamano);

    void OnEnable() { Todos.Add(this); }
    void OnDisable() { Todos.Remove(this); }

    /// El objeto entero más cercano a "pos" (hasta "radio" metros), mejor si está hacia "meta".
    public static Rompible Estorbo(Vector3 pos, Vector3 meta, float radio)
    {
        Vector3 dir = meta - pos; dir.y = 0f; dir.Normalize();
        Rompible mejor = null; float mejorNota = float.MaxValue;
        foreach (var r in Todos)
        {
            if (r.Roto) continue;
            Vector3 d = r.Caja.ClosestPoint(pos + Vector3.up * 0.5f) - pos;
            if (Mathf.Abs(d.y) > 2.5f) continue;
            d.y = 0f;
            float dist = d.magnitude;
            if (dist > radio) continue;
            Vector3 alCentro = r.transform.position - pos; alCentro.y = 0f;
            float nota = dist - 1.2f * Vector3.Dot(alCentro.normalized, dir);
            if (nota < mejorNota) { mejorNota = nota; mejor = r; }
        }
        return mejor;
    }

    public void Romper(Vector3 desde)
    {
        if (Roto) return;
        Roto = true;
        Poner(false);
        Sonidos.Reproducir(Sonidos.Rotura, transform.position, 1f, Random.Range(0.85f, 1.1f), 22f, hastaCero: true);
        Trozos(desde);
        StartCoroutine(Reaparecer());
    }

    IEnumerator Reaparecer()
    {
        yield return new WaitForSeconds(SegundosReaparecer);
        while (Ocupado()) yield return new WaitForSeconds(0.5f);     // no aparecer encima de nadie
        Poner(true);
        Roto = false;
    }

    bool Ocupado()
    {
        var zona = Caja; zona.Expand(new Vector3(1.4f, 1f, 1.4f));
        foreach (var m in MonstruoIA.Todos) if (m && zona.Contains(m.transform.position + Vector3.up * 0.5f)) return true;
        var cam = Camera.main;
        if (cam == null) return false;
        Vector3 cabeza = cam.transform.position;
        return zona.Contains(cabeza) || zona.Contains(cabeza + Vector3.down * 0.8f) || zona.Contains(cabeza + Vector3.down * 1.4f);
    }

    void Poner(bool entero)
    {
        foreach (var r in GetComponentsInChildren<Renderer>()) r.enabled = entero;
        foreach (var c in GetComponentsInChildren<Collider>()) c.enabled = entero;
        var o = GetComponent<NavMeshObstacle>();
        if (o) o.enabled = entero;
    }

    // unos cuantos pedazos que saltan y desaparecen
    void Trozos(Vector3 desde)
    {
        var mat = GetComponentInChildren<Renderer>().sharedMaterial;
        var jugador = NivelBunker.Instancia && NivelBunker.Instancia.jugador ? NivelBunker.Instancia.jugador.GetComponentsInChildren<Collider>() : new Collider[0];
        Vector3 empuje = transform.position - desde; empuje.y = 0f; empuje.Normalize();
        for (int i = 0; i < 10; i++)
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube);
            t.name = "Trozo"; t.layer = 2;           // no cuenta como suelo ni tapa la vista
            t.transform.position = transform.position + Vector3.Scale(tamano * 0.35f, Random.insideUnitSphere);
            t.transform.rotation = Random.rotation;
            t.transform.localScale = new Vector3(Random.Range(0.12f, 0.35f), Random.Range(0.04f, 0.1f), Random.Range(0.1f, 0.25f));
            t.GetComponent<Renderer>().sharedMaterial = mat;
            var col = t.GetComponent<Collider>();
            foreach (var j in jugador) if (j) Physics.IgnoreCollision(col, j);
            var rb = t.AddComponent<Rigidbody>(); rb.mass = 0.3f;
            rb.AddForce(empuje * Random.Range(2f, 5f) + Random.insideUnitSphere * 2f + Vector3.up * Random.Range(1.5f, 4f), ForceMode.VelocityChange);
            rb.AddTorque(Random.insideUnitSphere * 8f, ForceMode.VelocityChange);
            Destroy(t, Random.Range(3f, 5f));
        }
    }
}
