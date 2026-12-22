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
    [Tooltip("Brazos de gorila: la mano llega este tanto más lejos del hombro que la tuya (1 = igual que la tuya)")]
    public float extensionBrazos = 1f;
    [Tooltip("El suelo del juego queda a la altura de tu cadera: tocas el suelo con las manos sin agacharte")]
    public bool sueloEnCadera = true;
    [Tooltip("Altura de la cadera respecto a la de los ojos (0.55 = un poco más de la mitad)")]
    public float factorCadera = 0.55f;

    [Tooltip("Cuerpo de gorila con hombros y brazos. Apagado: solo las manos de gorila en los mandos (como en la primera versión)")]
    public bool cuerpoConBrazos = false;

    float bajada, puesta = float.NaN, ojosMax, tPrimera = -1f;
    bool reiniciarManos;

    BrazosGorila brazos;

    Rigidbody cuerpo;
    Mano izquierda, derecha;
    SphereCollider pies, cabezaCol;
    const float PIEL = 0.02f;

    class Mano
    {
        public Transform mando;
        public float lado;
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
        izquierda = new Mano(mandoIzquierdo, muestrasVelocidad) { lado = -1f };
        derecha = new Mano(mandoDerecho, muestrasVelocidad) { lado = 1f };
    }

    /// Pone las esferas de choque debajo y en la cabeza, estés donde estés de tu habitación.
    void SeguirCabeza()
    {
        if (!cabeza) return;
        Vector3 c = transform.InverseTransformPoint(cabeza.position);
        if (pies) pies.center = new Vector3(c.x, pies.radius, c.z);
        if (cabezaCol) cabezaCol.center = new Vector3(c.x, Mathf.Max(c.y, (pies ? pies.radius * 2f : 0.5f) + 0.05f), c.z);
    }

    /// Mueve el cuerpo sin atravesar nada: si choca, se para en la pared y resbala a lo largo de ella.
    Vector3 MoverSinAtravesar(Vector3 d)
    {
        Vector3 hecho = Vector3.zero, p = cuerpo.position;
        for (int i = 0; i < 3 && d.sqrMagnitude > 1e-8f; i++)
        {
            float largo = d.magnitude; Vector3 dir = d / largo;
            cuerpo.position = p + hecho;                                  // SweepTest mira desde aquí
            if (cuerpo.SweepTest(dir, out var golpe, largo + PIEL, QueryTriggerInteraction.Ignore) && ((1 << golpe.collider.gameObject.layer) & capasSuelo) != 0)
            {
                float va = Mathf.Max(0f, golpe.distance - PIEL);
                hecho += dir * va;
                d = Vector3.ProjectOnPlane(d - dir * va, golpe.normal);  // lo que falta, a lo largo de la pared
            }
            else { hecho += d; d = Vector3.zero; }
        }
        cuerpo.position = p;
        return hecho;
    }

    /// Si la cabeza o los pies han quedado dentro de una pared (por andar en la habitación o un empujón), sácalos.
    void SacarDeParedes()
    {
        Vector3 total = Vector3.zero;
        foreach (var c in new[] { pies, cabezaCol })
        {
            if (!c) continue;
            Vector3 centro = transform.TransformPoint(c.center);
            foreach (var otro in Physics.OverlapSphere(centro, c.radius, capasSuelo, QueryTriggerInteraction.Ignore))
            {
                if (otro.attachedRigidbody == cuerpo) continue;
                if (Physics.ComputePenetration(c, transform.position + total, transform.rotation, otro, otro.transform.position, otro.transform.rotation, out var dir, out var dist))
                    total += dir * dist;
            }
        }
        if (total.sqrMagnitude > 1e-8f)
        {
            total = Vector3.ClampMagnitude(total, 0.5f);
            cuerpo.position += total; transform.position = cuerpo.position;
            foreach (var m in new[] { izquierda, derecha }) m.ultimaPosicion += total;
            if (Vector3.Dot(Velocidad, total) < 0f) Velocidad = Vector3.ProjectOnPlane(Velocidad, total.normalized);
        }
    }

    void Start()
    {
        // (en Start y no en Awake: en PC este script está apagado y no debe añadir nada)
        // dos esferas: los pies y la cabeza. Siguen a la cabeza de verdad (si andas por la habitación, chocan igual)
        pies = GetComponent<SphereCollider>();
        cabezaCol = gameObject.AddComponent<SphereCollider>(); cabezaCol.radius = 0.16f;
        SeguirCabeza();
        MenuCalidad.CrearVR(this);
        // el gorila entero, con hombros y brazos; las manos sueltas de los mandos se esconden
        var cuerpo = transform.Find("CuerpoGorila");
        if (cuerpoConBrazos && cuerpo && cabeza)
        {
            cuerpo.gameObject.SetActive(true); brazos = cuerpo.GetComponent<BrazosGorila>(); brazos.enabled = true; brazos.vr = true; brazos.Preparar(cabeza);
            foreach (var m in new[] { mandoIzquierdo, mandoDerecho })
                if (m) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Mano_")) r.enabled = false;
        }
        foreach (var m in new[] { izquierda, derecha }) m.ultimaPosicion = Punto(m);
    }

    /// Dónde está tu hombro de verdad, calculado desde la cabeza.
    Vector3 HombroDe(Mano m)
    {
        Vector3 f = cabeza.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : Vector3.forward;
        return cabeza.position + Vector3.down * 0.25f - f * 0.08f + Vector3.Cross(Vector3.up, f) * m.lado * 0.18f;
    }

    /// Dónde está la mano del gorila: en la dirección de tu mano, pero con el brazo más largo.
    Vector3 Punto(Mano m)
    {
        if (!m.mando) return m.ultimaPosicion;
        if (!cabeza || extensionBrazos <= 1.001f) return m.mando.position;
        Vector3 h = HombroDe(m);
        return h + (m.mando.position - h) * extensionBrazos;
    }

    /// Baja la cámara y los mandos juntos para que el suelo del juego quede a la altura de tu cadera de verdad.
    /// Mide tu altura los primeros segundos con las gafas puestas y no la vuelve a cambiar.
    void AjustarAltura()
    {
        if (!sueloEnCadera || !cabeza) return;
        var off = cabeza.parent; if (!off || off == transform) return;
        float y = off.localPosition.y;
        float baseY = (!float.IsNaN(puesta) && Mathf.Abs(y - puesta) < 1e-4f) ? y - bajada : y;   // si XR la ha cambiado, esa es la nueva base
        float ojos = cabeza.position.y - transform.position.y - (y - baseY);                        // tu altura de ojos de verdad
        if (ojos > 0.8f && ojos < 2.3f && (tPrimera < 0f || Time.time - tPrimera < 3f))
        {
            if (tPrimera < 0f) tPrimera = Time.time;
            if (ojos > ojosMax) { ojosMax = ojos; bajada = -ojosMax * factorCadera; }
        }
        float nueva = baseY + bajada;
        if (float.IsNaN(puesta) || Mathf.Abs(off.localPosition.y - nueva) > 1e-4f)
        {
            var p = off.localPosition; p.y = nueva; off.localPosition = p;
            reiniciarManos = true;
        }
        puesta = nueva;
    }

    void Update() => AjustarAltura();

    void LateUpdate()
    {
        AjustarAltura();
        if (!brazos) return;
        brazos.munecaI = Punto(izquierda); brazos.munecaD = Punto(derecha);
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
            m.ultimaPosicion = m.mando ? Punto(m) : m.ultimaPosicion + salto;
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
        AjustarAltura();
        SeguirCabeza();
        SacarDeParedes();
        if (reiniciarManos)
        {
            // la cámara y los mandos han bajado: que las manos no lo tomen como un empujón
            reiniciarManos = false;
            foreach (var m in new[] { izquierda, derecha })
            { m.apoyada = false; m.separacion = 0f; System.Array.Clear(m.historial, 0, m.historial.Length); m.ultimaPosicion = Punto(m); }
        }
        Vector3 desplazamiento = Vector3.zero;
        int apoyadas = 0;
        foreach (var m in new[] { izquierda, derecha })
        {
            if (m.mando == null) continue;
            Vector3 pos = Punto(m);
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
            desplazamiento = MoverSinAtravesar(desplazamiento);
            cuerpo.MovePosition(cuerpo.position + desplazamiento);
        }
        cuerpo.useGravity = apoyadas == 0;

        // los mandos son hijos del cuerpo: se mueven con él este paso
        if (izquierda.mando) izquierda.ultimaPosicion = Punto(izquierda) + desplazamiento;
        if (derecha.mando) derecha.ultimaPosicion = Punto(derecha) + desplazamiento;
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
        if (izquierda != null && mandoIzquierdo) Gizmos.DrawWireSphere(Punto(izquierda), radioMano);
        if (derecha != null && mandoDerecho) Gizmos.DrawWireSphere(Punto(derecha), radioMano);
    }
}
