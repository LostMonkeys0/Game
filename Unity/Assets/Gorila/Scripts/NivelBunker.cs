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
    [Tooltip("La araña: el monstruo de las minas")]
    public GameObject prefabArana;
    [HideInInspector] public Vector3[] puntos = new Vector3[0];    // suelo al que se puede llegar (lo calcula MontarBunker)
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
        Recogible.Reiniciar();
        Nivel = Partida.Nivel;
        float k = Mathf.Clamp01(Nivel / 10f);

        // límites del mapa y puntos donde se puede caminar
        zona = new Bounds(mapa.position, Vector3.zero);
        foreach (var r in mapa.GetComponentsInChildren<Renderer>()) zona.Encapsulate(r.bounds);
        alturaInicio = puntoInicio ? puntoInicio.position.y : zona.max.y;
        // ni el monstruo ni la salida pueden caer dentro de una caja o un barril
        var cajas = new List<Bounds>();
        foreach (var r in FindObjectsByType<Rompible>()) { var b = r.Caja; b.Expand(new Vector3(1.6f, 1.5f, 1.6f)); cajas.Add(b); }
        foreach (var p in puntos)
        {
            if (cajas.Exists(b => b.Contains(p))) continue;
            todos.Add(p);
            if (p.y < alturaInicio - 2f) abajo.Add(p);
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
        Vida.Preparar();
        string titulo = Nivel <= 0 ? "THE BUNKER" : "LEVEL -" + Nivel;
        TextoHUD.Mostrar(titulo + "\n<size=40>UNDERGROUND BUNKER</size>" + (Nivel <= 0 && Partida.ETIQUETA != "" ? "\n<size=30>" + Partida.ETIQUETA + "</size>" : ""), new Color(0.9f, 0.9f, 0.85f), 3.5f);
    }

    // las luces del mapa (más de 300): algunas rotas (parpadean y chisporrotean), otras muertas; más abajo, peor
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
            lp.rota = !cercaInicio && (l.name.EndsWith("_F") || Random.value < pRota);      // _F: el mapa la quiere parpadeando
            lp.muerta = !cercaInicio && !lp.rota && Random.value < pMuerta;
        }
    }

    Color luzAmbiente;
    // en los apagones también baja la luz ambiente: se tiene que notar que se va la luz
    void Update()
    {
        RenderSettings.ambientLight = luzAmbiente * Mathf.Lerp(0.22f, 1f, LuzParpadeante.Energia);
        // si te caes fuera del mapa, vuelves al inicio del nivel (en PC lo hace ControlesPC)
        if (jugador && jugador.position.y < zona.min.y - 5f)
        {
            var rb = jugador.GetComponent<Rigidbody>();
            var mov = jugador.GetComponent<MovimientoBrazosVR>();
            if (rb && !rb.isKinematic) { ColocarJugador(); if (mov) mov.Recolocar(jugador.position); }
        }
    }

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

    // dos monstruos: uno en el laberinto y otro en las minas. Solo hay escaleras entre las dos zonas, así que cada uno se queda en la suya
    void CrearMonstruos()
    {
        if (prefabMonstruo == null) return;
        float corte = escaleraMinas ? escaleraMinas.GetComponent<Collider>().bounds.center.y : float.MinValue;
        Crear(abajo.FindAll(p => p.y > corte), 0, "", prefabMonstruo);
        Crear(abajo.FindAll(p => p.y <= corte), 1, "_minas", prefabArana ? prefabArana : prefabMonstruo);
    }

    void Crear(List<Vector3> lugares, int orden, string zonaNombre, GameObject prefab)
    {
        if (lugares.Count == 0) return;
        // tipos distintos, que cambian en cada nivel: Acechador, Chillón, Bruto, y vuelve a empezar (el de las minas va uno por delante)
        var tipo = (TipoMonstruo)((Mathf.Max(1, Nivel) - 1 + orden) % 3);
        // lejos de las escaleras: que no te lo encuentres nada más bajar
        var llegadas = new List<Vector3>();
        foreach (var c in mapa.GetComponentsInChildren<BoxCollider>())
            if (c.name.StartsWith("LADDERZONE")) llegadas.Add(new Vector3(c.bounds.center.x, lugares[0].y, c.bounds.center.z));
        Vector3 pos = lugares[0]; float mejor = -1f;
        for (int intento = 0; intento < 40 && mejor < 15f; intento++)
        {
            var p = lugares[Random.Range(0, lugares.Count)]; float d = float.MaxValue;
            foreach (var l in llegadas) d = Mathf.Min(d, Vector3.Distance(p, l));
            if (d > mejor) { mejor = d; pos = p; }
        }
        var m = Instantiate(prefab, pos, Quaternion.Euler(0f, Random.Range(0f, 360f), 0f));
        m.name = "Monstruo_" + tipo + zonaNombre;
        m.GetComponent<MonstruoIA>().Configurar(tipo, Partida.Dificultad(Mathf.Max(1, Nivel)));
    }

    /// Un punto de la misma planta que "desde" (los monstruos no usan las escaleras).
    public Vector3 PuntoAleatorio(Vector3 desde)
    {
        for (int i = 0; i < 60 && todos.Count > 0; i++)
        {
            var p = todos[Random.Range(0, todos.Count)];
            if (Mathf.Abs(p.y - desde.y) < 2.5f) return p;
        }
        return PuntoAleatorio();
    }

    public Vector3 PuntoAleatorio()
    {
        var lista = abajo.Count > 0 && Random.value < 0.8f ? abajo : todos;
        return lista.Count > 0 ? lista[Random.Range(0, lista.Count)] : transform.position;
    }
}
