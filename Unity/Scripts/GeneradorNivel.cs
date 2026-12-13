// Genera un nivel nuevo cada vez: laberinto con cajas, barriles y tuberías, luces que fallan,
// una SALIDA que baja al siguiente nivel y monstruos. Cuanto más bajas: laberinto más grande,
// más oscuro, más niebla, más luces rotas, más monstruos y más rápidos.
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.UI;

[System.Serializable]
public class TemaNivel
{
    public string nombre = "Pasillos";
    public Material pared, suelo;
    public Color luz = new Color(1f, 0.95f, 0.85f);
    public Color niebla = new Color(0.02f, 0.02f, 0.02f);
}

public class GeneradorNivel : MonoBehaviour
{
    public static GeneradorNivel Instancia;
    public const float CELDA = 3f, ALTO = 3.2f, GROSOR = 0.3f;
    const int TROZO = 3;   // celdas por trozo de malla (para que cada trozo reciba sus luces cercanas)

    [Header("Materiales")]
    public TemaNivel[] temas;
    public Material techo, madera, metal, lamparaEncendida, lamparaApagada, salida;

    [Header("Personajes")]
    public GameObject prefabMonstruo;
    [Tooltip("Raíz del jugador VR (XR Origin). Se coloca en el inicio.")]
    public Transform jugador;

    [Header("Opciones")]
    [Tooltip("Mayor que 0: usa este nivel en vez del de la partida")]
    public int nivelForzado = 0;
    [Tooltip("0 = laberinto distinto cada vez")]
    public int semilla = 0;
    [Tooltip("Para el video de avance: un monstruo sale al encuentro por el camino")]
    public bool modoAvance;

    public int Nivel { get; private set; }
    public int Tam { get; private set; }
    public TemaNivel Tema { get; private set; }
    public Vector3 Inicio { get; private set; }
    public Vector3 Salida { get; private set; }
    public readonly List<Vector3> Camino = new List<Vector3>();

    bool[,] paredE, paredN;      // pared al este / al norte de cada celda
    int[,] dist; Vector2Int[,] padre;
    System.Random rnd;
    Transform geo;

    // ------------------------------------------------------------------ arranque
    void Awake()
    {
        Instancia = this;
        Partida.Atrapado = false;
        LuzParpadeante.Energia = 1f;
        MonstruoIA.Todos.Clear();

        Nivel = nivelForzado > 0 ? nivelForzado : Mathf.Max(1, Partida.Nivel);
        rnd = new System.Random(semilla != 0 ? semilla : System.Environment.TickCount);
        Tam = Mathf.Min(7 + 2 * Nivel, 23);
        Tema = temas != null && temas.Length > 0 ? temas[(Nivel - 1) % temas.Length] : new TemaNivel();

        CrearLaberinto();
        CalcularDistancias();
        ConstruirGeometria();
        ConstruirLuces();
        ConstruirSalida();
        Ambiente();

        var sup = geo.gameObject.AddComponent<NavMeshSurface>();
        sup.collectObjects = CollectObjects.Children;
        sup.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        sup.BuildNavMesh();

        ColocarJugador();
        CrearMonstruos();

        if (!GetComponent<GestorApagones>()) gameObject.AddComponent<GestorApagones>();
        if (!FindAnyObjectByType<GestorMusica>()) gameObject.AddComponent<GestorMusica>();
    }

    void Start()
    {
        TextoHUD.Mostrar("NIVEL -" + Nivel + "\n<size=40>" + Tema.nombre.ToUpper() + "</size>", new Color(0.9f, 0.9f, 0.85f), 3.5f);
    }

    float Azar() => (float)rnd.NextDouble();
    float Azar(float a, float b) => a + (b - a) * Azar();
    public Vector3 Centro(int x, int z) => new Vector3((x + 0.5f) * CELDA, 0f, (z + 0.5f) * CELDA);

