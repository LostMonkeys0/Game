// Nivel hecho a mano: el búnker subterráneo (búnker, laberinto de alcantarillas y minas).
// Es todo el juego: cada salida vuelve a cargar el búnker, más oscuro y más difícil.
// Pone al jugador en el SPAWN, convierte las luces del mapa en luces que fallan,
// crea los monstruos en el laberinto y las minas y la SALIDA al fondo de las minas.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public class NivelBunker : MonoBehaviour
{
    public static NivelBunker Instancia;

    public Transform mapa, jugador, puntoInicio, escaleraMinas;
    public GameObject prefabMonstruo;
    public Material salida;
    public UnityEngine.Rendering.VolumeProfile perfilImagen;

    public int Nivel { get; private set; }
    Bounds zona;            // todo el mapa
    float alturaInicio;     // altura del suelo del búnker
    readonly List<Vector3> abajo = new List<Vector3>();   // puntos de NavMesh en el laberinto y las minas
    readonly List<Vector3> todos = new List<Vector3>();

    void Awake()
    {
        Instancia = this;
        Partida.Atrapado = false;
        LuzParpadeante.Energia = 1f;
        Sonidos.Mudo = false;
        Sonidos.Preparar();
        MonstruoIA.Todos.Clear();
        Nivel = Partida.Nivel;
        float k = Mathf.Clamp01(Nivel / 10f);

        // límites del mapa y puntos donde se puede caminar
        zona = new Bounds(mapa.position, Vector3.zero);
        foreach (var r in mapa.GetComponentsInChildren<Renderer>()) zona.Encapsulate(r.bounds);
        alturaInicio = puntoInicio ? puntoInicio.position.y : zona.max.y;
        var rnd = new System.Random(System.Environment.TickCount);
        // ni el monstruo ni la salida pueden caer dentro de una caja o un barril
        var cajas = new List<Bounds>();
        foreach (var r in FindObjectsByType<Rompible>()) { var b = r.Caja; b.Expand(new Vector3(1.6f, 1.5f, 1.6f)); cajas.Add(b); }
        for (int i = 0; i < 4000 && todos.Count < 600; i++)
        {
            var p = new Vector3(Mathf.Lerp(zona.min.x, zona.max.x, (float)rnd.NextDouble()),
                                Mathf.Lerp(zona.min.y, zona.max.y, (float)rnd.NextDouble()),
                                Mathf.Lerp(zona.min.z, zona.max.z, (float)rnd.NextDouble()));
            if (!NavMesh.SamplePosition(p, out var hit, 2.5f, NavMesh.AllAreas)) continue;
            if (cajas.Exists(b => b.Contains(hit.position))) continue;
            todos.Add(hit.position);
            if (hit.position.y < alturaInicio - 2f) abajo.Add(hit.position);
        }

        Luces(k);
        Ambiente(k);
        if (perfilImagen)
        {
            var vol = gameObject.AddComponent<UnityEngine.Rendering.Volume>();
            vol.isGlobal = true; vol.sharedProfile = perfilImagen;
        }
        ColocarJugador();
        CrearSalida();
        CrearMonstruos();
        if (!GetComponent<GestorApagones>()) gameObject.AddComponent<GestorApagones>();
        if (!FindAnyObjectByType<GestorMusica>()) gameObject.AddComponent<GestorMusica>();
    }

    void Start()
    {
        string titulo = Nivel <= 0 ? "THE BUNKER" : "LEVEL -" + Nivel;
        TextoHUD.Mostrar(titulo + "\n<size=40>UNDERGROUND BUNKER</size>" + (Nivel <= 0 && Partida.ETIQUETA != "" ? "\n<size=30>" + Partida.ETIQUETA + "</size>" : ""), new Color(0.9f, 0.9f, 0.85f), 3.5f);
    }

    // las 256 luces del mapa: algunas rotas (parpadean y chisporrotean), otras muertas; más abajo, peor
    void Luces(float k)
    {
        var luces = mapa.GetComponentsInChildren<Light>();
        float pRota = Mathf.Lerp(0.12f, 0.5f, k), pMuerta = Mathf.Lerp(0.03f, 0.3f, k);
        foreach (var l in luces)
        {
            l.shadows = Application.isMobilePlatform ? LightShadows.None : l.shadows;
            if (Application.isMobilePlatform) l.range = Mathf.Min(l.range, 9f);
            var lp = l.gameObject.AddComponent<LuzParpadeante>();
            lp.luz = l;
            bool cercaInicio = puntoInicio && Vector3.Distance(l.transform.position, puntoInicio.position) < 6f;
            lp.rota = !cercaInicio && Random.value < pRota;
            lp.muerta = !cercaInicio && !lp.rota && Random.value < pMuerta;
        }
    }

    Color luzAmbiente;
    // en los apagones también baja la luz ambiente: se tiene que notar que se va la luz
    void Update() => RenderSettings.ambientLight = luzAmbiente * Mathf.Lerp(0.22f, 1f, LuzParpadeante.Energia);

    void Ambiente(float k)
    {
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = luzAmbiente = Color.Lerp(new Color(0.26f, 0.26f, 0.28f), new Color(0.12f, 0.12f, 0.135f), k);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = new Color(0.015f, 0.015f, 0.018f);
        RenderSettings.fogDensity = Mathf.Lerp(0.015f, 0.04f, k);
        RenderSettings.skybox = null;
    }

    void ColocarJugador()
    {
        if (jugador == null || puntoInicio == null) return;
        Vector3 p = puntoInicio.position + Vector3.up * 0.05f;
        if (NavMesh.SamplePosition(puntoInicio.position, out var hit, 2f, NavMesh.AllAreas)) p = hit.position + Vector3.up * 0.05f;
        Vector3 mira = puntoInicio.forward; mira.y = 0f;
        jugador.SetPositionAndRotation(p, Quaternion.LookRotation(mira.sqrMagnitude > 0.01f ? mira : Vector3.forward));
        var rb = jugador.GetComponent<Rigidbody>();
        if (rb) { rb.position = jugador.position; rb.rotation = jugador.rotation; }
    }

    // la salida: el punto de las minas más lejos de la escalera por la que se baja
    void CrearSalida()
    {
        Vector3 desde = escaleraMinas ? escaleraMinas.position : (puntoInicio ? puntoInicio.position : zona.center);
        float suelo = float.MaxValue;
        foreach (var p in abajo) suelo = Mathf.Min(suelo, p.y);
        Vector3 mejor = desde; float mejorD = -1f;
        foreach (var p in abajo)
        {
            if (p.y > suelo + 3f) continue;           // solo lo más hondo (las minas)
            float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(desde.x, desde.z));
            if (d > mejorD) { mejorD = d; mejor = p; }
        }

        var go = new GameObject("SALIDA");
        go.transform.SetParent(transform, false);
        go.transform.position = mejor;
        var tapa = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(tapa.GetComponent<Collider>());
        tapa.name = "Escotilla";
        tapa.transform.SetParent(go.transform, false);
        tapa.transform.localPosition = Vector3.up * 0.03f;
        tapa.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        tapa.transform.localScale = new Vector3(1.6f, 1.6f, 1f);
        if (salida) tapa.GetComponent<Renderer>().sharedMaterial = salida;

        var luz = new GameObject("Luz salida").AddComponent<Light>();
        luz.transform.SetParent(go.transform, false);
        luz.transform.localPosition = Vector3.up * 1.6f;
        luz.type = LightType.Point; luz.color = new Color(0.3f, 1f, 0.4f); luz.range = 6f; luz.intensity = 2.5f;

        var cartel = TextoHUD.CrearTexto(go.transform, "EXIT ▼\nLEVEL -" + (Nivel + 1), new Color(0.4f, 1f, 0.5f), 60);
        cartel.transform.localPosition = Vector3.up * 2.2f;

        var col = go.AddComponent<BoxCollider>();
        col.isTrigger = true; col.size = new Vector3(1.6f, 2f, 1.6f); col.center = Vector3.up;
        go.AddComponent<SalidaNivel>();
    }

    void CrearMonstruos()
    {
        if (prefabMonstruo == null) return;
        var lugares = abajo.Count > 0 ? new List<Vector3>(abajo) : new List<Vector3>(todos);
        if (lugares.Count == 0) return;
        const int cantidad = 1;   // solo un monstruo por nivel
        Vector3 inicio = puntoInicio ? puntoInicio.position : Vector3.zero;
        for (int i = 0; i < cantidad; i++)
        {
            // un monstruo distinto en cada nivel: 1 Acechador, 2 Chillón, 3 Bruto, y vuelve a empezar
            var tipo = (TipoMonstruo)((Mathf.Max(1, Nivel) - 1 + i) % 3);
            Vector3 pos = lugares[0];
            for (int intento = 0; intento < 30; intento++)
            {
                pos = lugares[Random.Range(0, lugares.Count)];
                if (Vector3.Distance(pos, inicio) > 15f) break;
            }
            var m = Instantiate(prefabMonstruo, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
            m.name = "Monstruo_" + tipo;
            m.GetComponent<MonstruoIA>().Configurar(tipo, Partida.Dificultad(Mathf.Max(1, Nivel)));
        }
    }

    public Vector3 PuntoAleatorio()
    {
        var lista = abajo.Count > 0 && Random.value < 0.8f ? abajo : todos;
        return lista.Count > 0 ? lista[Random.Range(0, lista.Count)] : transform.position;
    }
}
