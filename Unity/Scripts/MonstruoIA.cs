// IA de los monstruos. Piensan con estados:
//   Patrulla   -> caminan por el laberinto, gruñen.
//   Investigar -> oyeron un ruido (por los pasillos, no a través de paredes) y van a mirar.
//   Perseguir  -> te VEN (rayo de visión: las paredes tapan) -> gritan y corren a por ti.
//   Buscar     -> te perdieron de vista: van a donde te vieron por última vez y buscan alrededor.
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

    public enum Estado { Despertar, Patrulla, Investigar, Perseguir, Buscar, Atacar }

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
    [HideInInspector] public Vector3? destinoInicial;

    [Header("Estado (solo lectura)")]
    public Estado estado = Estado.Despertar;

    NavMeshAgent agente;
    string animActual;
    float escala = 1f, tono = 1f;
    Vector3 ultimaVista, puntoInteres, centroBusqueda;
    float tiempoSinVer, espera, tiempoBusqueda, proximoGrito, proximoPaso, proximoGrunido, proximoRepath;
    bool pausa;
    NavMeshPath camino;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        camino = new NavMeshPath();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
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
        agente.speed = velocidadCaminar;
        if (rugirAlEmpezar)
        {
            agente.isStopped = true;
            Reproducir("Rugir");
            Sonidos.Reproducir(tipo == TipoMonstruo.Chillon ? Sonidos.Grito : Sonidos.Rugido, transform.position, 1f, tono, 60f);
            yield return new WaitForSeconds(2f);
            agente.isStopped = false;
        }
        estado = Estado.Patrulla;
        if (destinoInicial.HasValue) IrA(destinoInicial.Value);
        else NuevoPuntoPatrulla();
        proximoGrunido = Time.time + Random.Range(4f, 12f);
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
            if (estado != Estado.Perseguir) EmpezarPersecucion();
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
                break;

            case Estado.Investigar:
                if (Llego()) EmpezarBusqueda(puntoInteres);
                break;

            case Estado.Perseguir:
                if (!pausa && Time.time >= proximoRepath)
                {
                    proximoRepath = Time.time + 0.2f;
                    agente.SetDestination(ve ? suelo : ultimaVista);
                }
                float d = Plano(transform.position - suelo).magnitude;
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

        // velocidad según el estado (en los apagones corren más)
        float v = estado == Estado.Perseguir ? velocidadCorrer
                : estado == Estado.Investigar ? (tipo == TipoMonstruo.Chillon ? velocidadCorrer * 0.85f : velocidadCaminar * 1.5f)
                : estado == Estado.Buscar ? velocidadCaminar * 1.25f : velocidadCaminar;
        if (GestorApagones.Apagado) v *= 1.2f;
        agente.speed = v;

        // animación y pasos
        float vel = agente.velocity.magnitude;
        bool corre = vel > velocidadCaminar * 1.3f;
        if (pausa) { }
        else if (vel < 0.2f) Reproducir("Idle");
        else Reproducir(corre ? "Correr" : "Caminar");
        if (animator) animator.speed = vel < 0.2f ? 1f : Mathf.Clamp(vel / (corre ? velocidadCorrer : velocidadCaminar), 0.7f, 1.4f);

        if (vel > 0.3f && Time.time >= proximoPaso)
        {
            proximoPaso = Time.time + (corre ? 0.32f : 0.58f) * escala;
            Sonidos.Reproducir(Sonidos.Paso, transform.position, tipo == TipoMonstruo.Bruto ? 1f : 0.65f,
                               tono * Random.Range(0.9f, 1.1f), 20f);
        }
        if (estado == Estado.Patrulla && Time.time >= proximoGrunido)
        {
            proximoGrunido = Time.time + Random.Range(7f, 16f);
            Sonidos.Reproducir(Sonidos.Grunido, transform.position + Vector3.up * 1.6f * escala, 0.8f, tono * Random.Range(0.9f, 1.1f), 25f);
        }
    }

    // ------------------------------------------------------------------ sentidos
    bool PuedeVer()
    {
        if (objetivo == null) return false;
        Vector3 ojos = transform.position + Vector3.up * 1.8f * escala;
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
        Sonidos.Reproducir(tipo == TipoMonstruo.Bruto ? Sonidos.Rugido : Sonidos.Grito,
                           transform.position + Vector3.up * 1.7f * escala, 1f, tono * Random.Range(0.95f, 1.05f), 55f);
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
        if (GeneradorNivel.Instancia) p = GeneradorNivel.Instancia.PuntoAleatorio();
        else p = transform.position + new Vector3(Random.Range(-15f, 15f), 0f, Random.Range(-15f, 15f));
        IrA(p);
    }

    void IrA(Vector3 p)
    {
        if (NavMesh.SamplePosition(p, out var h, 3f, NavMesh.AllAreas)) p = h.position;
        if (agente.isOnNavMesh) agente.SetDestination(p);
    }

    bool Llego() => agente.isOnNavMesh && !agente.pathPending && agente.remainingDistance < 0.7f;

    IEnumerator Atacar()
    {
        estado = Estado.Atacar;
        Partida.Atrapado = true;
        agente.isStopped = true; agente.velocity = Vector3.zero;
        if (animator) animator.speed = 1f;
        Vector3 mira = Plano(objetivo.position - transform.position);
        if (mira.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(mira);

        // el jugador ya no se puede mover
        var mov = FindAnyObjectByType<MovimientoBrazosVR>();
        if (mov)
        {
            mov.enabled = false;
            var rb = mov.GetComponent<Rigidbody>();
            if (rb) rb.isKinematic = true;
        }

        Vector3 boca = transform.position + Vector3.up * 1.6f * escala;
        Sonidos.Reproducir(Sonidos.Rugido, boca, 1f, tono * 1.1f, 40f);
        Reproducir("Agarrar"); yield return new WaitForSeconds(0.9f);
        Sonidos.Reproducir(Sonidos.Grunido, boca, 1f, tono * 1.3f, 30f);
        Reproducir("Morder"); yield return new WaitForSeconds(0.8f);
        Reproducir("Lanzar"); yield return new WaitForSeconds(0.6f);
        TextoHUD.Mostrar("TE ATRAPÓ", new Color(1f, 0.15f, 0.1f), 3.5f);
        yield return new WaitForSeconds(0.4f);
        Reproducir("Rugir");
        Sonidos.Reproducir(tipo == TipoMonstruo.Chillon ? Sonidos.Grito : Sonidos.Rugido, boca, 1f, tono, 40f);

        yield return new WaitForSeconds(3f);
        if (Partida.EnAvance) GrabadoraAvance.Terminar(0.5f);
        else Partida.Recargar();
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