    // ------------------------------------------------------------------ laberinto
    void CrearLaberinto()
    {
        int n = Tam;
        paredE = new bool[n, n]; paredN = new bool[n, n];
        for (int x = 0; x < n; x++) for (int z = 0; z < n; z++) { paredE[x, z] = true; paredN[x, z] = true; }

        var visto = new bool[n, n];
        var pila = new Stack<Vector2Int>();
        pila.Push(Vector2Int.zero); visto[0, 0] = true;
        var vecinos = new List<Vector2Int>(4);
        while (pila.Count > 0)
        {
            var c = pila.Peek();
            vecinos.Clear();
            foreach (var d in DIRS)
            {
                var v = c + d;
                if (v.x >= 0 && v.y >= 0 && v.x < n && v.y < n && !visto[v.x, v.y]) vecinos.Add(v);
            }
            if (vecinos.Count == 0) { pila.Pop(); continue; }
            var sig = vecinos[rnd.Next(vecinos.Count)];
            Abrir(c, sig - c);
            visto[sig.x, sig.y] = true;
            pila.Push(sig);
        }

        // abrir algunos huecos extra: así hay vueltas y los monstruos pueden rodearte
        int extra = Mathf.RoundToInt(n * n * 0.07f);
        for (int i = 0; i < extra; i++)
        {
            var c = new Vector2Int(rnd.Next(n), rnd.Next(n));
            var d = DIRS[rnd.Next(4)];
            var v = c + d;
            if (v.x >= 0 && v.y >= 0 && v.x < n && v.y < n) Abrir(c, d);
        }
    }

    static readonly Vector2Int[] DIRS = { Vector2Int.right, Vector2Int.left, Vector2Int.up, Vector2Int.down };

    void Abrir(Vector2Int c, Vector2Int d)
    {
        if (d.x == 1) paredE[c.x, c.y] = false;
        else if (d.x == -1) paredE[c.x - 1, c.y] = false;
        else if (d.y == 1) paredN[c.x, c.y] = false;
        else paredN[c.x, c.y - 1] = false;
    }

    bool Abierto(Vector2Int c, Vector2Int d)
    {
        var v = c + d;
        if (v.x < 0 || v.y < 0 || v.x >= Tam || v.y >= Tam) return false;
        if (d.x == 1) return !paredE[c.x, c.y];
        if (d.x == -1) return !paredE[v.x, v.y];
        if (d.y == 1) return !paredN[c.x, c.y];
        return !paredN[v.x, v.y];
    }

    Vector2Int celdaSalida;

    void CalcularDistancias()
    {
        int n = Tam;
        dist = new int[n, n]; padre = new Vector2Int[n, n];
        for (int x = 0; x < n; x++) for (int z = 0; z < n; z++) dist[x, z] = -1;
        var cola = new Queue<Vector2Int>();
        cola.Enqueue(Vector2Int.zero); dist[0, 0] = 0;
        celdaSalida = Vector2Int.zero;
        while (cola.Count > 0)
        {
            var c = cola.Dequeue();
            if (dist[c.x, c.y] > dist[celdaSalida.x, celdaSalida.y]) celdaSalida = c;
            foreach (var d in DIRS)
                if (Abierto(c, d))
                {
                    var v = c + d;
                    if (dist[v.x, v.y] >= 0) continue;
                    dist[v.x, v.y] = dist[c.x, c.y] + 1; padre[v.x, v.y] = c;
                    cola.Enqueue(v);
                }
        }
        Inicio = Centro(0, 0);
        Salida = Centro(celdaSalida.x, celdaSalida.y);

        Camino.Clear();
        var p = celdaSalida;
        while (p != Vector2Int.zero) { Camino.Add(Centro(p.x, p.y)); p = padre[p.x, p.y]; }
        Camino.Add(Inicio);
        Camino.Reverse();
    }

    // ------------------------------------------------------------------ geometría
    // submallas: 0 pared, 1 suelo, 2 techo, 3 madera, 4 metal
    void ConstruirGeometria()
    {
        geo = new GameObject("Geometria").transform;
        geo.SetParent(transform, false);
        var mats = new[] { Tema.pared, Tema.suelo, techo, madera, metal };
        int trozos = Mathf.CeilToInt(Tam / (float)TROZO);

        for (int tx = 0; tx < trozos; tx++)
            for (int tz = 0; tz < trozos; tz++)
            {
                var m = new Malla(5);
                for (int x = tx * TROZO; x < Mathf.Min(Tam, (tx + 1) * TROZO); x++)
                    for (int z = tz * TROZO; z < Mathf.Min(Tam, (tz + 1) * TROZO); z++)
                        Celda(m, x, z);

                var go = new GameObject($"Trozo_{tx}_{tz}");
                go.transform.SetParent(geo, false);
                go.isStatic = true;
                var malla = m.Crear();
                go.AddComponent<MeshFilter>().sharedMesh = malla;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterials = mats;
                go.AddComponent<MeshCollider>().sharedMesh = malla;
            }
    }

