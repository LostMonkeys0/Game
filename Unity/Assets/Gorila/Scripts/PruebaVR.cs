// Prueba del movimiento de las gafas sin gafas: mueve la cabeza y los mandos como lo haría una persona y comprueba
// que se anda con las manos, se salta, no se atraviesan paredes y el cuerpo no se va solo.
//   LostMonkeys.exe -prueba <carpeta> -vr -logFile <log>
#if LOSTMONKEYS_PC
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.SceneManagement;

[DefaultExecutionOrder(1000)]      // mira después de que el movimiento haya hecho lo suyo
public class PruebaVR : MonoBehaviour
{
    static string carpeta;
    int fallos;
    MovimientoBrazosVR mov; Rigidbody rb; Transform cab, mI, mD;
    // lo que hace la persona en su habitación (x derecha, y arriba, z adelante): ojos a 1,6 m, el suelo del juego queda a 0,88
    const float OJOS = 1.6f, CADERA = OJOS * 0.55f;
    Vector3 cabeza = new Vector3(0f, OJOS, 0f), manoI = new Vector3(-0.22f, 1.15f, 0.3f), manoD = new Vector3(0.22f, 1.15f, 0.3f);
    readonly System.Collections.Generic.List<string> paso = new System.Collections.Generic.List<string>();
    float guinada; int cruces; Vector3 cabAntes; bool vigilar;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Arrancar()
    {
        var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, "-prueba");
        if (i < 0 || i + 1 >= a.Length || !a.Contains("-vr")) return;
        carpeta = a[i + 1]; Directory.CreateDirectory(carpeta);
        Application.runInBackground = true; AudioListener.volume = 0f; Application.targetFrameRate = 72;
        var p = new GameObject("PruebaVR").AddComponent<PruebaVR>(); DontDestroyOnLoad(p.gameObject);
        SceneManager.sceneLoaded += (e, m) => p.Preparar();
    }

    void Preparar()
    {
        Debug.Log("PRUEBA nivel cargado"); mov = FindAnyObjectByType<MovimientoBrazosVR>(); if (!mov) return;
        // sin gafas: fuera todo lo que mueve la cámara y los mandos por su cuenta; los movemos aquí
        foreach (var b in mov.GetComponentsInChildren<MonoBehaviour>(true))
            if (b && b != mov && !b.GetType().Name.StartsWith("UniversalAdditional")) b.enabled = false;
        rb = mov.GetComponent<Rigidbody>(); cab = mov.cabeza; mI = mov.mandoIzquierdo; mD = mov.mandoDerecho;
        foreach (var m in new[] { mI, mD }) for (var t = m; t && t != mov.transform; t = t.parent) t.gameObject.SetActive(true);
        cab.parent.localPosition = Vector3.zero; cab.GetComponent<Camera>().fieldOfView = 90f;
        Poner();
    }

    Vector3 Girar(Vector3 p) => Quaternion.Euler(0f, guinada, 0f) * p;
    void Poner()
    {
        if (!cab) return;
        cab.localPosition = Girar(cabeza); cab.localRotation = Quaternion.Euler(0f, guinada, 0f);
        mI.localPosition = Girar(manoI); mD.localPosition = Girar(manoD); mI.localRotation = mD.localRotation = Quaternion.Euler(35f, guinada, 0f);
    }

    void Update()
    {
        Poner();
        foreach (var m in MonstruoIA.Todos) if (m.enabled) { m.enabled = false; m.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; m.transform.position = Vector3.up * 60f; break; }
    }
    void FixedUpdate()
    {
        if (!vigilar || !cab) return;
        Vector3 ahora = Cabeza;
        // nada va a más de 14 m/s (0,2 m por paso): un salto así de grande es que el juego te ha llevado a otro sitio (trampas sin vida, salida)
        float salto = (ahora - cabAntes).magnitude;
        if (salto > 1f) Debug.Log("PRUEBA   el juego lo lleva a otro sitio: " + cabAntes.ToString("F1") + " -> " + ahora.ToString("F1"));
        else if (Physics.Linecast(cabAntes, ahora, out var g, mov.capasSuelo, QueryTriggerInteraction.Ignore)) { cruces++; Debug.Log("PRUEBA   la cabeza cruza " + g.collider.name + " " + g.collider.GetType().Name + " " + g.collider.bounds.ToString("F2") + " en " + g.point.ToString("F2") + " normal " + g.normal.ToString("F2") + ": " + string.Join(" > ", paso)); }
        paso.Add(ahora.ToString("F2") + " cuerpo " + rb.position.ToString("F2") + " " + mov.Detalle); if (paso.Count > 6) paso.RemoveAt(0);
        cabAntes = ahora;
    }
    Vector3 Cabeza => rb.position + (cab.position - mov.transform.position);

    void OnGUI() { GUI.color = Color.yellow; GUI.Label(new Rect(10, 10, 900, 60), "<size=24><b>PRUEBA AUTOMÁTICA: se mueve sola, no la cierres</b></size>"); }

    void Decir(string que, bool bien, string detalle) { if (!bien) fallos++; Debug.Log("PRUEBA " + (bien ? "OK    " : "FALLO ") + que + ": " + detalle); }
    IEnumerator Foto(string n) { if (Application.isBatchMode) yield break; ScreenCapture.CaptureScreenshot(Path.Combine(carpeta, n + ".png")); yield return null; yield return null; }
    Vector3 Pos => rb.position;
    float Suelo() => Physics.Raycast(cab.position, Vector3.down, out var h, 20f, mov.capasSuelo, QueryTriggerInteraction.Ignore) ? h.point.y : float.NaN;

    void Reposo() { cabeza = new Vector3(0f, OJOS, 0f); manoI = new Vector3(-0.22f, 1.15f, 0.3f); manoD = new Vector3(0.22f, 1.15f, 0.3f); }
    IEnumerator Ir(Vector3 p, float g = float.NaN)
    {
        vigilar = false; Vida.Curar(Vida.MAXIMA);
        // la salida de las minas cargaría el nivel siguiente a mitad de la prueba
        foreach (var s in FindObjectsByType<SalidaNivel>(FindObjectsSortMode.None)) foreach (var k in s.GetComponents<Collider>()) if (k.enabled) { k.enabled = false; Debug.Log("PRUEBA salida apagada en " + s.transform.position.ToString("F1")); }
        Reposo(); if (!float.IsNaN(g)) guinada = g;
        Poner(); mov.Recolocar(p + Vector3.up * 0.05f); yield return new WaitForSeconds(0.5f);
        cabAntes = Cabeza; vigilar = true;
    }

    // una mano: va adelante por el aire, baja, y empuja hacia atrás pegada al suelo
    static Vector3 Brazada(float u, float lado, float hondo)
    {
        u = Mathf.Repeat(u, 1f); float x = lado * 0.24f, abajo = CADERA + 0.07f - hondo;
        if (u < 0.45f) return new Vector3(x, abajo, Mathf.Lerp(0.42f, -0.22f, u / 0.45f));                // empuja
        float k = (u - 0.45f) / 0.55f; return new Vector3(x, abajo + 0.22f * Mathf.Sin(k * Mathf.PI), Mathf.Lerp(-0.22f, 0.42f, k * k * (3f - 2f * k)));
    }
    IEnumerator Andar(float seg, float porSegundo, float hondo = 0.02f)
    {
        for (float t = 0f; t < seg; t += Time.deltaTime) { manoI = Brazada(t * porSegundo, -1f, hondo); manoD = Brazada(t * porSegundo + 0.5f, 1f, hondo); yield return null; }
    }
    IEnumerator Llevar(Vector3 i, Vector3 d, float seg)
    {
        Vector3 a = manoI, b = manoD; for (float t = 0f; t < seg; t += Time.deltaTime) { manoI = Vector3.Lerp(a, i, t / seg); manoD = Vector3.Lerp(b, d, t / seg); yield return null; }
        manoI = i; manoD = d; yield return null;
    }

    float tTraza; void Trazar() { if (Time.time < tTraza) return; tTraza = Time.time + 0.15f; Debug.Log("PRUEBA~ " + Pos.ToString("F2") + " " + mov.Detalle + " fps " + (1f / Time.smoothDeltaTime).ToString("F0")); }
    static float Libre(Vector3 p, float g) => Physics.SphereCast(p + Vector3.up * 0.6f, 0.3f, Quaternion.Euler(0f, g, 0f) * Vector3.forward, out var h, 60f, 1, QueryTriggerInteraction.Ignore) ? h.distance : 60f;

    IEnumerator Start()
    {
        yield return new WaitForSeconds(3.4f);
        float alto = cab.position.y - Suelo();
        Decir("el suelo queda a la altura de la cadera", Mathf.Abs(alto - (OJOS - CADERA)) < 0.05f, "ojos a " + alto.ToString("F2") + " m del suelo del juego");

        // botones de calidad: se tocan con la mano
        yield return new WaitForSeconds(1f); yield return Foto("vr_menu");
        int antes = MenuCalidad.Actual; var menu = FindAnyObjectByType<MenuCalidad>();
        if (menu)
        {
            Vector3 L(int i) => cab.parent.InverseTransformPoint(menu.transform.TransformPoint(new Vector3((i - 1) * 0.2f, 0f, 0f)));
            int otro = antes == 0 ? 1 : 0; Vector3 dest = Quaternion.Euler(0f, -guinada, 0f) * L(otro); yield return Llevar(manoI, dest, 0.4f); yield return new WaitForSeconds(0.2f);
            Decir("la calidad se cambia tocando", MenuCalidad.Actual == otro, MenuCalidad.NOMBRES[antes] + " -> " + MenuCalidad.NOMBRES[MenuCalidad.Actual]); MenuCalidad.Poner(antes);
        }
        else Decir("la calidad se cambia tocando", false, "no hay menú");

        var puntos = NivelBunker.Instancia.puntos;
        // la recta más larga del laberinto y del búnker para andar
        Vector3 recta = puntos[0]; float rumbo = 0f, mejor = 0f;
        foreach (var p in puntos.Where((x, i) => i % 5 == 0 && x.y > -6f)) for (int g = 0; g < 360; g += 30) { if (Physics.CheckSphere(p + Vector3.up * 0.65f, 0.55f, 1, QueryTriggerInteraction.Ignore)) break; float d = Libre(p, g); if (d < 45f && d > mejor) { mejor = d; recta = p; rumbo = g; } }
        Debug.Log("PRUEBA recta de " + mejor.ToString("F0") + " m en " + recta.ToString("F1"));

        // quieto: no se va solo
        yield return Ir(recta, rumbo); Vector3 a = Pos; yield return new WaitForSeconds(2f);
        Decir("quieto no se mueve", (Pos - a).magnitude < 0.03f, (Pos - a).ToString("F3"));
        // brazos colgando: las manos quedan bajo el suelo del juego, así que te apoyas en ellas sin salir disparado
        yield return Llevar(new Vector3(-0.25f, 0.76f, 0.05f), new Vector3(0.25f, 0.76f, 0.05f), 0.5f); yield return new WaitForSeconds(0.6f); a = Pos; float suelo = Suelo(); Trazar(); yield return new WaitForSeconds(2f); Trazar();
        Decir("brazos colgando: estable", (Pos - a).magnitude < 0.03f && Pos.y - suelo < 0.35f, "se mueve " + (Pos - a).magnitude.ToString("F3") + ", sube " + (Pos.y - suelo).ToString("F2") + " m, manos plantadas " + mov.ManosPlantadas);

        // andar con las manos: despacio, normal y rápido
        foreach (var (nombre, ritmo, min) in new[] { ("despacio", 0.6f, 1.5f), ("normal", 1f, 3.5f), ("deprisa", 1.6f, 6f) })
        {
            yield return Ir(recta, rumbo); a = Pos; float yMax = 0f; float s0 = Suelo();
            var c = StartCoroutine(Andar(5f, ritmo)); for (float t = 0f; t < 4.9f; t += Time.deltaTime) { yMax = Mathf.Max(yMax, Pos.y - s0); Trazar(); if (nombre == "normal" && Mathf.Abs(t - 2f) < 0.008f) yield return Foto("vr_andar"); yield return null; }
            yield return c; Vector3 v = Quaternion.Euler(0f, -rumbo, 0f) * (Pos - a);
            Decir("andar " + nombre, (v.z > min || v.z > mejor - 1.5f) && Mathf.Abs(v.x) < 0.25f * v.z + 0.3f && yMax < 0.45f, v.z.ToString("F1") + " m en 5 s (" + (v.z / 5f).ToString("F1") + " m/s), se tuerce " + v.x.ToString("F1") + " m, bota hasta " + yMax.ToString("F2") + " m");
            Reposo(); a = Pos; yield return new WaitForSeconds(1.5f); Vector3 q = Pos; yield return new WaitForSeconds(0.5f);
            Decir("  y se para", (Pos - q).magnitude < 0.05f, "resbala " + (q - a).magnitude.ToString("F1") + " m");
        }
        // apoyar y frenar: la mano quieta en el suelo te para
        yield return Ir(recta, rumbo); yield return Andar(2f, 1.2f);
        yield return Llevar(new Vector3(-0.24f, 0.93f, 0.3f), new Vector3(0.24f, 0.93f, 0.3f), 0.08f); yield return new WaitForSeconds(0.7f); a = Pos; yield return new WaitForSeconds(1f);
        Decir("las manos quietas frenan", (Pos - a).magnitude < 0.05f, (Pos - a).magnitude.ToString("F3") + " m");

        // saltar: las dos manos empujan el suelo hacia abajo
        yield return Ir(recta, rumbo); suelo = Suelo(); float y0 = Pos.y;
        yield return Llevar(new Vector3(-0.25f, 1.0f, 0.15f), new Vector3(0.25f, 1.0f, 0.15f), 0.3f); yield return Llevar(new Vector3(-0.25f, 0.62f, 0.1f), new Vector3(0.25f, 0.62f, 0.1f), 0.14f);
        float sube = 0f; var ll = StartCoroutine(Llevar(new Vector3(-0.25f, 1.2f, 0.2f), new Vector3(0.25f, 1.2f, 0.2f), 0.35f)); for (float t = 0f; t < 2f; t += Time.deltaTime) { sube = Mathf.Max(sube, Pos.y - y0); yield return null; }
        yield return ll; Decir("saltar con las dos manos", sube > 0.6f && sube < 3f, "sube " + sube.ToString("F2") + " m");
        // caer: sin rebotar, con y sin manos
        foreach (bool conManos in new[] { false, true })
        {
            yield return Ir(recta, rumbo); suelo = Suelo(); vigilar = false; float techo = Physics.SphereCast(cab.position, 0.2f, Vector3.up, out var ht, 1.5f, 1) ? ht.distance : 1.5f;
            if (conManos) { manoI = new Vector3(-0.25f, 0.9f, 0.2f); manoD = new Vector3(0.25f, 0.9f, 0.2f); Poner(); }
            mov.Recolocar(new Vector3(Pos.x, suelo + Mathf.Max(0.5f, techo - 0.1f), Pos.z)); float min = 9f, bota = 0f;
            for (float t = 0f; t < 2f; t += Time.deltaTime) { float y = Pos.y - suelo; if (y < min) min = y; else bota = Mathf.Max(bota, y - min); yield return null; }
            Decir("caer " + (conManos ? "sobre las manos" : "sin manos") + " no rebota", bota < 0.12f && min > -0.06f, "bota " + bota.ToString("F2") + " m, más bajo " + min.ToString("F2"));
        }

        // paredes: contra ellas en 24 sitios, andando con las manos y también andando de verdad por la habitación
        var rnd = new System.Random(5); int total = 0, enganchado = 0; cruces = 0;
        for (int i = 0; i < 24; i++)
        {
            var p = puntos[rnd.Next(puntos.Length)]; if (Physics.CheckSphere(p + Vector3.up * 0.65f, 0.35f, 1, QueryTriggerInteraction.Ignore)) { i--; continue; } float g = rnd.Next(24) * 15f, d = Libre(p, g); if (d > 6f || d < 0.4f) { i--; if (total++ > 3000) break; continue; }
            yield return Ir(p, g); int c0 = cruces; a = cab.position;
            if (i % 2 == 0) yield return Andar(3f, 1.8f, 0.03f);
            else { for (float t = 0f; t < 1f; t += Time.deltaTime) { float z = 3f * t; cabeza.z = z; manoI = new Vector3(-0.22f, 1.15f, 0.3f + z); manoD = new Vector3(0.22f, 1.15f, 0.3f + z); yield return null; } yield return new WaitForSeconds(0.3f); }
            if (Physics.CheckSphere(Cabeza, 0.09f, 1, QueryTriggerInteraction.Ignore)) { enganchado++; Debug.Log("PRUEBA   cabeza metida en algo en " + cab.position.ToString("F2") + " (" + (i % 2 == 0 ? "manos" : "andando") + ")"); }
            if (cruces > c0) Debug.Log("PRUEBA   sitio " + i + " " + p.ToString("F1") + " rumbo " + g + " " + (i % 2 == 0 ? "manos" : "andando"));
        }
        Decir("no atraviesa paredes", cruces == 0, cruces + " cruces en 24 intentos");
        Decir("la cabeza no queda dentro de una pared", enganchado == 0, enganchado + " de 24");

        // empujarse de una pared: las manos contra ella te mandan hacia atrás
        {
            Vector3 p = default; float g = 0f; foreach (var x in puntos) { bool ok = false; for (int k = 0; k < 360 && !ok; k += 15) { float d = Libre(x, k); if (d > 0.35f && d < 0.6f && Libre(x, k + 180f) > 3f) { p = x; g = k; ok = true; } } if (ok) break; }
            yield return Ir(p, g); a = Pos; Physics.Raycast(cab.position, cab.forward, out var w, 3f, 1, QueryTriggerInteraction.Ignore);
            float z = w.distance - 0.1f; yield return Llevar(new Vector3(-0.2f, 1.3f, z - 0.1f), new Vector3(0.2f, 1.3f, z - 0.1f), 0.3f); yield return Llevar(new Vector3(-0.2f, 1.3f, z + 0.35f), new Vector3(0.2f, 1.3f, z + 0.35f), 0.18f); Reposo(); yield return new WaitForSeconds(1f);
            float atras = -Vector3.Dot(Pos - a, Quaternion.Euler(0f, g, 0f) * Vector3.forward); Decir("empujarse de una pared", atras > 0.4f, "retrocede " + atras.ToString("F1") + " m");
        }
        Debug.Log("PRUEBA FIN fallos=" + fallos); yield return new WaitForSeconds(0.3f); Application.Quit(fallos);
    }
}
#endif
