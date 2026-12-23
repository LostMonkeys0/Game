// Cosas que se recogen: monedas escondidas por todo el mapa, y pilas y botiquines del laberinto. Giran, flotan y se cogen al pasar
// por encima o, en VR, también con la mano. El contador empieza de cero cada vez que se carga el nivel.
using System.Collections.Generic;
using UnityEngine;

public class Recogible : MonoBehaviour
{
    public static readonly List<Recogible> Todos = new List<Recogible>();
    static readonly Dictionary<string, int> cogidos = new Dictionary<string, int>(), total = new Dictionary<string, int>();

    public string tipo = "Coin";        // Key, Coin, Battery, Medkit
    public GameObject brillo;           // la luz pintada en el suelo: se va con el objeto

    static MovimientoBrazosVR jugador;
    Vector3 inicio;
    float fase;

    public static int Cogidos(string t) => cogidos.TryGetValue(t, out int n) ? n : 0;
    public static int Total(string t) => total.TryGetValue(t, out int n) ? n : 0;
    public static void Reiniciar() { cogidos.Clear(); total.Clear(); Todos.Clear(); jugador = null; }

    void Start()
    {
        inicio = transform.position; fase = Random.value * 6.28f;
        total[tipo] = Total(tipo) + 1; Todos.Add(this);
    }

    void OnDestroy() { Todos.Remove(this); }

    void Update()
    {
        if (!jugador) { jugador = FindAnyObjectByType<MovimientoBrazosVR>(); if (!jugador) return; }
        Vector3 cabeza = jugador.cabeza.position;
        if ((cabeza - inicio).sqrMagnitude > 900f) return;
        transform.Rotate(0f, 90f * Time.deltaTime, 0f, Space.World);
        transform.position = inicio + Vector3.up * Mathf.Sin(Time.time * 2f + fase) * 0.08f;
        if (Partida.Atrapado) return;
        // el cuerpo: de los pies a la cabeza
        Vector3 d = cabeza - inicio; d.y = 0f;
        bool cuerpo = d.sqrMagnitude < 0.36f && inicio.y > jugador.transform.position.y - 0.3f && inicio.y < cabeza.y + 0.4f;
        if (cuerpo || Mano(jugador.mandoIzquierdo) || Mano(jugador.mandoDerecho)) Coger();
    }

    bool Mano(Transform m) => m && m.gameObject.activeInHierarchy && (m.position - inicio).sqrMagnitude < 0.12f;

    void Coger()
    {
        int n = cogidos[tipo] = Cogidos(tipo) + 1;
        bool llave = tipo == "Key";
        Sonidos.Reproducir2D(Sonidos.Pitido, 0.35f, llave ? 1.2f : 1.7f);
        TextoHUD.Mostrar("\n\n\n<size=" + (llave ? 60 : 36) + ">" + tipo.ToUpper() + " " + n + "/" + Total(tipo) + "</size>", new Color(1f, 0.85f, 0.35f), llave ? 2.5f : 1.6f);
        if (tipo == "Medkit") Vida.Curar(Vida.BOTIQUIN);
        if (brillo) Destroy(brillo);
        Destroy(gameObject);
    }
}