    void Celda(Malla m, int x, int z)
    {
        Vector3 c = Centro(x, z);
        float h = CELDA * 0.5f;
        // suelo y techo
        m.Cara(1, c, Vector3.up, Vector3.right, Vector3.forward, h, h, true, 1f / 3f);
        m.Cara(2, c + Vector3.up * ALTO, Vector3.down, Vector3.right, Vector3.back, h, h, true, 1f / 3f);

        // paredes (solo los lados, sin tapas: así el NavMesh no sale encima)
        var alto = new Vector3(0f, ALTO * 0.5f, 0f);
        if (paredE[x, z]) m.Caja(0, new Vector3((x + 1) * CELDA, 0f, c.z) + alto, new Vector3(GROSOR, ALTO, CELDA + GROSOR), Quaternion.identity, false, true, 1f / 3f);
        if (paredN[x, z]) m.Caja(0, new Vector3(c.x, 0f, (z + 1) * CELDA) + alto, new Vector3(CELDA + GROSOR, ALTO, GROSOR), Quaternion.identity, false, true, 1f / 3f);
        if (x == 0) m.Caja(0, new Vector3(0f, 0f, c.z) + alto, new Vector3(GROSOR, ALTO, CELDA + GROSOR), Quaternion.identity, false, true, 1f / 3f);
        if (z == 0) m.Caja(0, new Vector3(c.x, 0f, 0f) + alto, new Vector3(CELDA + GROSOR, ALTO, GROSOR), Quaternion.identity, false, true, 1f / 3f);

        Detalles(m, x, z, c);
    }

    // cajas, barriles y tuberías
    void Detalles(Malla m, int x, int z, Vector3 c)
    {
        var celda = new Vector2Int(x, z);
        if (celda == Vector2Int.zero || celda == celdaSalida) return;
        float borde = CELDA * 0.5f - GROSOR * 0.5f;
        var esquinas = new List<Vector2> { new Vector2(1, 1), new Vector2(-1, 1), new Vector2(1, -1), new Vector2(-1, -1) };

        // montón de cajas en una esquina
        if (Azar() < 0.28f)
        {
            int i = rnd.Next(esquinas.Count); var e = esquinas[i]; esquinas.RemoveAt(i);
            float y = 0f;
            int pisos = 1 + rnd.Next(Nivel >= 3 ? 3 : 2);
            for (int p = 0; p < pisos; p++)
            {
                float s = Azar(0.55f, 0.85f) * (p == 0 ? 1f : 0.85f);
                var pos = c + new Vector3(e.x * (borde - s * 0.5f - 0.05f), y + s * 0.5f, e.y * (borde - s * 0.5f - 0.05f));
                m.Caja(3, pos, Vector3.one * s, Quaternion.Euler(0f, Azar(-18f, 18f), 0f), true, false, s / 1.2f);
                y += s;
            }
            // a veces una caja pequeña caída al lado
            if (Azar() < 0.35f)
            {
                float s = Azar(0.35f, 0.5f);
                var pos = c + new Vector3(e.x * (borde - 1.0f), s * 0.5f, e.y * (borde - s * 0.5f - 0.05f));
                m.Caja(3, pos, Vector3.one * s, Quaternion.Euler(0f, Azar(0f, 90f), 0f), true, false, s / 1.2f);
            }
        }
        // barril
        if (Azar() < 0.14f && esquinas.Count > 0)
        {
            var e = esquinas[rnd.Next(esquinas.Count)];
            var pos = c + new Vector3(e.x * (borde - 0.4f), 0.45f, e.y * (borde - 0.4f));
            m.Cilindro(4, pos, Vector3.up, 0.3f, 0.9f, 14, true);
        }
        // tuberías por el techo pegadas a una pared
        if (paredN[x, z] && Azar() < 0.4f)
            m.Cilindro(4, new Vector3(c.x, ALTO - 0.28f, (z + 1) * CELDA - GROSOR * 0.5f - 0.13f), Vector3.right, 0.09f, CELDA, 10, false);
        if (paredE[x, z] && Azar() < 0.3f)
            m.Cilindro(4, new Vector3((x + 1) * CELDA - GROSOR * 0.5f - 0.13f, ALTO - 0.45f, c.z), Vector3.forward, 0.07f, CELDA, 10, false);
    }

