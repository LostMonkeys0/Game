// Movimiento con los brazos para VR: el jugador no camina con el joystick,
// se mueve apoyando las manos en el suelo o en las paredes y empujándose.
//
// Montaje (XR Origin de XR Interaction Toolkit, o cualquier rig VR):
//   - Pon este script en el objeto raíz del XR Origin (el que se mueve).
//   - Añade a ese objeto un Rigidbody (Use Gravity activado) y un SphereCollider
//     (radio ~0.3) a la altura de la cabeza, en una capa que NO esté en capasSuelo.
//   - cabeza          -> Main Camera
//   - mandoIzquierdo  -> LeftHand Controller   (pon Mano_L de Manos_VR.fbx como hija)
//   - mandoDerecho    -> RightHand Controller  (pon Mano_R como hija)
//   - capasSuelo      -> las capas del mapa (paredes y suelos con collider)
using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class MovimientoBrazosVR : MonoBehaviour
{
    [Header("Referencias")]
    public Transform cabeza;
    public Transform mandoIzquierdo;
    public Transform mandoDerecho;
    public LayerMask capasSuelo = ~0;

    [Header("Ajustes")]
    [Tooltip("Radio de la esfera de contacto de cada mano (m)")]
    public float radioMano = 0.07f;
    [Tooltip("Multiplica la fuerza del empujón")]
    public float fuerzaEmpujon = 1.15f;
    [Tooltip("Velocidad máxima al soltar (m/s)")]
    public float velocidadMaxima = 7.5f;
    [Tooltip("Empujones más lentos que esto no lanzan (m/s)")]
    public float velocidadMinima = 0.4f;
    [Tooltip("Fotogramas que se promedian para la velocidad de la mano")]
    public int muestrasVelocidad = 5;

    Rigidbody cuerpo;
    Mano izquierda, derecha;

    class Mano
    {
        public Transform mando;
        public bool apoyada;
        public Vector3 normal = Vector3.up;   // normal de la superficie donde se apoyó
        public float separacion;               // cuánto se ha alejado de la superficie
        public Vector3 ultimaPosicion;
        public Vector3[] historial;
        public int indice;

        public Mano(Transform t, int muestras)
        {
            mando = t; historial = new Vector3[Mathf.Max(1, muestras)];
            ultimaPosicion = t ? t.position : Vector3.zero;
        }

        public Vector3 VelocidadMedia()
        {
            Vector3 s = Vector3.zero;
            foreach (var v in historial) s += v;
            return s / historial.Length;
        }
    }

    Vector3 Velocidad
    {
#if UNITY_6000_0_OR_NEWER
        get => cuerpo.linearVelocity; set => cuerpo.linearVelocity = value;
#else
        get => cuerpo.velocity; set => cuerpo.velocity = value;
#endif
    }

    void Awake()
    {
        cuerpo = GetComponent<Rigidbody>();
        cuerpo.interpolation = RigidbodyInterpolation.Interpolate;
        cuerpo.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
        cuerpo.constraints = RigidbodyConstraints.FreezeRotation;
        izquierda = new Mano(mandoIzquierdo, muestrasVelocidad);
        derecha = new Mano(mandoDerecho, muestrasVelocidad);
    }

    /// Lleva al jugador a otro sitio sin que las manos noten el salto (si no, lo lanzarían de vuelta).
    public void Recolocar(Vector3 p)
    {
        Vector3 salto = p - transform.position;
        transform.position = p; cuerpo.position = p;
        if (!cuerpo.isKinematic) Velocidad = Vector3.zero;
        cuerpo.useGravity = true;
        foreach (var m in new[] { izquierda, derecha })
        {
            m.apoyada = false; m.separacion = 0f;
            System.Array.Clear(m.historial, 0, m.historial.Length);
            m.ultimaPosicion = m.mando ? m.mando.position : m.ultimaPosicion + salto;
        }
    }

    bool Tocar(Vector3 pos, out Vector3 normal)
    {
        normal = Vector3.up;
        var cols = Physics.OverlapSphere(pos, radioMano, capasSuelo, QueryTriggerInteraction.Ignore);
        if (cols.Length == 0) return false;
        Vector3 cerca = cols[0].ClosestPoint(pos);
        Vector3 n = pos - cerca;
        if (n.sqrMagnitude > 1e-6f) normal = n.normalized;
        return true;
    }

    void FixedUpdate()
    {
        Vector3 desplazamiento = Vector3.zero;
        int apoyadas = 0;
        foreach (var m in new[] { izquierda, derecha })
        {
            if (m.mando == null) continue;
            Vector3 pos = m.mando.position;
            Vector3 rel = pos - m.ultimaPosicion;                     // lo que movió la mano el jugador
            m.historial[m.indice] = rel / Time.fixedDeltaTime;
            m.indice = (m.indice + 1) % m.historial.Length;

            if (!m.apoyada)
            {
                if (Tocar(pos, out m.normal))
                {
                    m.apoyada = true; m.separacion = 0f;
                    // el golpe de la mano hace ruido: cuanto más fuerte, más lejos lo oyen los monstruos
                    float fuerza = m.VelocidadMedia().magnitude;
                    Ruido.Emitir(pos, Mathf.Clamp(3f + fuerza * 4f, 3f, 16f));
                    Sonidos.Reproducir(Sonidos.Palmada, pos, Mathf.Clamp(0.2f + fuerza * 0.15f, 0.2f, 0.8f), Random.Range(0.92f, 1.08f), 10f);
                }
            }
            else
            {
                // si la mano se aleja de la superficie, se suelta; si empuja contra ella o a lo largo, mueve el cuerpo
                float alejar = Vector3.Dot(rel, m.normal);
                if (alejar > 0f) { m.separacion += alejar; rel -= m.normal * alejar; }
                else m.separacion = Mathf.Max(0f, m.separacion + alejar);
                if (m.separacion > radioMano * 1.5f) { m.apoyada = false; Soltar(m); }
            }

            if (m.apoyada) { desplazamiento -= rel; apoyadas++; }
        }

        if (apoyadas > 0)
        {
            desplazamiento /= apoyadas;
            Velocidad = Vector3.zero;                                 // apoyado: ni gravedad ni deslizamiento
            cuerpo.MovePosition(cuerpo.position + desplazamiento);
        }
        cuerpo.useGravity = apoyadas == 0;

        // los mandos son hijos del cuerpo: se mueven con él este paso
        if (izquierda.mando) izquierda.ultimaPosicion = izquierda.mando.position + desplazamiento;
        if (derecha.mando) derecha.ultimaPosicion = derecha.mando.position + desplazamiento;
    }

    void Soltar(Mano m)
    {
        // al soltar, el cuerpo sale en dirección contraria al movimiento de la mano
        Vector3 impulso = -m.VelocidadMedia() * fuerzaEmpujon;
        if (impulso.magnitude < velocidadMinima) return;
        Velocidad = Vector3.ClampMagnitude(impulso, velocidadMaxima);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        if (mandoIzquierdo) Gizmos.DrawWireSphere(mandoIzquierdo.position, radioMano);
        if (mandoDerecho) Gizmos.DrawWireSphere(mandoDerecho.position, radioMano);
    }
}
