// Prueba automática del emulador de PC: un robot maneja al jugador en el juego ya compilado y comprueba
// que anda, salta, usa las escaleras, baja de nivel, cambia el monstruo y lo atrapan.
//   LostMonkeys.exe -prueba <carpeta para las capturas> -logFile <log>
#if LOSTMONKEYS_PC
using System.Collections;
using System.IO;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public class PruebaPC : MonoBehaviour
{
    static string carpeta;
    ControlesPC.Entrada e;
    int fallos, errores;
    readonly System.Collections.Generic.HashSet<string> sonaron = new System.Collections.Generic.HashSet<string>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Arrancar()
    {
        var a = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(a, "-prueba");
        if (i < 0 || i + 1 >= a.Length) return;
        carpeta = a[i + 1]; Directory.CreateDirectory(carpeta);
        Application.runInBackground = true; AudioListener.volume = 0f;
        InputSystem.settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;   // la prueba puede estar detrás de otra ventana
        var p = new GameObject("PruebaPC").AddComponent<PruebaPC>();
        DontDestroyOnLoad(p.gameObject);
        ControlesPC.Simulada = () => { var x = p.e; p.e.saltar = false; p.e.mirar = Vector2.zero; return x; };
        Application.logMessageReceived += (m, s, t) =>
        { if (t == LogType.Exception || t == LogType.Error) { p.errores++; } };
    }

    void Decir(string que, bool bien, string detalle)
    { if (!bien) fallos++; Debug.Log("PRUEBA " + (bien ? "OK    " : "FALLO ") + que + ": " + detalle); }

    IEnumerator Foto(string n) { ScreenCapture.CaptureScreenshot(Path.Combine(carpeta, n + ".png")); yield return null; yield return null; }

    static MonstruoIA Monstruo => FindAnyObjectByType<MonstruoIA>();
    static string Tipo => Monstruo ? Monstruo.name : "ninguno";

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(10, 10, 900, 60), "<size=24><b>PRUEBA AUTOMÁTICA: se mueve sola, no la cierres</b></size>");
    }

    static bool Acercar(ControlesPC c, MonstruoIA mon, float min, float max)
    {
        Vector3 desde = mon.transform.position;
        for (int i = 0; i < 3000; i++)
        {
            var q = Random.insideUnitCircle.normalized * Random.Range(min, max);
            if (!UnityEngine.AI.NavMesh.SamplePosition(desde + new Vector3(q.x, 0f, q.y), out var h, 0.8f, UnityEngine.AI.NavMesh.AllAreas)) continue;
            if (Physics.Linecast(h.position + Vector3.up * 1.5f, desde + Vector3.up * 1.5f, 1, QueryTriggerInteraction.Ignore)) continue;
            c.Teletransportar(h.position + Vector3.up * 0.05f);
            Vector3 v = desde - h.position; c.guinada = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; c.cabeceo = 0f;
            return true;
        }
        return false;
    }

    /// "-fotos": solo unas capturas rápidas para mirar la imagen, y se cierra.
    IEnumerator Fotos(ControlesPC c)
    {
        var mon = Monstruo; mon.velocidadCorrer = mon.velocidadCaminar = 0.01f;
        yield return new WaitForSeconds(2.2f);
        Acercar(c, mon, 3.5f, 6f); yield return null; yield return null; yield return Foto("monstruo");
        int f0 = Time.frameCount; float r0 = Time.realtimeSinceStartup; yield return new WaitForSeconds(2f);
        Debug.Log("PRUEBA fps en ventana " + Screen.width + "x" + Screen.height + ": " + ((Time.frameCount - f0) / (Time.realtimeSinceStartup - r0)).ToString("F0"));
        mon.enabled = false; LuzParpadeante.Energia = 0f; yield return null; yield return null; yield return Foto("apagon"); LuzParpadeante.Energia = 1f;
        c.Teletransportar(FindAnyObjectByType<SalidaNivel>().transform.position + new Vector3(2.5f, 0.2f, 0f)); c.guinada = -90f; yield return null; yield return null; yield return Foto("minas");
        yield return new WaitForSeconds(0.5f);
        Application.Quit(0);
    }

    IEnumerator Start()
    {
        Sonidos.AlReproducir += s => { if (s.clip && sonaron.Add(s.clip.name)) Debug.Log("PRUEBA suena " + s.clip.name + " " + s.clip.length.ToString("F1") + " s"); };
        yield return new WaitForSeconds(1.5f);
        yield return Foto("1_inicio");
        var c = ControlesPC.Inst;
        if (System.Environment.GetCommandLineArgs().Contains("-fotos")) { yield return Fotos(c); yield break; }
        Decir("jugador", c != null && Camera.main != null, c ? "pos " + c.transform.position.ToString("F2") + " cámara " + Camera.main.transform.position.ToString("F2") : "no hay");
        Decir("monstruo nivel 0", Monstruo != null, Tipo);
        var mon = Monstruo; if (mon) mon.enabled = false;      // que no moleste mientras se prueba lo demás

        string cargados = string.Join(" ", new[] { "rugido", "grito", "grunido_1", "grunido_2", "ataque_1", "ataque_2", "electricidad", "chispa_1", "chispa_2", "chispa_3" }
            .Where(n => { var s = Resources.Load<AudioClip>("Sonidos/" + n); var m = s ? new float[s.samples * s.channels] : null; return s && s.frequency == Sonidos.HZ && s.GetData(m, 0) && m.Max() > 0.3f; }));
        Decir("sonidos grabados", cargados.Split(' ').Length == 10, cargados);

        // andar hacia donde haya más sitio
        float mejor = 0f;
        for (int g = 0; g < 360; g += 30)
        {
            float d = Physics.Raycast(Camera.main.transform.position, Quaternion.Euler(0, g, 0) * Vector3.forward, out var h, 60f, 1, QueryTriggerInteraction.Ignore) ? h.distance : 60f;
            if (d > mejor) { mejor = d; c.guinada = g; }
        }
        Vector3 p0 = c.transform.position;
        e.mover = Vector2.up; yield return new WaitForSeconds(1.2f);
        yield return Foto("2_andando");
        float andado = Vector3.Distance(p0, c.transform.position);
        Decir("andar", andado > 2.5f, andado.ToString("F1") + " m en 1.2 s");
        p0 = c.transform.position; e.correr = true; yield return new WaitForSeconds(1f); e.correr = false;
        Decir("correr", Vector3.Distance(p0, c.transform.position) > 3.5f, Vector3.Distance(p0, c.transform.position).ToString("F1") + " m en 1 s");
        e.mover = Vector2.zero; yield return new WaitForSeconds(0.3f);
        float y0 = c.transform.position.y, alto = 0f; e.saltar = true;
        for (float t = 0f; t < 0.8f; t += Time.deltaTime) { alto = Mathf.Max(alto, c.transform.position.y - y0); yield return null; }
        Decir("saltar", alto > 0.4f, alto.ToString("F2") + " m");

        // cada escalera: de abajo arriba, de cara a ella
        foreach (var z in FindObjectsByType<BoxCollider>().Where(b => b.name.StartsWith("LADDERZONE")).OrderBy(b => b.name))
        {
            var b = z.bounds;
            c.Teletransportar(new Vector3(b.center.x, b.min.y + 0.15f, b.center.z)); c.cabeceo = 0f;
            // delante de la escalera: sitio libre de abajo arriba, con la escalera justo enfrente
            bool sitio = false;
            for (int g = 0; g < 360 && !sitio; g += 90)
                for (float d = 0.2f; d < 1.2f && !sitio; d += 0.1f)
                {
                    Vector3 dir = Quaternion.Euler(0, g, 0) * Vector3.forward, q = b.center - dir * d;
                    bool Choca(Vector3 x, float y) => Physics.CheckCapsule(new Vector3(x.x, y + 0.35f, x.z), new Vector3(x.x, y + 1.3f, x.z), 0.28f, 1, QueryTriggerInteraction.Ignore);
                    bool libre = true;
                    for (float y = b.min.y + 0.15f; y < b.max.y - 0.5f; y += 0.4f) libre &= !Choca(q, y);
                    if (!libre || !Choca(q + dir * 0.45f, b.center.y)) continue;
                    sitio = true; c.guinada = g; c.Teletransportar(new Vector3(q.x, b.min.y + 0.15f, q.z));
                }
            if (!sitio) { Decir("sitio delante de " + z.name, false, "no lo encuentro"); continue; }
            yield return new WaitForSeconds(0.4f);
            float abajo = c.transform.position.y, arriba = abajo;
            e.mover = Vector2.up;
            for (float t = 0f; t < b.size.y / 2.4f + 2.5f; t += Time.deltaTime)
            {
                arriba = Mathf.Max(arriba, c.transform.position.y);
                if (c.transform.position.y > b.max.y - 1.9f && c.cc.isGrounded) break;     // ya está arriba, de pie
                if (t > 1f && t - Time.deltaTime <= 1f) yield return Foto("3_" + z.name);
                yield return null;
            }
            e.mover = Vector2.zero;
            yield return new WaitForSeconds(0.8f);
            if (z.name.EndsWith("MazeExit"))
            { Decir("no salirse por " + z.name, arriba < abajo + 1f, "se queda en y=" + c.transform.position.y.ToString("F1")); continue; }
            Decir("subir " + z.name, arriba > b.max.y - 1.7f && c.transform.position.y > b.max.y - 1.9f,
                  "de " + abajo.ToString("F1") + " a " + arriba.ToString("F1") + " (zona hasta " + b.max.y.ToString("F1") + "), acaba en y=" + c.transform.position.y.ToString("F1"));
        }

        // si te caes del mapa, vuelves
        c.Teletransportar(new Vector3(60f, 0f, 60f)); yield return new WaitForSeconds(3f);
        Decir("volver si te caes del mapa", c.cc.isGrounded && c.transform.position.y > -15f, "pos " + c.transform.position.ToString("F1"));

        // la salida baja de nivel y el monstruo cambia
        string[] esperado = { "", "Monstruo_Acechador", "Monstruo_Chillon", "Monstruo_Bruto" };
        for (int n = 1; n <= 3; n++)
        {
            var salida = FindAnyObjectByType<SalidaNivel>().transform.position;
            c = ControlesPC.Inst;
            c.Teletransportar(salida + new Vector3(0f, 0.1f, 0f));
            if (n == 1) { c.cabeceo = 20f; yield return new WaitForSeconds(0.3f); yield return Foto("4_salida"); }
            float t0 = Time.time;
            while (Partida.Nivel < n && Time.time - t0 < 6f) yield return null;
            yield return new WaitForSeconds(1.2f);
            Decir("bajar al nivel " + n, Partida.Nivel == n, "nivel " + Partida.Nivel);
            Decir("monstruo nivel " + n, Tipo == esperado[n], Tipo);
            if (n == 3) yield return Foto("5_nivel3");
        }

        // el monstruo te persigue y te atrapa; luego el nivel vuelve a empezar (varias veces, desde sitios distintos)
        for (int vez = 1; vez <= 5; vez++)
        {
            c = ControlesPC.Inst; mon = Monstruo;
            yield return new WaitForSeconds(2f);
            bool puesto = false;
            for (int i = 0; i < 3000 && !puesto; i++)
            {
                var q = Random.insideUnitCircle.normalized * Random.Range(4f, 11f);
                Vector3 desde = mon.transform.position;
                if (!UnityEngine.AI.NavMesh.SamplePosition(desde + new Vector3(q.x, 0f, q.y), out var h, 0.8f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                if (Physics.Linecast(h.position + Vector3.up * 1.5f, desde + Vector3.up * 1.5f, 1, QueryTriggerInteraction.Ignore)) continue;
                c.Teletransportar(h.position + Vector3.up * 0.05f); puesto = true;
                Vector3 v = desde - h.position; c.guinada = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; c.cabeceo = 0f;
            }
            yield return null; if (vez == 1) yield return Foto("6_monstruo");
            string donde = "sitio=" + puesto + " a " + Vector3.Distance(c.transform.position, mon.transform.position).ToString("F1") + " m";
            float t1 = Time.time;
            while (!Partida.Atrapado && Time.time - t1 < 25f)
            { Ruido.Emitir(c.transform.position, 16f); yield return new WaitForSeconds(0.25f); }
            bool atrapado = Partida.Atrapado;
            string fin = atrapado ? (Time.time - t1).ToString("F1") + " s" : "no llegó; estado " + mon.estado + ", quedó a " + Vector3.Distance(c.transform.position, mon.transform.position).ToString("F1") + " m";
            yield return new WaitForSeconds(0.3f); if (vez == 1) yield return Foto("7_atrapado");
            Decir("te atrapa " + vez, atrapado, donde + ", " + fin);
            if (!atrapado) continue;
            t1 = Time.time;
            while (ControlesPC.Inst == c && Time.time - t1 < 8f) yield return null;
            yield return new WaitForSeconds(1f);
            Decir("vuelve a empezar " + vez, ControlesPC.Inst != null && ControlesPC.Inst != c && !Partida.Atrapado && Partida.Nivel == 3, "nivel " + Partida.Nivel);
        }

        // gritos al perseguir: lo dejamos clavado a la vista 12 s y contamos; y de lejos no se tiene que oír
        c = ControlesPC.Inst; mon = Monstruo; yield return new WaitForSeconds(2f);
        Acercar(c, mon, 6f, 11f); { Vector3 v = c.transform.position - mon.transform.position; v.y = 0f; mon.transform.rotation = Quaternion.LookRotation(v); }
        mon.velocidadCorrer = 0.01f; mon.velocidadCaminar = 0.01f;
        int voces = 0; float alcance = 0f; bool lineal = true;
        System.Action<AudioSource> contar = s => { if (s.name == "Voz") { voces++; alcance = Mathf.Max(alcance, s.maxDistance); lineal &= s.rolloffMode == AudioRolloffMode.Linear; } };
        Sonidos.AlReproducir += contar;
        for (float t = 0f; t < 12f; t += 0.25f) { Ruido.Emitir(c.transform.position, 16f); yield return new WaitForSeconds(0.25f); }
        Sonidos.AlReproducir -= contar;
        Decir("grita al perseguir", voces >= 4, voces + " veces en 12 s, estado " + mon.estado);
        Decir("de lejos no se oye", lineal && alcance <= 22f, "silencio total a " + alcance + " m");
        Sonidos.Reproducir2D(Sonidos.Apagon); Decir("audio del apagón", Sonidos.Apagon.length > 5f, Sonidos.Apagon.length.ToString("F1") + " s");

        // atasco: lo encerramos en un anillo de cajas de verdad; tiene que romper una, salir, y la caja volver a aparecer
        Partida.Recargar(); yield return null; yield return new WaitForSeconds(2.5f);
        c = ControlesPC.Inst; mon = Monstruo;
        Decir("objetos rompibles", Rompible.Todos.Count > 20 && Rompible.SegundosReaparecer == 300f, Rompible.Todos.Count + " objetos, reaparecen a los " + Rompible.SegundosReaparecer + " s");
        // sitio abierto, lejos del jugador
        Vector3 centro = mon.transform.position; float hueco = 0f;
        for (int i = 0; i < 400; i++)
        {
            var p = NivelBunker.Instancia.PuntoAleatorio();
            if (Vector3.Distance(p, c.transform.position) < 25f || !UnityEngine.AI.NavMesh.FindClosestEdge(p, out var borde, UnityEngine.AI.NavMesh.AllAreas)) continue;
            if (borde.distance > hueco) { hueco = borde.distance; centro = p; }
        }
        var ag = mon.GetComponent<UnityEngine.AI.NavMeshAgent>(); ag.Warp(centro);
        var anillo = Rompible.Todos.Where(r => r.tamano.y < 1.4f && Mathf.Max(r.tamano.x, r.tamano.z) < 1.4f && r.tamano.x > 0.6f && Vector3.Distance(r.transform.position, centro) > 4f).Take(12).ToList();
        for (int i = 0; i < anillo.Count; i++)
        {
            float a = i * Mathf.PI * 2f / anillo.Count;
            anillo[i].transform.position = centro + new Vector3(Mathf.Cos(a) * 1.9f, anillo[i].tamano.y * 0.5f, Mathf.Sin(a) * 1.9f);
        }
        Rompible.SegundosReaparecer = 20f;
        yield return new WaitForSeconds(0.6f);
        float ta = Time.time, salio = -1f; Rompible rota = null;
        while (Time.time - ta < 45f && salio < 0f)
        {
            if (rota == null) rota = anillo.FirstOrDefault(r => r.Roto);
            if (Vector3.Distance(mon.transform.position, centro) > 3.5f) salio = Time.time - ta;
            yield return null;
        }
        Decir("atorado rompe y sale", rota != null && salio > 0f, "hueco " + hueco.ToString("F1") + " m, cajas " + anillo.Count + ", rotas " + mon.Rotos + ", sale a los " + salio.ToString("F1") + " s, estado " + mon.estado);
        if (rota) { for (float t = 0f; t < 40f && rota.Roto; t += 0.25f) yield return new WaitForSeconds(0.25f); Decir("vuelve a aparecer", !rota.Roto && rota.GetComponent<Renderer>().enabled && rota.GetComponent<Collider>().enabled, rota.name); }
        Rompible.SegundosReaparecer = 300f;
        Partida.Recargar(); yield return null; yield return new WaitForSeconds(1f);

        // sin estorbos no tiene que ir rompiendo cosas por romper
        mon = Monstruo; yield return new WaitForSeconds(25f);
        Decir("no rompe sin motivo", mon.Rotos <= 1, mon.Rotos + " rotas en 25 s, estado " + mon.estado);

        // rendimiento
        int f0 = Time.frameCount; float r0 = Time.realtimeSinceStartup;
        yield return new WaitForSeconds(3f);
        Debug.Log("PRUEBA fps: " + ((Time.frameCount - f0) / (Time.realtimeSinceStartup - r0)).ToString("F0") + " en " + SystemInfo.graphicsDeviceName);
        // y ahora con teclas y clic de verdad (los mismos que pulsa una persona), desde la pantalla de controles
        c = ControlesPC.Inst; if (Monstruo) Monstruo.enabled = false;
        Debug.Log("PRUEBA entrada: foco=" + Application.isFocused + " teclado=" + Keyboard.current?.enabled + " ratón=" + Mouse.current?.enabled + " modo=" + InputSystem.settings.updateMode);
        if (Keyboard.current == null) InputSystem.AddDevice<Keyboard>();
        if (Mouse.current == null) InputSystem.AddDevice<Mouse>();
        InputSystem.EnableDevice(Keyboard.current); InputSystem.EnableDevice(Mouse.current);
        ControlesPC.Pausar(true);
        ControlesPC.Simulada = null;
        yield return null; yield return Foto("8_controles");
        bool enPausa = ControlesPC.EnPausa;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState().WithButton(MouseButton.Left)); yield return null; yield return null;
        InputSystem.QueueStateEvent(Mouse.current, new MouseState()); yield return null;
        Decir("clic para empezar", enPausa && !ControlesPC.EnPausa, "antes en pausa=" + enPausa + ", después=" + ControlesPC.EnPausa);
        p0 = c.transform.position; float g0 = c.guinada, lejos = 0f;
        foreach (var tecla in new[] { Key.W, Key.S, Key.A, Key.D })
        {
            InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState(tecla));
            yield return new WaitForSecondsRealtime(0.7f);
            lejos = Mathf.Max(lejos, Vector3.Distance(p0, c.transform.position));
        }
        InputSystem.QueueStateEvent(Keyboard.current, new KeyboardState());
        Decir("teclas W A S D", lejos > 1f, lejos.ToString("F1") + " m");
        InputSystem.QueueStateEvent(Mouse.current, new MouseState { delta = new Vector2(300f, 0f) }); yield return null; yield return null;
        Decir("ratón gira la cabeza", Mathf.Abs(c.guinada - g0) > 10f, (c.guinada - g0).ToString("F0") + " grados");
        Cursor.lockState = CursorLockMode.None; Cursor.visible = true;

        Debug.Log("PRUEBA FIN fallos=" + fallos + " errores=" + errores);
        yield return null;
        Application.Quit(fallos == 0 ? 0 : 1);
    }
}
#endif
