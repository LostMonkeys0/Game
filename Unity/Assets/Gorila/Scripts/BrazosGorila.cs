// El cuerpo del gorila en primera persona: hombros, brazos y manos pegados al cuerpo.
// Va colocado bajo la cámara, sin cabeza (no tapa la vista), y cada brazo se dobla solo (IK de dos huesos)
// para que la muñeca llegue a donde le dicen: en PC, ControlesPC (andando a cuatro patas); en las gafas,
// MovimientoBrazosVR (donde tienes los mandos). En las gafas el cuerpo gira con la cabeza.
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public class BrazosGorila : MonoBehaviour
{
    public const float LARGO_BRAZOS = 1.3f;     // brazos de gorila: más largos que los del modelo, para llegar al suelo

    public Vector3 munecaI, munecaD;            // a dónde van las muñecas (mundo)
    public float inclinacion;                   // grados que se echa el pecho hacia delante
    public Transform camara;
    public bool vr;                             // en las gafas: el cuerpo sigue el giro de la cabeza, no el del jugador
    float guinadaVR; bool guinadaLista, escalaLista; float escalaVR = 1f;
    Quaternion Marco => vr ? Quaternion.Euler(0f, guinadaVR, 0f) : transform.parent.rotation;

    class Brazo { public Transform hombro, brazo, antebrazo, mano; public List<(Transform b, Transform p)> dedos = new List<(Transform, Transform)>(); public float lado; }
    Brazo izq, der;
    Transform torso, cabeza;
    Vector3 puntoLocal;                          // dónde estaban los ojos del modelo, en su espacio
    Quaternion giroBase;
    readonly Dictionary<Transform, Quaternion> reposo = new Dictionary<Transform, Quaternion>();
    bool listo;

    public bool Listo => listo;
    public Vector3 Hombro(float lado) => (lado < 0 ? izq : der).brazo.position;
    public float Alcance { get; private set; }

    Transform Hueso(string n)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true)) if (t.name == n) return t;
        return null;
    }

    public void Preparar(Transform cam)
    {
        camara = cam;
        if (listo) return;
        var anim = GetComponent<Animator>(); if (anim) anim.enabled = false;
        foreach (var r in GetComponentsInChildren<SkinnedMeshRenderer>(true)) { r.updateWhenOffscreen = true; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; }
        torso = Hueso("Torso"); cabeza = Hueso("Cabeza");
        // que mire hacia delante (+Z del jugador): con su hombro derecho a la derecha
        transform.localRotation = Quaternion.identity; transform.localPosition = Vector3.zero; transform.localScale = Vector3.one;
        Vector3 derecha = transform.InverseTransformDirection(Hueso("Brazo.R").position - Hueso("Brazo.L").position);
        Vector3 f = Vector3.Cross(derecha, Vector3.up); f.y = 0f;
        giroBase = Quaternion.Euler(0f, -Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg, 0f);
        transform.localRotation = giroBase;
        // los ojos: por encima y bastante por delante de los hombros (si no, el pecho tapa la vista al mirar abajo)
        Vector3 hombros = (Hueso("Brazo.R").position + Hueso("Brazo.L").position) * 0.5f;
        puntoLocal = transform.InverseTransformPoint(hombros + Vector3.up * 0.28f + transform.parent.forward * 0.42f);

        izq = HacerBrazo("L", -1f); der = HacerBrazo("R", 1f);
        // el modelo puede venir con los lados cambiados: izquierdo es el que queda a la izquierda
        if (Vector3.Dot(izq.brazo.position - der.brazo.position, transform.parent.right) > 0f) { var x = izq; izq = der; der = x; izq.lado = -1f; der.lado = 1f; }
        foreach (var b in new[] { izq, der }) b.brazo.localScale = Vector3.one * LARGO_BRAZOS;
        Alcance = (Vector3.Distance(izq.brazo.position, izq.antebrazo.position) + Vector3.Distance(izq.antebrazo.position, izq.mano.position));
        cabeza.localScale = Vector3.one * 0.001f;          // sin cabeza: la cámara está ahí
        foreach (var t in GetComponentsInChildren<Transform>(true)) reposo[t] = t.localRotation;
        munecaI = izq.mano.position; munecaD = der.mano.position;
        listo = true;
    }

    Brazo HacerBrazo(string s, float lado)
    {
        var b = new Brazo { lado = lado, hombro = Hueso("Hombro." + s), brazo = Hueso("Brazo." + s), antebrazo = Hueso("Antebrazo." + s), mano = Hueso("Mano." + s) };
        for (int i = 1; i <= 3; i++) b.dedos.Add((Hueso("Dedo" + i + "." + s), Hueso("Dedo" + i + "_punta." + s)));
        return b;
    }

    void LateUpdate()
    {
        if (!listo) return;
        foreach (var kv in reposo) kv.Key.localRotation = kv.Value;
        // el cuerpo, con los ojos donde está la cámara
        if (vr)
        {
            Vector3 mira = camara.forward; mira.y = 0f;
            if (mira.sqrMagnitude < 0.01f) mira = camara.up * -Mathf.Sign(camara.forward.y); mira.y = 0f;
            float objetivo = Mathf.Atan2(mira.x, mira.z) * Mathf.Rad2Deg;
            guinadaVR = guinadaLista ? Mathf.LerpAngle(guinadaVR, objetivo, 1f - Mathf.Exp(-6f * Time.deltaTime)) : objetivo; guinadaLista = true;
        }
        if (vr && puntoLocal.y > 0.1f)
        {
            // en las gafas el suelo está a tu cadera: el gorila es más bajo. Se encoge para que sus ojos estén en los tuyos,
            // pero los brazos no: así siguen llegando a tus manos.
            float s = Mathf.Clamp((camara.position.y - transform.parent.position.y) / puntoLocal.y, 0.3f, 1.3f);
            escalaVR = escalaLista ? Mathf.Lerp(escalaVR, s, 1f - Mathf.Exp(-4f * Time.deltaTime)) : s; escalaLista = true;
            transform.localScale = Vector3.one * escalaVR;
            foreach (var b in new[] { izq, der }) { b.brazo.localScale = Vector3.one * (LARGO_BRAZOS / escalaVR); b.mano.localScale = Vector3.one * (0.8f / LARGO_BRAZOS); }   // manos de tamaño normal
        }
        transform.rotation = Marco * giroBase;
        transform.position += camara.position - transform.TransformPoint(puntoLocal);
        if (torso) torso.rotation = Quaternion.AngleAxis(inclinacion, Marco * Vector3.right) * torso.rotation;
        Resolver(izq, munecaI); Resolver(der, munecaD);
    }

    void Resolver(Brazo b, Vector3 t)
    {
        Transform a = b.brazo, c = b.antebrazo, m = b.mano;
        Vector3 A = a.position; float la = Vector3.Distance(A, c.position), lb = Vector3.Distance(c.position, m.position);
        Vector3 d = t - A; float dist = Mathf.Clamp(d.magnitude, Mathf.Abs(la - lb) + 0.01f, la + lb - 0.005f);
        Vector3 dir = d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.down;
        Quaternion mq = Marco; Vector3 jr = mq * Vector3.right, jf = mq * Vector3.forward;
        // el codo, hacia fuera y hacia atrás (como apoyan los gorilas)
        Vector3 polo = jr * b.lado * 0.8f - jf * 0.6f + Vector3.down * 0.2f;
        Vector3 perp = Vector3.ProjectOnPlane(polo, dir); perp = perp.sqrMagnitude > 1e-6f ? perp.normalized : Vector3.Cross(dir, jr).normalized;
        float cosA = Mathf.Clamp((la * la + dist * dist - lb * lb) / (2f * la * dist), -1f, 1f), ang = Mathf.Acos(cosA);
        Vector3 codo = A + (dir * Mathf.Cos(ang) + perp * Mathf.Sin(ang)) * la;
        a.rotation = Quaternion.FromToRotation(c.position - A, codo - A) * a.rotation;
        c.rotation = Quaternion.FromToRotation(m.position - c.position, A + dir * dist - c.position) * c.rotation;
        // la mano sigue al antebrazo, pero con los nudillos hacia el suelo: dedos doblados hacia atrás
        foreach (var (db, dp) in b.dedos)
        {
            if (!db) continue;
            Vector3 fd = (dp ? dp.position : db.position + Vector3.down * 0.05f) - db.position;
            Vector3 eje = Vector3.Cross(fd, -jf); if (eje.sqrMagnitude < 1e-6f) eje = jr;
            db.rotation = Quaternion.AngleAxis(75f, eje.normalized) * db.rotation;
            if (dp) dp.rotation = Quaternion.AngleAxis(55f, eje.normalized) * dp.rotation;
        }
    }
}