    // ------------------------------------------------------------------ luces
    void ConstruirLuces()
    {
        var raiz = new GameObject("Luces").transform; raiz.SetParent(transform, false);
        float pLuz = Mathf.Lerp(0.42f, 0.22f, (Nivel - 1) / 6f);
        float pRota = Mathf.Min(0.15f + 0.08f * (Nivel - 1), 0.6f);
        float pMuerta = Mathf.Min(0.04f * (Nivel - 1), 0.3f);
        for (int x = 0; x < Tam; x++)
            for (int z = 0; z < Tam; z++)
            {
                bool inicio = x == 0 && z == 0;
                if (!inicio && Azar() > pLuz) continue;
                var go = new GameObject("Luz");
                go.transform.SetParent(raiz, false);
                go.transform.position = Centro(x, z) + Vector3.up * (ALTO - 0.35f);
                var luz = go.AddComponent<Light>();
                luz.type = LightType.Point; luz.range = 7f; luz.intensity = 2.2f; luz.color = Tema.luz;
                luz.shadows = LightShadows.None;

                var tubo = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(tubo.GetComponent<Collider>());
                tubo.name = "Lampara";
                tubo.transform.SetParent(go.transform, false);
                tubo.transform.position = Centro(x, z) + Vector3.up * (ALTO - 0.01f);
                tubo.transform.rotation = Quaternion.Euler(-90f, Azar() < 0.5f ? 0f : 90f, 0f);
                tubo.transform.localScale = new Vector3(1.1f, 0.22f, 1f);

                var lp = go.AddComponent<LuzParpadeante>();
                lp.luz = luz; lp.lampara = tubo.GetComponent<Renderer>();
                lp.encendida = lamparaEncendida; lp.apagada = lamparaApagada;
                lp.rota = !inicio && Azar() < pRota;
                lp.muerta = !inicio && !lp.rota && Azar() < pMuerta;
            }
    }

    void ConstruirSalida()
    {
        var go = new GameObject("SALIDA");
        go.transform.SetParent(transform, false);
        go.transform.position = Salida;

        var tapa = GameObject.CreatePrimitive(PrimitiveType.Quad);
        Destroy(tapa.GetComponent<Collider>());
        tapa.name = "Escotilla";
        tapa.transform.SetParent(go.transform, false);
        tapa.transform.localPosition = new Vector3(0f, 0.015f, 0f);
        tapa.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        tapa.transform.localScale = Vector3.one * 1.8f;
        if (salida) tapa.GetComponent<Renderer>().sharedMaterial = salida;

        var luz = new GameObject("Luz salida").AddComponent<Light>();
        luz.transform.SetParent(go.transform, false);
        luz.transform.localPosition = new Vector3(0f, 2.2f, 0f);
        luz.type = LightType.Point; luz.color = new Color(0.25f, 1f, 0.35f); luz.range = 6f; luz.intensity = 2.5f;
        luz.shadows = LightShadows.None;

        // cartel colgado mirando hacia donde llegas
        var p = padre[celdaSalida.x, celdaSalida.y];
        Vector3 haciaTi = (Centro(p.x, p.y) - Salida).normalized;
        var cartel = CrearTexto(go.transform, "SALIDA  ▼\n<size=38>NIVEL -" + (Nivel + 1) + "</size>", new Color(0.3f, 1f, 0.4f), 70);
        cartel.transform.localPosition = new Vector3(0f, 2.45f, 0f) - haciaTi * 0.2f;
        cartel.transform.rotation = Quaternion.LookRotation(-haciaTi);
        cartel.transform.localScale = Vector3.one * 0.004f;

        var t = go.AddComponent<BoxCollider>();
        t.isTrigger = true; t.center = new Vector3(0f, 1.2f, 0f); t.size = new Vector3(1.8f, 2.4f, 1.8f);
        go.AddComponent<SalidaNivel>();
    }

    public static Canvas CrearTexto(Transform padre, string texto, Color color, int tamano)
    {
        var go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(padre, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 300f);
        var txt = new GameObject("T", typeof(RectTransform)).AddComponent<Text>();
        txt.transform.SetParent(go.transform, false);
        var rt = (RectTransform)txt.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = tamano; txt.alignment = TextAnchor.MiddleCenter; txt.color = color; txt.supportRichText = true;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow; txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.text = texto;
        var sombra = txt.gameObject.AddComponent<Outline>(); sombra.effectColor = new Color(0f, 0f, 0f, 0.8f); sombra.effectDistance = new Vector2(3f, -3f);
        return canvas;
    }

