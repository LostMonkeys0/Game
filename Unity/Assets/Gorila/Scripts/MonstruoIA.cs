// IA de los monstruos. Piensan con estados:
//   Patrulla   -> caminan por el laberinto, gruñen.
//   Investigar -> oyeron un ruido (por los pasillos, no a través de paredes) y van a mirar.
//   Perseguir  -> te VEN (rayo de visión: las paredes tapan) -> gritan y corren a por ti.
//   Buscar     -> te perdieron de vista: van a donde te vieron por última vez y buscan alrededor.
// Si se queda atorado (no avanza aunque quiere), destroza la caja o el barril que le estorba (Rompible.cs).
//   Atacar     -> te agarran, te muerden y te lanzan.
// Tipos: Acechador (normal), Chillón (ciego, oye muchísimo y llama a los demás con un grito),
//        Bruto (grande, lento, ve muy lejos).
// Necesita: NavMeshAgent, NavMesh horneado y un Animator con Idle, Caminar, Correr, Agarrar, Morder, Lanzar, Rugir.
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

public enum TipoMonstruo { Acechador, Chillon, Bruto }

[RequireComponent(typeof(NavMeshAgent))]
public class MonstruoIA : MonoBehaviour
{
    public static readonly List<MonstruoIA> Todos = new List<MonstruoIA>();
    public static bool AlguienPersigue
    {
        get { foreach (var m in Todos) if (m && (m.estado == Estado.Perseguir || m.estado == Estado.Atacar)) return true; return false; }
    }

    public enum Estado { Despertar, Patrulla, Investigar, Perseguir, Buscar, Atacar, Asomarse }

    [Header("Referencias")]
    [Tooltip("A quién persigue. Vacío = la cámara principal (la cabeza del jugador VR).")]
    public Transform objetivo;
    public Animator animator;

    [Header("Tipo y sentidos")]
    public TipoMonstruo tipo = TipoMonstruo.Acechador;
    public float velocidadCaminar = 2.0f;
    public float velocidadCorrer = 4.8f;
    [Tooltip("Metros que ve (0 = ciego)")]
    public float rangoVision = 16f;
    public float anguloVision = 70f;
    [Tooltip("Multiplica lo lejos que oye")]
    public float oido = 1f;
    public float distanciaAtaque = 1.5f;
    [Tooltip("Capas que tapan la vista (paredes)")]
    public LayerMask capasParedes = 1;
    public bool rugirAlEmpezar = true;
    [Tooltip("La araña de las minas: diez patas, pasos rápidos y ligeros, siempre negra y baja para pasar bajo las vigas")]
    public bool arana;
    public float alturaOjos = 1.8f;
    [HideInInspector] public Vector3? destinoInicial;

    [Header("Estado (solo lectura)")]
    public Estado estado = Estado.Despertar;

    NavMeshAgent agente;
    string animActual;
    float escala = 1f, tono = 1f;
    Vector3 ultimaVista, puntoInteres, centroBusqueda;
    float tiempoSinVer, espera, tiempoBusqueda, proximoGrito, proximoGrunido, proximoRepath;
    int ultimoCuarto = -1;
    bool pausa;
    NavMeshPath camino;

    // asomarse desde una esquina: se esconde detrás de una pared cerca de ti, saca media cabeza y te mira
    Vector3 escondite, asomo;
    int faseAsomo; float tAsomo, proximoAsomo, inclinar, ladoAsomo;
    // la boca del pecho (blend shape "Abrir"): respira despacio, se abre al rugir y al atacar
    readonly List<(SkinnedMeshRenderer r, int i)> bocas = new List<(SkinnedMeshRenderer, int)>();
    float abrirBoca;

    // la voz sale del propio monstruo y se mueve con él. El volumen baja en línea recta hasta CERO
    // a los "alcance" metros: de lejos no se le oye nada, de cerca sí
    const float OIR_PASOS = 14f, OIR_GRUNIDO = 14f, OIR_GRITO = 22f;
    AudioSource voz;
    float proximoGritoCaza;

