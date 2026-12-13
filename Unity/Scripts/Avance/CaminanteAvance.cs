// Solo para el video de avance: una cámara "jugador" que recorre el laberinto empujándose con
// las manos de gorila, mira alrededor, huye si un monstruo la persigue y mira al monstruo si la atrapa.
using System.Collections.Generic;
using UnityEngine;

public class CaminanteAvance : MonoBehaviour
{
    public float velocidad = 2.1f, velocidadHuida = 3.3f, alturaOjos = 1.4f, esperaInicial = 3f;
    public Transform manoIzquierda, manoDerecha;

    List<Vector3> camino;
    int idx = 1;
    bool huyendo;
    float yaw, pitch = 8f, t, proximoRuido, fase;
    Vector3 pos;

    void Start()
    {
        camino = new List<Vector3>(GeneradorNivel.Instancia.Camino);
        pos = camino[0];
        Vector3 d = camino[1] - camino[0];
        yaw = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        Aplicar(0f);
    }

    void Update()
    {
        float dt = Time.deltaTime;
        t += dt;

        MonstruoIA atacante = null, cazador = null;
        foreach (var m in MonstruoIA.Todos)
        {
            if (!m) continue;
            if (m.estado == MonstruoIA.Estado.Atacar) atacante = m;
            if (m.estado == MonstruoIA.Estado.Perseguir && (cazador == null ||
                Vector3.Distance(m.transform.position, pos) < Vector3.Distance(cazador.transform.position, pos))) cazador = m;
        }

        if (atacante)
        {
            // te atrapó: mirar a la cara del monstruo, con temblor
            Vector3 cara = atacante.transform.position + Vector3.up * 1.7f * atacante.transform.localScale.y;
            Mirar(cara, dt * 6f);
            Aplicar(0f);
            transform.position += Random.insideUnitSphere * 0.03f;
            Manos(0f, true);
            return;
        }

        if (!huyendo && cazador && Vector3.Distance(cazador.transform.position, pos) < 13f)
        {
            huyendo = true;
            idx = Mathf.Max(0, idx - 1);
        }

        float vel = 0f;
        if (t > esperaInicial)
        {
            Vector3 obj = camino[idx];
            Vector3 a = obj - pos; a.y = 0f;
            fase += dt * (huyendo ? 2.6f : 1.6f) * Mathf.PI;
            float empuje = 1f + 0.5f * Mathf.Sin(fase);       // se nota cada empujón de los brazos
            vel = (huyendo ? velocidadHuida : velocidad) * empuje;
            if (a.magnitude <= vel * dt + 0.05f)
            {
                pos = new Vector3(obj.x, pos.y, obj.z);
                idx = huyendo ? Mathf.Max(0, idx - 1) : Mathf.Min(camino.Count - 1, idx + 1);
            }
            else pos += a.normalized * vel * dt;

            if (Time.time >= proximoRuido)
            {
                proximoRuido = Time.time + (huyendo ? 0.38f : 0.62f);
                Ruido.Emitir(pos, huyendo ? 10f : 6f);
                Sonidos.Reproducir(Sonidos.Paso, pos + transform.forward * 0.5f, huyendo ? 0.4f : 0.22f, 1.7f, 10f);
            }

            // hacia dónde mira
            if (huyendo && cazador && (t % 2.6f) < 0.75f) Mirar(cazador.transform.position + Vector3.up * 1.5f, dt * 5f);
            else if (a.sqrMagnitude > 0.01f)
            {
                // mirar un poco por delante en el camino (en las esquinas ya gira hacia el siguiente pasillo)
                int sig = huyendo ? Mathf.Max(0, idx - 1) : Mathf.Min(camino.Count - 1, idx + 1);
                Vector3 b = camino[sig] - camino[idx]; b.y = 0f;
                float w = Mathf.Clamp01(1f - a.magnitude / 2.5f);
                Vector3 dir = Vector3.Lerp(a.normalized, b.sqrMagnitude > 0.01f ? b.normalized : a.normalized, w * 0.8f);
                float objetivoYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg + (huyendo ? 0f : 14f * Mathf.Sin(t * 0.7f));
                yaw = Mathf.LerpAngle(yaw, objetivoYaw, dt * 3f);
                pitch = Mathf.Lerp(pitch, 8f + 4f * Mathf.Sin(t * 0.5f), dt * 2f);
            }
        }
        else
        {
            // al principio mira alrededor
            yaw += Mathf.Sin(t * 1.3f) * dt * 25f;
        }
        Aplicar(vel);
        Manos(vel, false);
    }

    void Mirar(Vector3 punto, float k)
    {
        Vector3 d = punto - transform.position;
        float y = Mathf.Atan2(d.x, d.z) * Mathf.Rad2Deg;
        float p = -Mathf.Atan2(d.y, new Vector2(d.x, d.z).magnitude) * Mathf.Rad2Deg;
        yaw = Mathf.LerpAngle(yaw, y, k); pitch = Mathf.Lerp(pitch, p, k);
    }

    void Aplicar(float vel)
    {
        float bob = vel > 0.1f ? 0.05f * Mathf.Sin(fase * 2f) : 0.01f * Mathf.Sin(t * 1.5f);
        transform.SetPositionAndRotation(new Vector3(pos.x, alturaOjos + bob, pos.z),
                                         Quaternion.Euler(pitch, yaw, Mathf.Sin(fase) * (vel > 0.1f ? 2f : 0f)));
    }

    // manos de gorila: se apoyan delante y empujan hacia atrás, alternando
    void Manos(float vel, bool quieto)
    {
        for (int i = 0; i < 2; i++)
        {
            var mano = i == 0 ? manoIzquierda : manoDerecha;
            if (!mano) continue;
            float lado = i == 0 ? -1f : 1f;
            float f = fase + (i == 0 ? 0f : Mathf.PI);
            float c = Mathf.Cos(f), s = Mathf.Sin(f);
            Vector3 lp = quieto ? new Vector3(lado * 0.5f, -0.8f, 0.35f)
                       : vel > 0.1f ? new Vector3(lado * 0.4f, -0.85f + 0.15f * Mathf.Max(0f, s), 0.5f + 0.25f * c)
                       : new Vector3(lado * 0.4f, -0.8f + 0.02f * Mathf.Sin(t * 2f + i), 0.55f);
            mano.localScale = Vector3.one * 0.8f;
            mano.localPosition = lp;
            // (-90,0,0) = dedos hacia delante, como en los mandos; luego se inclinan hacia el suelo
            mano.localRotation = Quaternion.Euler(quieto ? 5f : 35f - 10f * c, lado * 12f, 0f) * Quaternion.Euler(-90f, 0f, 0f);
        }
    }
}