    void Ambiente()
    {
        float k = Mathf.Clamp01((Nivel - 1) / 6f);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = Color.Lerp(new Color(0.16f, 0.16f, 0.17f), new Color(0.035f, 0.03f, 0.035f), k);
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Tema.niebla;
        RenderSettings.fogDensity = Mathf.Lerp(0.045f, 0.1f, k);
        RenderSettings.skybox = null;
    }

    // ------------------------------------------------------------------ personajes
    void ColocarJugador()
    {
        if (jugador == null) return;
        Vector3 mira = Camino.Count > 1 ? Camino[1] - Camino[0] : Vector3.forward;
        jugador.SetPositionAndRotation(Inicio + Vector3.up * 0.05f, Quaternion.LookRotation(mira));
        var rb = jugador.GetComponent<Rigidbody>();
        if (rb) { rb.position = jugador.position; rb.rotation = jugador.rotation; }
    }

    void CrearMonstruos()
    {
        if (prefabMonstruo == null) return;
        int cantidad = Mathf.Min(1 + Nivel / 2, 5);
        int maxD = dist[celdaSalida.x, celdaSalida.y];
        var lejos = new List<Vector2Int>();
        for (int x = 0; x < Tam; x++)
            for (int z = 0; z < Tam; z++)
                if (dist[x, z] >= maxD * 0.45f && new Vector2Int(x, z) != celdaSalida) lejos.Add(new Vector2Int(x, z));

        for (int i = 0; i < cantidad; i++)
        {
            var tipo = i == 0 ? TipoMonstruo.Acechador : i == 1 ? TipoMonstruo.Chillon : i == 2 ? TipoMonstruo.Bruto : (TipoMonstruo)rnd.Next(3);
            Vector3 pos;
            if (modoAvance && i == 0) pos = Camino[Mathf.Clamp(17, 1, Camino.Count - 2)];
            else if (lejos.Count > 0) { int k = rnd.Next(lejos.Count); pos = Centro(lejos[k].x, lejos[k].y); lejos.RemoveAt(k); }
            else pos = PuntoAleatorio();

            if (NavMesh.SamplePosition(pos, out var hit, 2f, NavMesh.AllAreas)) pos = hit.position;
            var m = Instantiate(prefabMonstruo, pos, Quaternion.Euler(0f, Azar(0f, 360f), 0f));
            m.name = "Monstruo_" + tipo;
            var ia = m.GetComponent<MonstruoIA>();
            ia.Configurar(tipo, Partida.Dificultad(Nivel));
            if (modoAvance && i == 0) { ia.rugirAlEmpezar = false; ia.destinoInicial = Inicio; }
            else if (modoAvance) ia.rugirAlEmpezar = false;
        }
    }

    public Vector3 PuntoAleatorio()
    {
        var p = Centro(Random.Range(0, Tam), Random.Range(0, Tam));
        return NavMesh.SamplePosition(p, out var hit, 2f, NavMesh.AllAreas) ? hit.position : p;
    }
}

// ---------------------------------------------------------------------- constructor de mallas
class Malla
{
    readonly List<Vector3> v = new List<Vector3>();
    readonly List<Vector3> n = new List<Vector3>();
    readonly List<Vector2> uv = new List<Vector2>();
    readonly List<int>[] tris;

    public Malla(int submallas)
    {
        tris = new List<int>[submallas];
        for (int i = 0; i < submallas; i++) tris[i] = new List<int>();
    }

    /// Cara rectangular. u x v = -normal (orden de Unity). uvMundo: textura pegada al mundo (las paredes casan).
    public void Cara(int s, Vector3 c, Vector3 normal, Vector3 u, Vector3 vv, float hu, float hv, bool uvMundo, float escala)
    {
        int b = v.Count;
        Vector3[] p = { c - u * hu - vv * hv, c - u * hu + vv * hv, c + u * hu + vv * hv, c + u * hu - vv * hv };
        Vector2[] l = { new Vector2(0, 0), new Vector2(0, 1), new Vector2(1, 1), new Vector2(1, 0) };
        for (int i = 0; i < 4; i++)
        {
            v.Add(p[i]); n.Add(normal);
            uv.Add(uvMundo ? new Vector2(Vector3.Dot(p[i], u), Vector3.Dot(p[i], vv)) * escala
                           : new Vector2(l[i].x * hu * 2f, l[i].y * hv * 2f) * escala);
        }
        tris[s].AddRange(new[] { b, b + 1, b + 2, b, b + 2, b + 3 });
    }

