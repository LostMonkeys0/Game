// Movimiento con los brazos para VR: el jugador no camina con el joystick,
// se mueve apoyando las manos en el suelo o en las paredes y empujándose.
//
// Montaje (XR Origin de XR Interaction Toolkit, o cualquier rig VR):
//   - Pon este script en el objeto raíz del XR Origin (el que se mueve).
//   - Añade a ese objeto un Rigidbody (la gravedad la pone este script) y un SphereCollider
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
    public float fuerzaEmpujon = 1.4f;
    [Tooltip("Velocidad máxima al soltar (m/s)")]
    public float velocidadMaxima = 9f;
    [Tooltip("Gravedad del gorila respecto a la normal (0.65 = más ligera: saltos más largos y caídas más suaves)")]
    public float gravedad = 0.65f;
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

    [Tooltip("Lo que hay que separar la mano de la superficie para soltarse (m)")]
    public float soltarA = 0.03f;

    float bajada, puesta = float.NaN, ojosMax, tPrimera = -1f;
    bool reiniciarManos;

    BrazosGorila brazos;

    Rigidbody cuerpo;
    Mano izquierda, derecha;
    SphereCollider pies, cabezaCol;
    PhysicsMaterial roce;

    // Cómo funciona: cada mano se sigue RESPECTO AL CUERPO (así lo que se mueve el cuerpo nunca parece un gesto tuyo).
    // Mano libre: se barre una esfera desde donde estaba hasta donde está; si toca algo, se planta ahí.
    // Mano plantada: se queda fija en el sitio y lo que se mueve es el cuerpo, al revés que tu mano. Al terminar el
    // empujón (la mano frena o se levanta) el cuerpo sale con el impulso que llevaba.
    class Mano
    {
        public Transform mando;
        public float lado;
        public bool apoyada;
        public Vector3 normal = Vector3.up;   // normal de la superficie donde se apoyó
        public float separacion;               // distancia a la superficie (negativa = la mano está metida en ella)
        public Vector3 rel;                    // dónde está la mano respecto al cuerpo
        public Vector3 mundo;                  // último sitio del mundo por el que pasó
        public Vector3 velocidad;              // de la mano respecto al cuerpo
        public float lanzada;                  // acaba de empujar: no se vuelve a pegar hasta que se levante (o pase este tiempo)
        // sitios por los que ha pasado tu mano, con su hora. Las gafas dan uno por imagen y la física va a su propio ritmo:
        // si se leyera directamente, la mano iría a tirones (quieta en un paso, al doble en el siguiente)
        public readonly System.Collections.Generic.List<(float t, Vector3 p)> ruta = new System.Collections.Generic.List<(float, Vector3)>();
        public Mano(Transform t) { mando = t; }

        public Vector3 En(float t)
        {
            int n = ruta.Count; if (n == 0) return rel;
            if (t >= ruta[n - 1].t) return ruta[n - 1].p;
            for (int i = n - 1; i > 0; i--)
                if (ruta[i - 1].t <= t) return Vector3.Lerp(ruta[i - 1].p, ruta[i].p, (t - ruta[i - 1].t) / Mathf.Max(1e-5f, ruta[i].t - ruta[i - 1].t));
            return ruta[0].p;
        }
    }

    readonly System.Collections.Generic.List<Vector3> empuje = new System.Collections.Generic.List<Vector3>();   // velocidad que las manos han dado al cuerpo, últimos pasos
    Vector3 posAntes, pedido, inercia, vManoAntes;
    float retraso = 1f / 72f, horaImagen;
    const float BLANDO = 0.025f;             // lo que se hunde la mano antes de levantarte: apoyar no te hace botar
    Vector3 relPies, relCabeza; bool relListo;

    /// Solo para las pruebas: qué hace cada mano.
    public string Detalle { get { string D(Mano m) => (m.apoyada ? "plantada n" + m.normal.ToString("F2") + " sep " + m.separacion.ToString("F3") : "libre") + " " + m.rel.ToString("F2"); return "v " + Velocidad.ToString("F2") + " pide " + pedido.ToString("F2") + " | I " + D(izquierda) + " | D " + D(derecha); } }
    /// Solo para las pruebas: cuántas manos están plantadas.
    public int ManosPlantadas => (izquierda != null && izquierda.apoyada ? 1 : 0) + (derecha != null && derecha.apoyada ? 1 : 0);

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
        izquierda = new Mano(mandoIzquierdo) { lado = -1f };
        derecha = new Mano(mandoDerecho) { lado = 1f };
    }

    /// Pone las esferas de choque debajo y en la cabeza, estés donde estés de tu habitación.
    void SeguirCabeza()
    {
        if (!cabeza) return;
        Vector3 c = transform.InverseTransformPoint(cabeza.position);
        if (pies) pies.center = new Vector3(c.x, pies.radius, c.z);
        if (cabezaCol) cabezaCol.center = new Vector3(c.x, Mathf.Max(c.y, (pies ? pies.radius * 2f : 0.5f) + 0.05f), c.z);
    }

    /// Si andas por tu habitación contra una pared del juego, la pared te para: el mundo se mueve contigo en vez de atravesarla.
    /// (Lo que mueve la física ya choca solo; esto es para lo que mueves tú con la cabeza.)
    void ChocarConLaCabeza()
    {
        if (!relListo) { relPies = pies.center; relCabeza = cabezaCol.center; relListo = true; return; }
        Vector3 total = Vector3.zero;
        foreach (bool arriba in new[] { true, false })
        {
            var col = arriba ? cabezaCol : pies; Vector3 antes = arriba ? relCabeza : relPies;
            Vector3 sale = cuerpo.position + total + transform.rotation * antes, mov = transform.rotation * (col.center - antes);
            float largo = mov.magnitude; if (largo < 1e-5f) continue;
            if (!Physics.SphereCast(sale, col.radius - 0.015f, mov / largo, out var g, largo + 0.01f, capasSuelo, QueryTriggerInteraction.Ignore)) continue;
            Vector3 sobra = mov - mov / largo * Mathf.Max(0f, g.distance - 0.01f);
            float dentro = Vector3.Dot(sobra, g.normal);
            if (dentro < 0f) total -= g.normal * dentro;
        }
        relPies = pies.center; relCabeza = cabezaCol.center;
        if (total.sqrMagnitude > 1e-10f) { cuerpo.position += total; posAntes += total; }
    }

    void Start()
    {
        // (en Start y no en Awake: en PC este script está apagado y no debe añadir nada)
        // dos esferas: los pies y la cabeza. Siguen a la cabeza de verdad (si andas por la habitación, chocan igual)
        pies = GetComponent<SphereCollider>();
        cabezaCol = gameObject.AddComponent<SphereCollider>(); cabezaCol.radius = 0.16f;
        SeguirCabeza();
        Time.fixedDeltaTime = 1f / 72f;                          // al ritmo de las gafas: la mano y el cuerpo van a la vez
        cuerpo.automaticCenterOfMass = false; cuerpo.centerOfMass = Vector3.zero;
        cuerpo.maxDepenetrationVelocity = 1.5f;
        roce = new PhysicsMaterial("Gorila") { bounciness = 0f, bounceCombine = PhysicsMaterialCombine.Minimum, frictionCombine = PhysicsMaterialCombine.Minimum };
        pies.sharedMaterial = cabezaCol.sharedMaterial = roce;
        MenuCalidad.CrearVR(this);
        // el gorila entero, con hombros y brazos; las manos sueltas de los mandos se esconden
        var gorila = transform.Find("CuerpoGorila");
        if (cuerpoConBrazos && gorila && cabeza)
        {
            gorila.gameObject.SetActive(true); brazos = gorila.GetComponent<BrazosGorila>(); brazos.enabled = true; brazos.vr = true; brazos.Preparar(cabeza);
            foreach (var m in new[] { mandoIzquierdo, mandoDerecho })
                if (m) foreach (var r in m.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Mano_")) r.enabled = false;
        }
        ReiniciarManos();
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
        if (!m.mando) return transform.position + m.rel;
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
        if (reiniciarManos) { reiniciarManos = false; ReiniciarManos(); }
        float dura = Mathf.Clamp(Time.time - horaImagen, 0.005f, 0.05f); horaImagen = Time.time;
        retraso = dura > retraso ? Mathf.Lerp(retraso, dura, 0.4f) : Mathf.Lerp(retraso, dura, 0.05f);
        foreach (var m in new[] { izquierda, derecha })
        {
            if (!m.mando) continue;
            m.ruta.Add((Time.time, Punto(m) - transform.position)); if (m.ruta.Count > 12) m.ruta.RemoveAt(0);
        }
        if (!brazos) return;
        brazos.munecaI = Punto(izquierda); brazos.munecaD = Punto(derecha);
    }

    /// Lleva al jugador a otro sitio sin que las manos noten el salto (si no, lo lanzarían de vuelta).
    public void Recolocar(Vector3 p)
    {
        transform.position = p; cuerpo.position = p;
        if (!cuerpo.isKinematic) Velocidad = Vector3.zero;
        cuerpo.useGravity = false;
        ReiniciarManos();
    }

    void ReiniciarManos()
    {
        posAntes = cuerpo.position; pedido = inercia = Vector3.zero; relListo = false; empuje.Clear(); vManoAntes = Vector3.zero;
        foreach (var m in new[] { izquierda, derecha })
        {
            if (!m.mando) continue;
            m.apoyada = false; m.lanzada = 0f; m.velocidad = Vector3.zero;
            m.rel = Punto(m) - transform.position; m.ruta.Clear(); m.ruta.Add((Time.time, m.rel));
            m.mundo = cabeza ? HombroDe(m) : cuerpo.position + m.rel;      // del hombro a la mano: si queda bajo el suelo, se apoya en él
        }
    }

    void FixedUpdate()
    {
        cuerpo.useGravity = false;
        if (cuerpo.isKinematic || !pies || !cabezaCol) return;
        float dt = Time.fixedDeltaTime;
        AjustarAltura();
        SeguirCabeza();
        ChocarConLaCabeza();
        if (reiniciarManos) { reiniciarManos = false; ReiniciarManos(); }       // la cámara y los mandos han bajado: no es un empujón

        // lo que se movió de verdad el cuerpo en el último paso (si una pared lo paró, el empujón no cuenta)
        Vector3 hecho = cuerpo.position - posAntes;
        bool plantado = izquierda.apoyada || derecha.apoyada;
        if (plantado)
        {
            float quiso = pedido.magnitude * dt;
            float parte = quiso > 1e-5f ? Mathf.Clamp01(Vector3.Dot(hecho, pedido.normalized) / quiso) : 1f;
            empuje.Add(pedido * parte); if (empuje.Count > muestrasVelocidad) empuje.RemoveAt(0);
        }

        Vector3 mueve = Vector3.zero, corrige = Vector3.zero; int n = 0;
        Vector3 vAntes = Velocidad;
        foreach (var m in new[] { izquierda, derecha })
        {
            if (!m.mando) continue;
            Vector3 rel = m.En(Time.fixedTime - retraso), mov = rel - m.rel, pos = cuerpo.position + rel;
            m.rel = rel; m.velocidad = Vector3.Lerp(m.velocidad, mov / dt, 0.5f);
            if (m.apoyada) Seguir(m, pos, mov, hecho);
            else Buscar(m, pos, mov, vAntes, dt);
            m.mundo = pos;
            if (!m.apoyada) continue;
            n++;
            // a lo largo de la superficie la mano no resbala; contra ella, empuja; al separarla no tira de ti
            float hondo = Mathf.Max(0f, -m.separacion - BLANDO), contra = Mathf.Min(hondo, Mathf.Max(0f, -Vector3.Dot(mov, m.normal)));
            mueve += -Vector3.ProjectOnPlane(mov, m.normal) + m.normal * contra;
            corrige += m.normal * (hondo - contra);
        }

        if (n > 0)
        {
            Vector3 v = mueve / (n * dt);
            // el impulso que ya llevabas se gasta poco a poco: apoyar la mano no te frena en seco
            if (!plantado) { inercia = vAntes; inercia.y = 0f; empuje.Clear(); }
            inercia *= Mathf.Exp(-7f * dt);
            float lleva = inercia.magnitude;
            if (lleva > 0.2f)
            {
                Vector3 d = inercia / lleva; float ya = Vector3.Dot(v, d);
                if (ya < -0.3f) inercia = Vector3.zero;                        // empujas al revés: frenas
                else if (ya < lleva) v += d * (lleva - ya);
            }
            // el brazo ha dado de sí o has frenado la mano de golpe: sales lanzado con lo que llevabas
            Vector3 media = Media();
            if (empuje.Count >= 3 && media.magnitude > 0.9f && Vector3.Dot((v + vManoAntes) * 0.5f, media.normalized) < media.magnitude * 0.45f)
            {
                foreach (var m in new[] { izquierda, derecha }) if (m.apoyada) { m.apoyada = false; m.lanzada = 0.35f; }
                Lanzar(media);
            }
            else
            {
                pedido = Vector3.ClampMagnitude(v, 14f);
                vManoAntes = v;
                Velocidad = Vector3.ClampMagnitude(v + Vector3.ClampMagnitude(corrige / (n * dt), 6f), 14f);
            }
        }
        else
        {
            if (plantado) Lanzar(Media());                                      // la última mano se ha levantado
            // gravedad propia, más ligera que la normal
            Velocidad += Physics.gravity * gravedad * dt;
        }
        // resbalas al salir lanzado y te paras del todo cuando ya vas despacio
        float roza = n > 0 ? 0f : new Vector2(Velocidad.x, Velocidad.z).magnitude > 0.7f ? 0.4f : 0.9f;
        if (roce.dynamicFriction != roza) roce.dynamicFriction = roce.staticFriction = roza;
        posAntes = cuerpo.position;
    }

    Vector3 Media()
    {
        if (empuje.Count == 0) return Vector3.zero;
        Vector3 s = Vector3.zero; foreach (var v in empuje) s += v;
        return s / empuje.Count;
    }

    void Lanzar(Vector3 media)
    {
        Vector3 v = media * fuerzaEmpujon;
        if (v.magnitude < velocidadMinima) v = Vector3.zero;
        Vector3 plano = new Vector3(v.x, 0f, v.z);
        if (inercia.magnitude > plano.magnitude && Vector3.Dot(inercia, plano) >= 0f) v = new Vector3(inercia.x, v.y, inercia.z);
        Velocidad = Vector3.ClampMagnitude(v, velocidadMaxima);
        empuje.Clear(); pedido = inercia = vManoAntes = Vector3.zero;
    }

    /// Mano libre: ¿ha tocado algo entre donde estaba y donde está?
    void Buscar(Mano m, Vector3 pos, Vector3 mov, Vector3 vCuerpo, float dt)
    {
        m.lanzada -= dt;
        Vector3 camino = pos - m.mundo; float largo = camino.magnitude; Vector3 normal; float dentro;
        if (largo > 1e-5f && Physics.SphereCast(m.mundo, radioMano, camino / largo, out var g, largo, capasSuelo, QueryTriggerInteraction.Ignore))
        { normal = g.normal; dentro = Mathf.Max(0f, -Vector3.Dot(camino - camino / largo * g.distance, normal)); }
        else if (!Dentro(pos, out normal, out dentro)) { if (!Physics.CheckSphere(pos, radioMano + soltarA, capasSuelo, QueryTriggerInteraction.Ignore)) m.lanzada = 0f; return; }
        // recién empujado, la mano que se arrastra detrás no frena; si vuelves a apretar contra la superficie, sí se planta
        if (m.lanzada > 0f && Vector3.Dot(mov, normal) / dt > -0.35f) return;
        m.apoyada = true; m.normal = normal; m.separacion = -dentro; m.lanzada = 0f;
        // el golpe de la mano hace ruido: cuanto más fuerte, más lejos lo oyen los monstruos
        float fuerza = (m.velocidad + vCuerpo).magnitude;
        Ruido.Emitir(pos, Mathf.Clamp(3f + fuerza * 4f, 3f, 16f));
        Sonidos.Reproducir(Sonidos.Palmada, pos, Mathf.Clamp(0.2f + fuerza * 0.15f, 0.2f, 0.8f), Random.Range(0.92f, 1.08f), 10f);
    }

    /// Mano plantada: cuánto se ha separado de la superficie, y si se suelta.
    void Seguir(Mano m, Vector3 pos, Vector3 mov, Vector3 hecho)
    {
        m.separacion = Mathf.Max(m.separacion + Vector3.Dot(hecho, m.normal), -0.03f - BLANDO) + Vector3.Dot(mov, m.normal);
        const float ATRAS = 0.12f;
        if (Physics.SphereCast(pos + m.normal * ATRAS, radioMano, -m.normal, out var g, ATRAS + 0.1f, capasSuelo, QueryTriggerInteraction.Ignore) && Vector3.Dot(g.normal, m.normal) > 0.6f)
        { m.separacion = g.distance - ATRAS; m.normal = Vector3.Slerp(m.normal, g.normal, 0.4f).normalized; }
        else if (!Physics.CheckSphere(pos, radioMano + 0.06f, capasSuelo, QueryTriggerInteraction.Ignore)) m.separacion = 1f;      // se acabó la superficie
        if (m.separacion > soltarA) { m.apoyada = false; m.lanzada = 0f; }
    }

    static readonly Collider[] cerca = new Collider[16];
    SphereCollider sonda;

    /// La mano ya está metida en algo (sin haber pasado por fuera): por dónde se sale y cuánto falta.
    bool Dentro(Vector3 pos, out Vector3 normal, out float dentro)
    {
        normal = Vector3.up; dentro = 0f;
        int k = Physics.OverlapSphereNonAlloc(pos, radioMano, cerca, capasSuelo, QueryTriggerInteraction.Ignore);
        if (k == 0) return false;
        if (!sonda)
        {
            var go = new GameObject("Sonda_manos") { layer = 2 }; go.transform.position = Vector3.down * 500f;
            sonda = go.AddComponent<SphereCollider>(); sonda.isTrigger = true; sonda.radius = radioMano;
        }
        for (int i = 0; i < k; i++)
            if (cerca[i].attachedRigidbody != cuerpo && Physics.ComputePenetration(sonda, pos, Quaternion.identity, cerca[i], cerca[i].transform.position, cerca[i].transform.rotation, out var d, out var cuanto) && cuanto > dentro)
            { dentro = cuanto; normal = d; }
        return dentro > 0f;
    }

    void OnDestroy() { if (sonda) Destroy(sonda.gameObject); if (roce) Destroy(roce); }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green;
        if (izquierda != null && mandoIzquierdo) Gizmos.DrawWireSphere(Punto(izquierda), radioMano);
        if (derecha != null && mandoDerecho) Gizmos.DrawWireSphere(Punto(derecha), radioMano);
    }
}
