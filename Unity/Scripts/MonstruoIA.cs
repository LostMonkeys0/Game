// IA del gorila monstruo: ruge al empezar, te persigue por el laberinto (camina de lejos,
// corre de cerca) y al alcanzarte te agarra, te muerde y te lanza. Luego reinicia el nivel.
//
// Necesita: NavMeshAgent en este objeto, un NavMesh horneado en el mapa,
// y un Animator (en el modelo hijo) con los estados Idle, Caminar, Correr, Agarrar, Morder, Lanzar, Rugir.
// El boton "Gorila VR > Montar escena VR" lo deja todo listo.
using System.Collections;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.SceneManagement;

[RequireComponent(typeof(NavMeshAgent))]
public class MonstruoIA : MonoBehaviour
{
    [Header("Referencias")]
    [Tooltip("A quien persigue. Si se deja vacio usa la camara principal (la cabeza del jugador VR).")]
    public Transform objetivo;
    public Animator animator;

    [Header("Velocidades (m/s)")]
    public float velocidadCaminar = 2.0f;
    public float velocidadCorrer = 5.0f;
    [Tooltip("A menos de esta distancia deja de caminar y corre")]
    public float distanciaCorrer = 12f;
    [Tooltip("A menos de esta distancia te atrapa")]
    public float distanciaAtaque = 1.4f;

    [Header("Otros")]
    public bool rugirAlEmpezar = true;
    [Tooltip("Segundos tras el ataque antes de reiniciar el nivel (0 = no reiniciar)")]
    public float reiniciarTras = 3f;
    public AudioSource sonidoRugido;

    NavMeshAgent agente;
    string estadoActual;
    bool ocupado;

    void Awake()
    {
        agente = GetComponent<NavMeshAgent>();
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (animator != null) animator.applyRootMotion = false;
    }

    IEnumerator Start()
    {
        if (objetivo == null && Camera.main != null) objetivo = Camera.main.transform;
        if (rugirAlEmpezar)
        {
            ocupado = true; agente.isStopped = true;
            Reproducir("Rugir");
            if (sonidoRugido) sonidoRugido.Play();
            yield return new WaitForSeconds(2f);
            agente.isStopped = false; ocupado = false;
        }
    }

    void Update()
    {
        if (objetivo == null && Camera.main != null) objetivo = Camera.main.transform;
        if (ocupado || objetivo == null) return;

        Vector3 destino = objetivo.position; destino.y = transform.position.y;
        float distancia = Vector3.Distance(transform.position, destino);

        if (distancia <= distanciaAtaque) { StartCoroutine(Atacar()); return; }

        agente.SetDestination(objetivo.position);
        bool corre = distancia < distanciaCorrer;
        agente.speed = corre ? velocidadCorrer : velocidadCaminar;
        if (agente.velocity.sqrMagnitude < 0.05f && !agente.pathPending) Reproducir("Idle");
        else Reproducir(corre ? "Correr" : "Caminar");
    }

    IEnumerator Atacar()
    {
        ocupado = true;
        agente.isStopped = true; agente.velocity = Vector3.zero;
        // mirar al jugador
        Vector3 mira = objetivo.position - transform.position; mira.y = 0;
        if (mira.sqrMagnitude > 0.001f) transform.rotation = Quaternion.LookRotation(mira);

        Reproducir("Agarrar"); yield return new WaitForSeconds(0.9f);
        Reproducir("Morder");  yield return new WaitForSeconds(0.8f);
        Reproducir("Lanzar");  yield return new WaitForSeconds(1.0f);
        Reproducir("Rugir");

        if (reiniciarTras > 0f)
        {
            yield return new WaitForSeconds(reiniciarTras);
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }
    }

    void Reproducir(string estado)
    {
        if (animator == null || estado == estadoActual) return;
        estadoActual = estado;
        animator.CrossFadeInFixedTime(estado, 0.2f);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow; Gizmos.DrawWireSphere(transform.position, distanciaCorrer);
        Gizmos.color = Color.red; Gizmos.DrawWireSphere(transform.position, distanciaAtaque);
    }
}