    void Hablar(AudioClip clip, float volumen, float t, float alcance)
    {
        if (clip == null || Sonidos.Mudo) return;
        if (voz == null)
        {
            voz = new GameObject("Voz").AddComponent<AudioSource>();
            voz.transform.SetParent(transform, false);
            voz.transform.localPosition = Vector3.up * 1.7f;
            voz.playOnAwake = false; voz.dopplerLevel = 0f; voz.spatialBlend = 1f;
            voz.rolloffMode = AudioRolloffMode.Linear; voz.minDistance = 2f;
        }
        voz.clip = clip; voz.volume = volumen; voz.pitch = t; voz.maxDistance = alcance;
        voz.Play();
        Sonidos.AlReproducir?.Invoke(voz);
    }

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        camino = new NavMeshPath();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            int i = r.sharedMesh ? r.sharedMesh.GetBlendShapeIndex("Abrir") : -1;
            if (i >= 0) bocas.Add((r, i));
            // ojos blancos que brillan en la oscuridad
            foreach (var m in r.materials)
                if (m && m.name.StartsWith("Ojo_brillo"))
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Color.white * 4f);
                    m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
                }
        }
    }

    void OnEnable() { Todos.Add(this); Ruido.AlEmitir += Oir; }
    void OnDisable() { Todos.Remove(this); Ruido.AlEmitir -= Oir; }

    /// Ajusta el monstruo según su tipo y la dificultad del nivel.
    public void Configurar(TipoMonstruo t, float dificultad)
    {
        tipo = t;
        Color tinte = Color.white;
        switch (t)
        {
            case TipoMonstruo.Chillon:
                velocidadCaminar = 2.3f; velocidadCorrer = 5.4f; rangoVision = 0f; oido = 2.2f;
                escala = 0.85f; tono = 1.35f; tinte = new Color(0.75f, 0.82f, 0.95f); break;
            case TipoMonstruo.Bruto:
                velocidadCaminar = 1.5f; velocidadCorrer = 4.1f; rangoVision = 24f; oido = 0.6f; distanciaAtaque = 1.9f;
                escala = 1.3f; tono = 0.72f; tinte = new Color(0.55f, 0.32f, 0.3f); break;
        }
        if (arana)
        {
            // cabe bajo las vigas (2 m) sea del tipo que sea, y no se tiñe: es negra
            escala = t == TipoMonstruo.Chillon ? 0.9f : t == TipoMonstruo.Bruto ? 1.12f : 1f; tono *= 1.25f; tinte = Color.white;
        }
        velocidadCaminar *= dificultad; velocidadCorrer *= dificultad; rangoVision *= Mathf.Min(dificultad, 1.2f);
        transform.localScale = Vector3.one * escala;
        if (tinte != Color.white)
        {
            var bloque = new MaterialPropertyBlock();
            foreach (var r in GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++)
                {
                    if (mats[i] == null || !mats[i].HasProperty("_BaseColor")) continue;
                    r.GetPropertyBlock(bloque, i);
                    bloque.SetColor("_BaseColor", mats[i].GetColor("_BaseColor") * tinte);
                    r.SetPropertyBlock(bloque, i);
                }
            }
        }
    }

    IEnumerator Start()
    {
        if (objetivo == null && Camera.main != null) objetivo = Camera.main.transform;
        agente.updateRotation = false;          // el giro lo hacemos nosotros, más natural
        agente.acceleration = 9f;
        agente.speed = velocidadCaminar;
        if (rugirAlEmpezar)
        {
            agente.isStopped = true;
            Reproducir("Rugir");
            Hablar(tipo == TipoMonstruo.Chillon ? Sonidos.Grito : Sonidos.Rugido, 1f, tono, OIR_GRITO);
            yield return new WaitForSeconds(2f);
            agente.isStopped = false;
        }
        estado = Estado.Patrulla;
        if (destinoInicial.HasValue) IrA(destinoInicial.Value);
        else NuevoPuntoPatrulla();
        proximoGrunido = Time.time + Random.Range(4f, 12f);
        proximoAsomo = Time.time + Random.Range(12f, 20f);
    }

    // ------------------------------------------------------------------ cerebro
    void Update()
    {
        if (Partida.Atrapado && estado != Estado.Atacar) { agente.isStopped = true; Reproducir("Idle"); return; }
        if (objetivo == null && Camera.main != null) objetivo = Camera.main.transform;
        if (estado == Estado.Despertar || estado == Estado.Atacar || objetivo == null) return;

        float dt = Time.deltaTime;
        bool ve = PuedeVer();
        Vector3 suelo = PosSuelo(objetivo.position);
        if (ve)
        {
            ultimaVista = suelo; tiempoSinVer = 0f;
            // asomado solo te mira; si te acercas mucho, va a por ti
            bool mirando = estado == Estado.Asomarse && Plano(transform.position - suelo).magnitude > 5.5f;
            if (!mirando && estado != Estado.Perseguir) EmpezarPersecucion();
        }
        else tiempoSinVer += dt;

        switch (estado)
        {
            case Estado.Patrulla:
                if (Llego())
                {
                    if (espera <= 0f) espera = Random.Range(1f, 3.5f);
                    espera -= dt;
                    if (espera <= 0f) NuevoPuntoPatrulla();
                }
                if (Time.time >= proximoAsomo)
                {
                    proximoAsomo = Time.time + Random.Range(25f, 45f);
                    if (BuscarEsquina(out escondite, out asomo)) { estado = Estado.Asomarse; faseAsomo = 0; tAsomo = 30f; IrA(escondite); }
                }
                break;

            case Estado.Asomarse:
                Asomarse(dt);
                break;

            case Estado.Investigar:
                if (Llego()) EmpezarBusqueda(puntoInteres);
                break;

            case Estado.Perseguir:
                if (!pausa && Time.time >= proximoRepath)
                {
                    proximoRepath = Time.time + 0.2f;
                    metaPedida = ve ? suelo : ultimaVista;
                    agente.SetDestination(metaPedida);
                }
                float d = Plano(transform.position - suelo).magnitude;
                // mientras te persigue no para de gritar y rugir, sin dejar de correr; cuanto más cerca, más seguido
                if (!pausa && Time.time >= proximoGritoCaza)
                {
                    proximoGritoCaza = Time.time + Mathf.Lerp(1.8f, 3.2f, d / 15f) * Random.Range(0.85f, 1.2f);
                    bool ruge = Random.value < (tipo == TipoMonstruo.Bruto ? 0.7f : tipo == TipoMonstruo.Chillon ? 0.1f : 0.4f);
                    Hablar(ruge ? Sonidos.Rugido : Sonidos.Grito, 1f, tono * Random.Range(0.88f, 1.15f), OIR_GRITO);
                }
                if (d <= distanciaAtaque * escala && (ve || d < 1.2f)) { StartCoroutine(Atacar()); return; }
                if (!ve && tiempoSinVer > 3f) EmpezarBusqueda(ultimaVista);
                break;

            case Estado.Buscar:
                tiempoBusqueda += dt;
                if (Llego())
                {
                    if (tiempoBusqueda > 10f) { estado = Estado.Patrulla; NuevoPuntoPatrulla(); }
                    else IrA(centroBusqueda + new Vector3(Random.Range(-7f, 7f), 0f, Random.Range(-7f, 7f)));
                }
                break;
        }

        VigilarAtasco(dt, ve, suelo);

        // velocidad según el estado (en los apagones corren más)
        float v = estado == Estado.Perseguir ? velocidadCorrer
                : estado == Estado.Investigar ? (tipo == TipoMonstruo.Chillon ? velocidadCorrer * 0.85f : velocidadCaminar * 1.5f)
                : estado == Estado.Buscar ? velocidadCaminar * 1.25f
                : estado == Estado.Asomarse ? (faseAsomo == 1 ? velocidadCaminar * 0.3f : faseAsomo == 3 ? velocidadCorrer * 0.8f : velocidadCaminar)
                : velocidadCaminar;
        if (GestorApagones.Apagado) v *= 1.2f;
        agente.speed = v;

        // animación y pasos
        float vel = agente.velocity.magnitude;
        bool corre = vel > velocidadCaminar * 1.3f;
        if (pausa) { }
        else if (vel < 0.2f) Reproducir("Idle");
        else Reproducir(corre ? "Correr" : "Caminar");
        // la animación va al ritmo de lo que avanza (sin patinar)
        if (animator) animator.speed = vel < 0.2f ? 1f
            : arana ? Mathf.Clamp(vel / ((corre ? 4.8f : 2f) * escala), 0.5f, 1.8f)      // lo que avanza de verdad cada paso de la araña
            : Mathf.Clamp(vel / (corre ? velocidadCorrer : velocidadCaminar), 0.6f, 1.5f);

        // gira el cuerpo poco a poco hacia donde camina (como un animal pesado, no de golpe)
        Vector3 haciaDonde = estado == Estado.Asomarse && faseAsomo >= 1 && faseAsomo <= 2 && objetivo ? Plano(objetivo.position - transform.position)
                           : pausa ? (estado == Estado.Perseguir && objetivo ? Plano(objetivo.position - transform.position) : Vector3.zero)
                                   : Plano(agente.desiredVelocity);
        if (haciaDonde.sqrMagnitude > 0.05f)
        {
            float giro = (corre ? 300f : 170f) / escala;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(haciaDonde), giro * dt);
        }

        // pisadas sincronizadas con la animación: mano, pie, mano, pie (anda a cuatro patas)
        if (animator && vel > 0.3f && !pausa)
        {
            var info = animator.GetCurrentAnimatorStateInfo(0);
            int cuarto = Mathf.FloorToInt(info.normalizedTime * (arana ? 5f : 4f));
            if (cuarto != ultimoCuarto)
            {
                ultimoCuarto = cuarto;
                bool mano = (cuarto & 1) == 0;
                float fuerza = (arana ? 0.55f : tipo == TipoMonstruo.Bruto ? 1f : 0.7f) * (corre ? 1.15f : 0.85f);
                Vector3 lado = transform.right * ((cuarto & 2) == 0 ? -0.35f : 0.35f) * escala;
                Sonidos.Reproducir(mano ? Sonidos.PasoMano : Sonidos.PasoPie, transform.position + lado + transform.forward * (mano ? 0.5f : -0.3f) * escala,
                                   fuerza * Random.Range(0.85f, 1.05f), tono * (arana ? 1.45f : 1f) * Random.Range(0.93f, 1.07f), OIR_PASOS, hastaCero: true);
            }
        }
        else ultimoCuarto = -1;
        // se inclina para sacar la cabeza por la esquina
        if (animator)
        {
            float meta = estado == Estado.Asomarse && faseAsomo >= 1 && faseAsomo <= 2 ? -ladoAsomo * 16f : 0f;
            inclinar = Mathf.MoveTowards(inclinar, meta, 30f * dt);
            animator.transform.localRotation = Quaternion.Euler(0f, 0f, inclinar);
        }
        if (estado == Estado.Patrulla && Time.time >= proximoGrunido)
        {
            proximoGrunido = Time.time + Random.Range(7f, 16f);
            Hablar(Sonidos.Grunido, 0.9f, tono * Random.Range(0.9f, 1.1f), OIR_GRUNIDO);
        }
    }

    void LateUpdate()
    {
        if (bocas.Count == 0) return;
        // respira con la boca del pecho; la abre del todo al rugir, perseguir o morder
        float meta = 0.12f + 0.12f * Mathf.Sin(Time.time * 1.7f);
        if (estado == Estado.Perseguir) meta = 0.55f + 0.25f * Mathf.Sin(Time.time * 7f);
        if (pausa || estado == Estado.Atacar || animActual == "Rugir" || animActual == "Morder") meta = 1f;
        if (estado == Estado.Asomarse && faseAsomo == 2) meta = 0.05f + 0.1f * Mathf.Sin(Time.time * 0.9f);
        abrirBoca = Mathf.Lerp(abrirBoca, meta, 1f - Mathf.Exp(-8f * Time.deltaTime));
        foreach (var (r, i) in bocas) if (r) r.SetBlendShapeWeight(i, abrirBoca * 100f);
    }

    // ------------------------------------------------------------------ asomarse desde una esquina
    void Asomarse(float dt)
    {
        tAsomo -= dt;
        switch (faseAsomo)
        {
            case 0:   // va hasta detrás de la esquina
                if (Llego()) { faseAsomo = 1; IrA(asomo); ladoAsomo = Mathf.Sign(Vector3.Dot(transform.right, asomo - escondite)); }
                else if (tAsomo <= 0f) Terminar();
                break;
            case 1:   // sale despacito hasta que se le ve media cabeza
                if (Llego()) { faseAsomo = 2; tAsomo = Random.Range(3.5f, 6.5f); agente.isStopped = true;
                               Hablar(Sonidos.Grunido, 0.5f, tono * 0.85f, OIR_GRUNIDO); }
                break;
            case 2:   // te mira sin moverse
                if (tAsomo <= 0f) { faseAsomo = 3; agente.isStopped = false; IrA(escondite); }
                break;
            case 3:   // se esconde otra vez rápido
                if (Llego()) Terminar();
                break;
        }
        void Terminar() { agente.isStopped = false; estado = Estado.Patrulla; NuevoPuntoPatrulla(); }
    }

    // un sitio cerca de ti donde, detrás de una pared, no lo ves, y a un paso al lado ya sí
    bool BuscarEsquina(out Vector3 esc, out Vector3 aso)
    {
        esc = aso = Vector3.zero;
        if (objetivo == null || !agente.isOnNavMesh) return false;
        Vector3 ojos = objetivo.position, pie = PosSuelo(ojos);
        for (int i = 0; i < 50; i++)
        {
            Vector3 c = pie + Quaternion.Euler(0f, Random.Range(0f, 360f), 0f) * Vector3.forward * Random.Range(6f, 13f);
            if (!NavMesh.SamplePosition(c, out var h, 1.5f, NavMesh.AllAreas) || Mathf.Abs(h.position.y - pie.y) > 1.5f) continue;
            c = h.position;
            if (!Visible(ojos, c)) continue;
            Vector3 lado = Vector3.Cross(Vector3.up, Plano(ojos - c).normalized);
            foreach (float s in new[] { 1f, -1f })
                for (float k = 0.8f; k <= 2.2f; k += 0.35f)
                {
                    if (!NavMesh.SamplePosition(c + lado * s * k, out var he, 0.4f, NavMesh.AllAreas)) break;
                    if (NavMesh.Raycast(c, he.position, out _, NavMesh.AllAreas)) break;
                    if (Visible(ojos, he.position)) continue;
                    // desde el escondite hacia el borde: el primer punto en que se le ve, un poco más fuera
                    Vector3 e = he.position, borde = c;
                    for (float t = 0f; t <= 1f; t += 0.08f)
                        if (Visible(ojos, Vector3.Lerp(e, c, t))) { borde = Vector3.Lerp(e, c, Mathf.Min(1f, t + 0.08f)); break; }
                    if (DistanciaCamino(transform.position, e) > 120f) break;
                    esc = e; aso = borde;
                    return true;
                }
        }
        return false;
    }

    bool Visible(Vector3 ojos, Vector3 pie)
    {
        Vector3 a = pie + Vector3.up * (alturaOjos - 0.2f) * escala - ojos;
        return !Physics.Raycast(ojos, a.normalized, a.magnitude - 0.3f, capasParedes, QueryTriggerInteraction.Ignore);
    }

    // ------------------------------------------------------------------ sentidos
    bool PuedeVer()
    {
        if (objetivo == null) return false;
        Vector3 ojos = transform.position + Vector3.up * alturaOjos * escala;
        Vector3 a = objetivo.position - ojos;
        float d = a.magnitude;
        bool pegado = d < 2.2f;                                  // de muy cerca te huele/siente aunque sea ciego
        if (!pegado)
        {
            float rango = rangoVision * (GestorApagones.Apagado ? 0.7f : 1f);
            if (d > rango) return false;
            if (estado != Estado.Perseguir && Vector3.Angle(transform.forward, a) > anguloVision) return false;
        }
        return !Physics.Raycast(ojos, a / d, d - 0.25f, capasParedes, QueryTriggerInteraction.Ignore);
    }

    void Oir(Vector3 pos, float radio)
    {
        if (estado == Estado.Despertar || estado == Estado.Atacar || estado == Estado.Perseguir || Partida.Atrapado) return;
        float alcance = radio * oido;
        if ((pos - transform.position).sqrMagnitude > alcance * alcance) return;
        if (DistanciaCamino(transform.position, pos) > alcance) return;   // el sonido va por los pasillos

        if (tipo == TipoMonstruo.Chillon && Time.time >= proximoGrito)
        {
            StartCoroutine(Gritar());
            foreach (var m in Todos)                                   // llama a los demás
                if (m != this && m.estado != Estado.Perseguir && m.estado != Estado.Atacar &&
                    DistanciaCamino(m.transform.position, pos) < 45f)
                    m.Investigar(pos);
        }
        Investigar(pos);
    }

    public void Investigar(Vector3 pos)
    {
        if (estado == Estado.Perseguir || estado == Estado.Atacar || estado == Estado.Despertar) return;
        puntoInteres = pos; estado = Estado.Investigar;
        IrA(pos);
    }

    float DistanciaCamino(Vector3 desde, Vector3 hasta)
    {
        if (!NavMesh.SamplePosition(hasta, out var h, 2.5f, NavMesh.AllAreas)) return float.MaxValue;
        if (camino == null) camino = new NavMeshPath();
        if (!NavMesh.CalculatePath(desde, h.position, NavMesh.AllAreas, camino) || camino.status != NavMeshPathStatus.PathComplete)
            return float.MaxValue;
        float total = 0f;
        var c = camino.corners;
        for (int i = 1; i < c.Length; i++) total += Vector3.Distance(c[i - 1], c[i]);
        return total;
    }

    // ------------------------------------------------------------------ atascos
    Vector3 posAtasco; float tAtasco, proximoRomper;
    public int Rotos { get; private set; }

    // quiere moverse y lleva 1,5 s sin avanzar: rompe lo que tiene delante
    void VigilarAtasco(float dt, bool ve, Vector3 suelo)
    {
        bool mirando = estado == Estado.Asomarse && faseAsomo == 2;
        bool quiere = !pausa && !mirando && (!Llego() || (estado == Estado.Perseguir && ve));
        if (!quiere || Plano(transform.position - posAtasco).magnitude > 0.4f)
        { posAtasco = transform.position; tAtasco = 0f; return; }
        tAtasco += dt;
        if (tAtasco < 1.5f || Time.time < proximoRomper) return;

        var r = Rompible.Estorbo(transform.position, metaPedida, 1.9f * Mathf.Max(1f, escala));
        if (r) { StartCoroutine(Destrozar(r)); return; }
        // no hay nada que romper: que busque otro camino en vez de quedarse ahí parado
        if (tAtasco > 4f && estado != Estado.Perseguir) { tAtasco = 0f; agente.isStopped = false; estado = Estado.Patrulla; espera = 0f; NuevoPuntoPatrulla(); }
    }

    IEnumerator Destrozar(Rompible r)
    {
        pausa = true; tAtasco = 0f; proximoRomper = Time.time + 1.2f;
        if (agente.isOnNavMesh) agente.isStopped = true;
        Vector3 hacia = Plano(r.transform.position - transform.position);
        if (hacia.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(hacia);
        if (animator) animator.speed = 1.2f;
        Reproducir("Lanzar");
        Hablar(Sonidos.Rugido, 1f, tono * Random.Range(1f, 1.15f), OIR_GRITO);
        yield return new WaitForSeconds(0.45f);
        if (r) { r.Romper(transform.position); Rotos++; }
        yield return new WaitForSeconds(0.45f);
        pausa = false; proximoRepath = 0f;
        if (estado == Estado.Atacar || !agente.enabled || !agente.isOnNavMesh) yield break;
        agente.isStopped = false;
        if (estado != Estado.Perseguir) agente.SetDestination(metaPedida);     // por el hueco que acaba de abrir
    }

    // ------------------------------------------------------------------ acciones
    void EmpezarPersecucion()
    {
        estado = Estado.Perseguir;
        proximoRepath = 0f;
        if (Time.time >= proximoGrito) StartCoroutine(Gritar());
    }

    IEnumerator Gritar()
    {
        proximoGrito = Time.time + 10f;
        pausa = true; agente.isStopped = true;
        Reproducir("Rugir");
        Hablar(tipo == TipoMonstruo.Bruto ? Sonidos.Rugido : Sonidos.Grito, 1f, tono * Random.Range(0.95f, 1.05f), OIR_GRITO);
        proximoGritoCaza = Time.time + Random.Range(2f, 3f);
        yield return new WaitForSeconds(tipo == TipoMonstruo.Chillon ? 1.1f : 0.85f);
        pausa = false;
        if (estado != Estado.Atacar) agente.isStopped = false;
    }

    void EmpezarBusqueda(Vector3 centro)
    {
        estado = Estado.Buscar; centroBusqueda = centro; tiempoBusqueda = 0f;
        IrA(centro);
    }

    void NuevoPuntoPatrulla()
    {
        Vector3 p;
        if (NivelBunker.Instancia)
        {
            // un sitio al que se pueda llegar andando (hay zonas unidas solo por escaleras)
            p = NivelBunker.Instancia.PuntoAleatorio(transform.position);
            for (int i = 0; i < 12 && DistanciaCamino(transform.position, p) == float.MaxValue; i++) p = NivelBunker.Instancia.PuntoAleatorio(transform.position);
        }
        else p = transform.position + new Vector3(Random.Range(-15f, 15f), 0f, Random.Range(-15f, 15f));
        IrA(p);
    }

    void IrA(Vector3 p)
    {
        if (NavMesh.SamplePosition(p, out var h, 3f, NavMesh.AllAreas)) p = h.position;
        metaPedida = p;
        if (agente.isOnNavMesh) agente.SetDestination(p);
    }

    Vector3 metaPedida;      // adónde quería ir de verdad (si no hay paso, el agente se conforma con el borde)
    bool FinDelCamino => agente.isOnNavMesh && !agente.pathPending && agente.remainingDistance < 0.7f;
    bool SinPaso => FinDelCamino && Plano(metaPedida - transform.position).magnitude > 1.8f;
    bool Llego() => FinDelCamino && !SinPaso;

    // Te atrapa: se te echa encima de golpe, a la cara, con un chillido de susto...
    // y corte seco a pantalla negra, silencio y un pitido en los oídos. Luego empieza el nivel otra vez.
    IEnumerator Atacar()
    {
        estado = Estado.Atacar;
        Partida.Atrapado = true;
        agente.isStopped = true; agente.velocity = Vector3.zero;
        agente.enabled = false;                       // lo colocamos a mano delante de tu cara
        if (animator) animator.speed = 1.15f;

        // el jugador ya no se puede mover
        var mov = FindAnyObjectByType<MovimientoBrazosVR>();
        if (mov)
        {
            mov.enabled = false;
            var rb = mov.GetComponent<Rigidbody>();
            if (rb) rb.isKinematic = true;
        }

        // salto a la cara: justo delante de donde miras (o desde donde viene, si hay pared)
        Vector3 cabeza = objetivo.position;
        Vector3 dir = Plano(objetivo.forward).normalized;
        if (dir.sqrMagnitude < 0.01f || Physics.Raycast(cabeza, dir, 1.1f, capasParedes, QueryTriggerInteraction.Ignore))
            dir = Plano(transform.position - cabeza).normalized;
        Vector3 pos = new Vector3(cabeza.x, transform.position.y, cabeza.z) + dir * 0.95f * escala;
        // la araña sube o baja hasta poner la cara y la boca justo delante de la tuya
        if (arana) pos.y = Mathf.Clamp(cabeza.y - 1.42f * escala, pos.y - 1f, pos.y + 0.5f);
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(-dir));

        if (animator) { animActual = "Agarrar"; animator.CrossFadeInFixedTime("Agarrar", 0.03f); }
        Sonidos.Reproducir2D(Sonidos.Susto, 1f, tipo == TipoMonstruo.Chillon ? 1.15f : tipo == TipoMonstruo.Bruto ? 0.85f : 1f);
        Sonidos.Reproducir2D(Sonidos.Rugido, 0.7f, tono * 1.15f);
        yield return new WaitForSeconds(0.35f);
        Reproducir("Morder");
        yield return new WaitForSeconds(0.65f);

        // ¡negro!
        Partida.PantallaNegra();
        Sonidos.CortarTodo();
        Sonidos.Mudo = false; Sonidos.Reproducir2D(Sonidos.Pitido, 0.8f); Sonidos.Mudo = true;

        yield return new WaitForSeconds(3.5f);
        Partida.Recargar();
    }

    void Reproducir(string anim)
    {
        if (animator == null || anim == animActual) return;
        animActual = anim;
        animator.CrossFadeInFixedTime(anim, 0.2f);
    }

    static Vector3 Plano(Vector3 v) { v.y = 0f; return v; }

    Vector3 PosSuelo(Vector3 p) => NavMesh.SamplePosition(new Vector3(p.x, transform.position.y, p.z), out var h, 2f, NavMesh.AllAreas) ? h.position : p;

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, rangoVision);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, distanciaAtaque);
    }
}