    public void Caja(int s, Vector3 c, Vector3 tam, Quaternion rot, bool tapas, bool uvMundo, float escala)
    {
        Vector3 h = tam * 0.5f;
        Vector3 X = rot * Vector3.right, Y = rot * Vector3.up, Z = rot * Vector3.forward;
        Cara(s, c + X * h.x, X, Z, Y, h.z, h.y, uvMundo, escala);
        Cara(s, c - X * h.x, -X, -Z, Y, h.z, h.y, uvMundo, escala);
        Cara(s, c + Z * h.z, Z, -X, Y, h.x, h.y, uvMundo, escala);
        Cara(s, c - Z * h.z, -Z, X, Y, h.x, h.y, uvMundo, escala);
        if (tapas)
        {
            Cara(s, c + Y * h.y, Y, X, Z, h.x, h.z, uvMundo, escala);
            Cara(s, c - Y * h.y, -Y, X, -Z, h.x, h.z, uvMundo, escala);
        }
    }

    public void Cilindro(int s, Vector3 c, Vector3 eje, float radio, float largo, int lados, bool tapas)
    {
        eje.Normalize();
        Vector3 a = Vector3.Cross(eje, Mathf.Abs(eje.y) > 0.9f ? Vector3.right : Vector3.up).normalized;
        Vector3 bb = Vector3.Cross(eje, a);
        Vector3 ini = c - eje * largo * 0.5f, fin = c + eje * largo * 0.5f;
        int b0 = v.Count;
        for (int i = 0; i <= lados; i++)
        {
            float ang = i * Mathf.PI * 2f / lados;
            Vector3 d = a * Mathf.Cos(ang) + bb * Mathf.Sin(ang);
            v.Add(ini + d * radio); n.Add(d); uv.Add(new Vector2(i / (float)lados * 2f, 0f));
            v.Add(fin + d * radio); n.Add(d); uv.Add(new Vector2(i / (float)lados * 2f, largo / 1.5f));
        }
        for (int i = 0; i < lados; i++)
        {
            int k = b0 + i * 2;
            tris[s].AddRange(new[] { k, k + 2, k + 1, k + 1, k + 2, k + 3 });
        }
        // en Unity la cara se ve si (B-A)x(C-A) apunta hacia fuera: si no, se da la vuelta
        Vector3 n0 = Vector3.Cross(v[b0 + 2] - v[b0], v[b0 + 1] - v[b0]);
        if (Vector3.Dot(n0, n[b0]) < 0f)
        {
            var t = tris[s];
            for (int i = t.Count - lados * 6; i < t.Count; i += 3) { int tmp = t[i + 1]; t[i + 1] = t[i + 2]; t[i + 2] = tmp; }
        }
        if (!tapas) return;
        foreach (var (centro, normal) in new[] { (fin, eje), (ini, -eje) })
        {
            int bc = v.Count;
            v.Add(centro); n.Add(normal); uv.Add(new Vector2(0.5f, 0.5f));
            for (int i = 0; i <= lados; i++)
            {
                float ang = i * Mathf.PI * 2f / lados;
                Vector3 d = a * Mathf.Cos(ang) + bb * Mathf.Sin(ang);
                v.Add(centro + d * radio); n.Add(normal); uv.Add(new Vector2(0.5f + Mathf.Cos(ang) * 0.4f, 0.5f + Mathf.Sin(ang) * 0.4f));
            }
            for (int i = 0; i < lados; i++)
            {
                int p1 = bc + 1 + i, p2 = bc + 2 + i;
                Vector3 nn = Vector3.Cross(v[p1] - v[bc], v[p2] - v[bc]);
                // cara visible si (p1-c)x(p2-c) apunta como la normal
                if (Vector3.Dot(nn, normal) > 0f) tris[s].AddRange(new[] { bc, p1, p2 });
                else tris[s].AddRange(new[] { bc, p2, p1 });
            }
        }
    }

    public Mesh Crear()
    {
        var m = new Mesh { indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
        m.SetVertices(v); m.SetNormals(n); m.SetUVs(0, uv);
        m.subMeshCount = tris.Length;
        for (int i = 0; i < tris.Length; i++) m.SetTriangles(tris[i], i);
        m.RecalculateBounds();
        m.RecalculateTangents();
        return m;
    }
}
