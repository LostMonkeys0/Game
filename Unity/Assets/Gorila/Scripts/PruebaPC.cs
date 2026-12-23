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
        if (i < 0 || i + 1 >= a.Length || System.Array.IndexOf(a, "-vr") >= 0) return;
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

    // las pruebas usan el del laberinto; el de las minas duerme salvo en su propia prueba
    static MonstruoIA Monstruo => FindObjectsByType<MonstruoIA>().FirstOrDefault(m => !m.name.EndsWith("_minas"));
    static MonstruoIA DeMinas => FindObjectsByType<MonstruoIA>().FirstOrDefault(m => m.name.EndsWith("_minas"));
    bool dormirMinas = true;
    void Update() { if (!dormirMinas) return; var m = DeMinas; if (m) m.enabled = false; }
    static string Tipo => Monstruo ? Monstruo.name : "ninguno";

    void OnGUI()
    {
        GUI.color = Color.yellow;
        GUI.Label(new Rect(10, 10, 900, 60), "<size=24><b>PRUEBA AUTOMÁTICA: se mueve sola, no la cierres</b></size>");
    }

    static bool Andando(Vector3 a, Vector3 b, float max)
    {
        var cm = new UnityEngine.AI.NavMeshPath();
        if (!UnityEngine.AI.NavMesh.SamplePosition(a, out var ha, 1.5f, UnityEngine.AI.NavMesh.AllAreas) || !UnityEngine.AI.NavMesh.CalculatePath(ha.position, b, UnityEngine.AI.NavMesh.AllAreas, cm) || cm.status != UnityEngine.AI.NavMeshPathStatus.PathComplete) return false;
        float l = 0f; for (int i = 1; i < cm.corners.Length; i++) l += Vector3.Distance(cm.corners[i - 1], cm.corners[i]); return l <= max;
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
    // -monstruo NOMBRE: el monstruo del laberinto sale del principio hacia ese objeto y se apunta qué hace cada segundo
    IEnumerator SeguirMonstruo(string nombre)
    {
        var mon = Monstruo; var am = mon.GetComponent<UnityEngine.AI.NavMeshAgent>(); Vector3 sale = FindAnyObjectByType<Trampa>().vuelta;
        var o = Recogible.Todos.FirstOrDefault(x => x.name == nombre); if (!o) { Debug.Log("PRUEBA no existe " + nombre); Application.Quit(); yield break; }
        Vector3 meta = o.transform.position; var todos = UnityEngine.AI.NavMesh.AllAreas;
        UnityEngine.AI.NavMesh.SamplePosition(sale, out var s, 2f, todos); am.Warp(s.position);
        UnityEngine.AI.NavMesh.SamplePosition(new Vector3(meta.x, -4f, meta.z), out var hm, 2f, todos);
        var cam = new UnityEngine.AI.NavMeshPath(); UnityEngine.AI.NavMesh.CalculatePath(s.position, hm.position, todos, cam);
        Debug.Log("PRUEBA meta " + meta.ToString("F1") + " camino " + cam.status + ": " + string.Join(" ", cam.corners.Select(x => x.ToString("F1"))));
        for (float t0 = Time.time; Time.time - t0 < 150f;)
        {
            if (mon.estado != MonstruoIA.Estado.Investigar) mon.Investigar(new Vector3(meta.x, -4f, meta.z));
            var r = Rompible.Todos.Where(x => !x.Roto).OrderBy(x => Vector3.Distance(x.Caja.ClosestPoint(mon.transform.position), mon.transform.position)).FirstOrDefault();
            Debug.Log("PRUEBA " + (Time.time - t0).ToString("F0") + "s " + mon.transform.position.ToString("F1") + " " + mon.estado + " camino=" + am.pathStatus + " resta=" + am.remainingDistance.ToString("F1")
                + " enlace=" + am.isOnOffMeshLink + " vel=" + am.velocity.magnitude.ToString("F1") + " hacia=" + am.steeringTarget.ToString("F1") + " rotos=" + mon.Rotos
                + " caja=" + (r ? r.name + " a " + Vector3.Distance(r.Caja.ClosestPoint(mon.transform.position), mon.transform.position).ToString("F1") + " carving=" + r.GetComponent<UnityEngine.AI.NavMeshObstacle>()?.carving : "-")
                + " lejos=" + Vector2.Distance(new Vector2(meta.x, meta.z), new Vector2(mon.transform.position.x, mon.transform.position.z)).ToString("F1"));
            yield return new WaitForSeconds(1f);
        }
        Application.Quit();
    }

    // -saltar TRAMPA: intenta saltar esa trampa (y su pareja) desde los dos lados y apunta todo
    IEnumerator SaltarUna(ControlesPC c, string nombre)
    {
        var mon = Monstruo; mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
        if (ControlesPC.EnPausa) ControlesPC.Pausar(false);
        string grupo = nombre.TrimEnd('a', 'b'); var g = FindObjectsByType<Trampa>().Where(x => x.name.TrimEnd('a', 'b') == grupo).ToList();
        var b = g[0].GetComponent<Collider>().bounds; foreach (var x in g) b.Encapsulate(x.GetComponent<Collider>().bounds);
        Debug.Log("PRUEBA trampa " + string.Join(",", g.Select(x => x.name)) + " caja " + b.center.ToString("F2") + " tamaño " + b.size.ToString("F2"));
        var largo = g[0].GetComponent<Collider>().bounds.size; Vector3 eje = largo.x < largo.z ? Vector3.right : Vector3.forward;
        foreach (float sg in new[] { 1f, -1f })
        {
            Vector3 dir = eje * sg, m = new Vector3(b.center.x, -3.95f, b.center.z), desde = m - dir * 4.2f;
            Debug.Log("PRUEBA lado " + sg + ": sitio libre=" + !Physics.CheckCapsule(desde + Vector3.up * 0.5f, desde + Vector3.up * 1.3f, 0.3f, 1, QueryTriggerInteraction.Ignore)
                + " suelo=" + Physics.Raycast(desde + Vector3.up, Vector3.down, 1.6f, 1, QueryTriggerInteraction.Ignore)
                + " choca=" + (Physics.SphereCast(desde + Vector3.up * 0.9f, 0.3f, dir, out var hh, 6.6f, 1, QueryTriggerInteraction.Ignore) ? hh.collider.name + " a " + hh.distance.ToString("F1") : "nada"));
            yield return new WaitForSeconds(1.1f);
            c.Teletransportar(desde + Vector3.up * 0.05f); c.guinada = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; yield return new WaitForSeconds(0.3f);
            Vida.Curar(Vida.MAXIMA); e.mover = Vector2.up; e.correr = true; bool salto = false;
            for (float q = 0f; q < 2f; q += Time.deltaTime)
            {
                float falta = Vector3.Dot(m - c.transform.position, dir);
                if (!salto && falta < 1.95f) { e.saltar = true; salto = true; }
                var p = c.transform.position; string toca = "";
                foreach (var col in Physics.OverlapCapsule(p + Vector3.up * 0.3f, p + Vector3.up * 1.75f, 0.36f, ~0, QueryTriggerInteraction.Collide)) if (col.transform != c.transform && !col.transform.IsChildOf(c.transform)) toca += col.name + " ";
                Debug.Log("PRUEBA   falta " + falta.ToString("F2") + " pos " + p.ToString("F2") + " vel " + c.cc.velocity.ToString("F1") + " vida " + Vida.Actual + " toca " + toca);
                if (Vida.Actual < 100 || falta < -1.6f) break;
                yield return new WaitForSeconds(0.05f);
            }
            e.mover = Vector2.zero; e.correr = false;
        }
        yield return new WaitForSeconds(0.5f); Application.Quit();
    }

    IEnumerator Fotos(ControlesPC c)
    {
        var mon = Monstruo; mon.velocidadCorrer = mon.velocidadCaminar = 0.01f;
        yield return new WaitForSeconds(2.2f);
        // los brazos: quieto, andando (fotos seguidas para ver las manos subir y plantarse) y mirando abajo
        if (System.Environment.GetCommandLineArgs().Contains("-menu"))
        {
            // pantalla de inicio con los botones de calidad, y cómo se ve en cada calidad
            ControlesPC.Pausar(true); yield return new WaitForSecondsRealtime(0.5f); yield return Foto("menu_inicio"); MenuCalidad.Poner(1); yield return new WaitForSecondsRealtime(0.3f); yield return Foto("menu_media");
            ControlesPC.Pausar(false);
            for (int i = 0; i < 3; i++) { MenuCalidad.Poner(i); yield return new WaitForSeconds(1f); yield return Foto("calidad_" + MenuCalidad.NOMBRES[i]); Debug.Log("PRUEBA calidad " + MenuCalidad.NOMBRES[i] + " fps " + (1f / Time.smoothDeltaTime).ToString("F0")); }
            Application.Quit(); yield break;
        }
        if (System.Environment.GetCommandLineArgs().Contains("-brazos"))
        {
            mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
            if (ControlesPC.EnPausa) ControlesPC.Pausar(false);
            float mejor = 0f;
            for (int g = 0; g < 360; g += 30)
            { float d = Physics.Raycast(Camera.main.transform.position, Quaternion.Euler(0, g, 0) * Vector3.forward, out var h, 60f, 1, QueryTriggerInteraction.Ignore) ? h.distance : 60f; if (d > mejor) { mejor = d; c.guinada = g; } }
            yield return new WaitForSeconds(1f); yield return Foto("brazos_quieto");
            { var bg = FindAnyObjectByType<BrazosGorila>(); Transform H(string n) => bg.GetComponentsInChildren<Transform>(true).FirstOrDefault(x => x.name == n);
              var sr = bg.GetComponentsInChildren<SkinnedMeshRenderer>(true);
              Debug.Log("PRUEBA brazos: activo=" + bg.isActiveAndEnabled + " raiz " + bg.transform.position.ToString("F2") + " escala " + bg.transform.lossyScale.ToString("F2") + " cámara " + Camera.main.transform.position.ToString("F2") + " pies " + c.transform.position.ToString("F2")
                + " alcance " + bg.Alcance.ToString("F2") + " hombroI " + bg.Hombro(-1).ToString("F2") + " metaI " + bg.munecaI.ToString("F2") + " manoI " + H("Mano.L")?.position.ToString("F2") + " codoI " + H("Antebrazo.L")?.position.ToString("F2")
                + " torso " + H("Torso")?.position.ToString("F2") + " mallas " + string.Join(",", sr.Select(r => r.name + " " + r.enabled + " " + r.bounds.center.ToString("F1") + "/" + r.bounds.size.ToString("F1"))) + " capa " + bg.gameObject.layer + " máscara " + Camera.main.cullingMask); }
            c.cabeceo = 55f; yield return new WaitForSeconds(0.5f); yield return Foto("brazos_quieto_abajo"); c.cabeceo = 0f;
            e.mover = Vector2.up; yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < 6; i++) { yield return Foto("brazos_andar_" + i); yield return new WaitForSeconds(0.09f); }
            c.cabeceo = 50f; for (int i = 0; i < 4; i++) { yield return Foto("brazos_andar_abajo_" + i); yield return new WaitForSeconds(0.12f); }
            c.cabeceo = 0f; e.correr = true; yield return new WaitForSeconds(0.6f);
            for (int i = 0; i < 3; i++) { yield return Foto("brazos_correr_" + i); yield return new WaitForSeconds(0.08f); }
            e.mover = Vector2.zero; e.correr = false; yield return new WaitForSeconds(0.3f);
            Application.Quit(); yield break;
        }
        // la araña de las minas: de lejos, andando, persiguiendo y atrapando
        if (System.Environment.GetCommandLineArgs().Contains("-arana"))
        {
            mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
            if (ControlesPC.EnPausa) ControlesPC.Pausar(false);
            var ar = DeMinas; var agA = ar.GetComponent<UnityEngine.AI.NavMeshAgent>(); var an = ar.GetComponentInChildren<Animator>();
            var mr = ar.GetComponentInChildren<SkinnedMeshRenderer>();
            Debug.Log("PRUEBA araña " + ar.name + " escala " + ar.transform.localScale.x + " caja " + mr.bounds.size.ToString("F2") + " animaciones " + string.Join(",", an.runtimeAnimatorController.animationClips.Select(x => x.name + " " + x.length.ToString("F2") + (x.isLooping ? "s" : ""))) + " materiales " + string.Join(",", mr.sharedMaterials.Select(m => m ? m.name + (m.GetTexture("_BaseMap") ? "+tex" : "") : "nada")) + " boca " + mr.sharedMesh.GetBlendShapeIndex("Abrir"));
            agA.enabled = false; Vector3 pa = ar.transform.position; an.speed = 1f;
            foreach (float dist in new[] { 3.2f, 1.7f })
            {
                Acercar(c, ar, dist, dist + 0.8f); Vector3 v = c.transform.position - pa; v.y = 0f; ar.transform.rotation = Quaternion.LookRotation(v);
                foreach (var cl in new[] { "Idle", "Caminar", "Correr", "Rugir", "Lanzar" }) { an.Play(cl, 0, 0.45f); yield return new WaitForSeconds(0.15f); yield return Foto("arana_" + cl + "_" + dist.ToString("F0")); }
                ar.transform.rotation *= Quaternion.Euler(0f, 90f, 0f); an.Play("Caminar"); yield return new WaitForSeconds(0.2f); yield return Foto("arana_lado_" + dist.ToString("F0"));
            }
            agA.enabled = true; dormirMinas = false; ar.enabled = true; ar.rugirAlEmpezar = false; Acercar(c, ar, 6f, 11f);
            { Vector3 v = c.transform.position - ar.transform.position; v.y = 0f; ar.transform.rotation = Quaternion.LookRotation(v); }
            for (int i = 0; i < 40; i++)
            {
                Vector3 v = ar.transform.position - c.transform.position; if (!Partida.Atrapado) c.guinada = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg;
                if (i % 3 == 0 || Partida.Atrapado) yield return Foto("arana_caza_" + i.ToString("00"));
                Debug.Log("PRUEBA araña " + i + " " + ar.estado + " a " + v.magnitude.ToString("F1") + " m, cámara " + Camera.main.transform.position.ToString("F2") + " araña " + ar.transform.position.ToString("F2"));
                if (!Partida.Atrapado) Ruido.Emitir(c.transform.position, 16f);
                yield return new WaitForSeconds(0.12f);
            }
            Application.Quit(); yield break;
        }
        // el laberinto: inicio, objetos, monedas, trampas y pasillos
        if (System.Environment.GetCommandLineArgs().Contains("-laberinto"))
        {
            mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
            if (ControlesPC.EnPausa) ControlesPC.Pausar(false);
            yield return new WaitForSeconds(1f); yield return Foto("lab_bunker");
            var tr = FindObjectsByType<Trampa>().OrderBy(t => t.name).ToList(); var ll = Recogible.Todos.Where(o => o.tipo != "Coin").OrderBy(o => o.name).ToList();
            var ver = new System.Collections.Generic.List<(string, Vector3)> { ("laser", tr[0].GetComponent<Collider>().bounds.center), ("laser2", tr[4].GetComponent<Collider>().bounds.center), ("pinchos", tr.Last().GetComponent<Collider>().bounds.center) };
            foreach (var o in ll.Where((x, i) => i % 3 == 0)) ver.Add((o.name, o.transform.position));
            foreach (var o in Recogible.Todos.Where(o => o.tipo == "Coin" && o.transform.position.y < -2f && o.transform.position.y > -7f).Where((x, i) => i % 10 == 0)) ver.Add((o.name, o.transform.position));
            foreach (var p in NivelBunker.Instancia.puntos.Where(p => p.y > -6f && p.y < -3f).Where((x, i) => i % 40 == 0).Take(6)) ver.Add(("pasillo_" + ver.Count, p));
            foreach (var (nombre, p) in ver)
            {
                // a unos 2.5 m, con la vista libre
                for (int i = 0; i < 2000; i++)
                {
                    var q = Random.insideUnitCircle.normalized * Random.Range(1.8f, 3.2f);
                    if (!UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x + q.x, -4f, p.z + q.y), out var h, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) continue;
                    if (Physics.Linecast(h.position + Vector3.up * 1.4f, new Vector3(p.x, h.position.y + 0.6f, p.z), 1, QueryTriggerInteraction.Ignore)) continue;
                    c.Teletransportar(h.position + Vector3.up * 0.05f); Vector3 v = p - h.position; c.guinada = Mathf.Atan2(v.x, v.z) * Mathf.Rad2Deg; c.cabeceo = 12f; break;
                }
                yield return new WaitForSeconds(0.8f);
                int fa = Time.frameCount; float ti = Time.realtimeSinceStartup; yield return new WaitForSeconds(0.8f);
                Debug.Log("PRUEBA foto " + nombre + ": " + ((Time.frameCount - fa) / (Time.realtimeSinceStartup - ti)).ToString("F0") + " fps");
                yield return Foto("lab_" + nombre);
            }
            yield return new WaitForSeconds(0.5f); Application.Quit(); yield break;
        }
        // las minas, desde 10 sitios repartidos, mirando hacia donde hay más espacio
        {
            var minas = NivelBunker.Instancia.puntos.Where(p => p.y < -9f).ToList(); var sitios = new System.Collections.Generic.List<Vector3> { minas[0] };
            while (sitios.Count < 10) sitios.Add(minas.OrderByDescending(p => sitios.Min(q => Vector3.Distance(p, q))).First());
            mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.enabled = false; mon.transform.position = Vector3.up * 50f;
            if (ControlesPC.EnPausa) ControlesPC.Pausar(false);
            foreach (var b in FindAnyObjectByType<SalidaNivel>().GetComponents<Collider>()) b.enabled = false;     // que la foto no baje de nivel
            var lv = FindAnyObjectByType<Lava>(); if (lv && UnityEngine.AI.NavMesh.SamplePosition(lv.transform.position + new Vector3(5f, 1.6f, 3f), out var orilla, 5f, UnityEngine.AI.NavMesh.AllAreas)) sitios.Add(orilla.position);
            for (int i = 0; i < sitios.Count; i++)
            {
                float mejor = -1f;
                for (int g = 0; g < 360; g += 15)
                {
                    float d = Physics.SphereCast(sitios[i] + Vector3.up * 1.6f, 0.3f, Quaternion.Euler(0, g, 0) * Vector3.forward, out var h, 60f, 1, QueryTriggerInteraction.Ignore) ? h.distance : 60f;
                    if (i == 10) d = -Vector3.Distance(sitios[i] + Quaternion.Euler(0, g, 0) * Vector3.forward * 3f, lv.transform.position + Vector3.up * 1.6f) + 100f;
                    if (d > mejor) { mejor = d; c.guinada = g; }
                }
                c.cabeceo = i == 10 ? 22f : 4f; c.Teletransportar(sitios[i] + Vector3.up * 0.1f);
                yield return new WaitForSeconds(1f);
                int fa = Time.frameCount; float ti = Time.realtimeSinceStartup; yield return new WaitForSeconds(1.5f);
                Debug.Log("PRUEBA foto minas " + i + " en " + sitios[i].ToString("F0") + ": " + ((Time.frameCount - fa) / (Time.realtimeSinceStartup - ti)).ToString("F0") + " fps");
                yield return Foto("minas_" + i);
            }
            if (System.Environment.GetCommandLineArgs().Contains("-minas")) { yield return new WaitForSeconds(0.5f); Application.Quit(); yield break; }
        }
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
        { var ar = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(ar, "-monstruo"); if (k >= 0) { yield return SeguirMonstruo(ar[k + 1]); yield break; } }
        { var ar = System.Environment.GetCommandLineArgs(); int k = System.Array.IndexOf(ar, "-saltar"); if (k >= 0) { yield return SaltarUna(c, ar[k + 1]); yield break; } }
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
            var b = z.bounds; bool cerrada = z.name.EndsWith("MazeExit");      // esta tiene el techo cerrado
            c.Teletransportar(new Vector3(b.center.x, b.min.y + 0.15f, b.center.z)); c.cabeceo = 0f;
            // delante de la escalera: sitio libre de abajo arriba, con la escalera justo enfrente
            bool sitio = false;
            for (int g = 0; g < 360 && !sitio; g += 90)
                for (float d = 0.2f; d < 1.2f && !sitio; d += 0.1f)
                {
                    Vector3 dir = Quaternion.Euler(0, g, 0) * Vector3.forward, q = b.center - dir * d;
                    bool Choca(Vector3 x, float y) => Physics.CheckCapsule(new Vector3(x.x, y + 0.35f, x.z), new Vector3(x.x, y + 1.3f, x.z), 0.28f, 1, QueryTriggerInteraction.Ignore);
                    // con suelo debajo (si no, sería fuera del mapa)
                    bool libre = Physics.Raycast(new Vector3(q.x, b.min.y + 0.8f, q.z), Vector3.down, 1.5f, 1, QueryTriggerInteraction.Ignore);
                    for (float y = b.min.y + 0.15f; y < (cerrada ? b.min.y + 0.5f : b.max.y - 0.5f); y += 0.4f) libre &= !Choca(q, y);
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
            if (cerrada)
            {
                Decir("no salirse por " + z.name, abajo < b.min.y + 0.6f && arriba < abajo + 1f, "empieza en y=" + abajo.ToString("F1") + ", se queda en y=" + c.transform.position.y.ToString("F1"));
                // a empujones contra el techo, como quien trepa en VR
                float tope = -99f;
                for (int i = 0; i < 60; i++) { c.cc.Move(Vector3.up * 0.15f); tope = Mathf.Max(tope, c.cc.bounds.max.y); yield return null; }
                Decir("techo sólido en " + z.name, tope < b.max.y, "la cabeza llega a y=" + tope.ToString("F2"));
                yield return new WaitForSeconds(1f);
                continue;
            }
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
                if (!Andando(desde, h.position, 14f)) continue;      // no al otro lado de una barrera: andando tiene que estar cerca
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
        mon.velocidadCorrer = 0.01f; mon.velocidadCaminar = 0.01f;
        // primero, que de verdad te esté persiguiendo
        for (int i = 0; i < 6 && mon.estado != MonstruoIA.Estado.Perseguir; i++)
        {
            Acercar(c, mon, 4f, 8f); Vector3 v = c.transform.position - mon.transform.position; v.y = 0f; mon.transform.rotation = Quaternion.LookRotation(v);
            for (float t = 0f; t < 1.5f && mon.estado != MonstruoIA.Estado.Perseguir; t += Time.deltaTime) yield return null;
        }
        Decir("te ve y te persigue", mon.estado == MonstruoIA.Estado.Perseguir, "estado " + mon.estado);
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
        Vector3 centro = mon.transform.position; float hueco = 0f;      // sitio abierto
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

        // laberinto: las cosas se alcanzan y se cogen; las trampas te devuelven al principio y se pueden saltar corriendo
        {
            c = ControlesPC.Inst; mon = Monstruo; mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
            var trampas = FindObjectsByType<Trampa>().OrderBy(t => t.name).ToList(); Vector3 vuelta = trampas.Count > 0 ? trampas[0].vuelta : Vector3.zero; var cam = new UnityEngine.AI.NavMeshPath();
            Vector3 Piso(Vector3 p) => Physics.Raycast(p + Vector3.up * 0.1f, Vector3.down, out var rh, 4f, 1, QueryTriggerInteraction.Ignore) ? rh.point : new Vector3(p.x, -4f, p.z);
            bool Suelo(Vector3 p, out Vector3 s) { bool ok = UnityEngine.AI.NavMesh.SamplePosition(Piso(p), out var h, 0.8f, UnityEngine.AI.NavMesh.AllAreas); s = h.position; return ok; }
            bool EnLaberinto(Recogible o) => o.transform.position.y < -2f && o.transform.position.y > -7f;
            Suelo(vuelta, out var origen);
            Decir("objetos del mapa", Recogible.Total("Key") == 0 && Recogible.Total("Coin") == 60 && Recogible.Todos.Count == 110 && trampas.Count == 40, Recogible.Todos.Count + " objetos, " + Recogible.Total("Coin") + " monedas (" + Recogible.Todos.Count(o => o.tipo == "Coin" && o.transform.position.y > -2f) + " búnker, " + Recogible.Todos.Count(o => o.tipo == "Coin" && EnLaberinto(o)) + " laberinto, " + Recogible.Todos.Count(o => o.tipo == "Coin" && o.transform.position.y < -7f) + " minas), " + trampas.Count + " trampas");
            var lejos2 = Recogible.Todos.Where(EnLaberinto).Where(o => !(Suelo(o.transform.position, out var s) && UnityEngine.AI.NavMesh.CalculatePath(origen, s, UnityEngine.AI.NavMesh.AllAreas, cam) && cam.status == UnityEngine.AI.NavMeshPathStatus.PathComplete)).Select(o => o.name).ToList();
            Decir("el monstruo llega a casi todo el laberinto", lejos2.Count <= 6, lejos2.Count + " tras cajas que tiene que romper " + string.Join(" ", lejos2));
            int sinCoger = 0, malCurado = 0; foreach (var o in Recogible.Todos.ToList())
            {
                bool boti = o.tipo == "Medkit"; if (boti) { Vida.Curar(100); Vida.Quitar(75); }
                Vector3 p = o.transform.position; var br = o.brillo; Vector3 s = Piso(p);
                c.Teletransportar(s + Vector3.up * 0.05f); for (float t = 0f; t < 0.4f && o; t += Time.deltaTime) yield return null;
                yield return null; if (boti && Vida.Actual != 75) malCurado++; if (o || br) { sinCoger++; Debug.Log("PRUEBA   no se coge " + (o ? o.name : "brillo") + " en " + p.ToString("F1")); }
            }
            Decir("los botiquines curan", malCurado == 0, "de 25 a 75; " + malCurado + " mal");
            Decir("se cogen todos", sinCoger == 0 && Recogible.Cogidos("Coin") == 60, sinCoger + " sin coger; monedas " + Recogible.Cogidos("Coin") + "/60");
            int malas = 0; foreach (var t in trampas)
            {
                var b = t.GetComponent<Collider>().bounds; yield return new WaitForSeconds(0.6f);
                Vida.Curar(Vida.MAXIMA); Vector3 en = new Vector3(b.center.x, -3.9f, b.center.z); c.Teletransportar(en);
                for (float q = 0f; q < 0.6f && Vida.Actual == 100; q += Time.deltaTime) yield return null;
                yield return null;
                if (Vida.Actual != 75 || Vector3.Distance(c.transform.position, en) > 1f) { malas++; Debug.Log("PRUEBA   mal " + t.name + ": vida " + Vida.Actual + " en " + c.transform.position.ToString("F1")); }
            }
            Decir("las trampas quitan vida sin mandarte al inicio", malas == 0 && trampas.Count > 0, malas + " de " + trampas.Count + " fallan");
            {
                // quieto encima de un láser: 100, 75, 50, 25 y al acabarse, al principio con la barra llena
                var t = trampas.OrderByDescending(x => Vector3.Distance(x.transform.position, vuelta)).First(x => x.name.Contains("Laser")); var b = t.GetComponent<Collider>().bounds;
                yield return new WaitForSeconds(1.1f); Vida.Curar(Vida.MAXIMA); c.Teletransportar(new Vector3(b.center.x, -3.9f, b.center.z));
                string vidas = "100"; int antes = 100; float tt = Time.time; bool volvio = false;
                while (Time.time - tt < 8f && !volvio)
                {
                    if (Vida.Actual < antes) { vidas += " " + Vida.Actual; if (Vida.Actual == 50) yield return Foto("9_vida"); }
                    antes = Vida.Actual; volvio = Vector3.Distance(c.transform.position, vuelta) < 1.2f; yield return null;
                }
                Decir("sin vida vuelves al principio", volvio && vidas == "100 75 50 25" && Vida.Actual == 100 && c.cc.enabled, "vida " + vidas + " y a los " + (Time.time - tt).ToString("F1") + " s " + (volvio ? "al principio" : "sigue ahí") + " con " + Vida.Actual);
            }
            // saltarlas: pinchos sueltos y cada pareja de láseres
            int probadas = 0, saltadas = 0; string cuales = "";
            foreach (var g in trampas.GroupBy(t => t.name.TrimEnd('a', 'b')))
            {
                var b = g.First().GetComponent<Collider>().bounds; foreach (var t in g) b.Encapsulate(t.GetComponent<Collider>().bounds);
                var largo = g.First().GetComponent<Collider>().bounds.size; Vector3 eje = largo.x < largo.z ? Vector3.right : Vector3.forward; bool hecho = false;
                foreach (float sg in new[] { 1f, -1f })
                {
                    Vector3 dir = eje * sg, m = new Vector3(b.center.x, -3.95f, b.center.z), desde = m - dir * 4.2f;
                    if (hecho || Physics.CheckCapsule(desde + Vector3.up * 0.5f, desde + Vector3.up * 1.3f, 0.3f, 1, QueryTriggerInteraction.Ignore) || !Physics.Raycast(desde + Vector3.up, Vector3.down, 1.6f, 1, QueryTriggerInteraction.Ignore)
                        || Physics.SphereCast(desde + Vector3.up * 0.9f, 0.3f, dir, out _, 6.6f, 1, QueryTriggerInteraction.Ignore)) continue;
                    hecho = true; probadas++; bool paso = false;
                    for (int intento = 0; intento < 3 && !paso; intento++)
                    {
                    yield return new WaitForSeconds(1.1f);
                    c.Teletransportar(desde + Vector3.up * 0.05f); c.guinada = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg; yield return new WaitForSeconds(0.3f);
                    Vida.Curar(Vida.MAXIMA); e.mover = Vector2.up; e.correr = true; bool salto = false;
                    for (float q = 0f; q < 2f && !paso; q += Time.deltaTime)
                    {
                        float falta = Vector3.Dot(m - c.transform.position, dir);
                        if (!salto && falta < 1.95f) { e.saltar = true; salto = true; }
                        if (Vida.Actual < 100) break;
                        paso = falta < -1.6f; yield return null;
                    }
                    e.mover = Vector2.zero; e.correr = false;
                    }
                    if (paso) saltadas++; else cuales += " " + g.Key;
                }
            }
            Decir("se pueden saltar corriendo", probadas >= 6 && saltadas == probadas, saltadas + " de " + probadas + " probadas (de 15)" + (cuales != "" ? "; no:" + cuales : ""));
            // ni el techo nuevo ni nada deja ver el vacío
            int huecos = 0, mirados = 0; foreach (var p in NivelBunker.Instancia.puntos.Where(p => p.y < -3f && p.y > -6f)) { mirados++; if (!Physics.Raycast(p + Vector3.up * 0.5f, Vector3.up, 12f, 1, QueryTriggerInteraction.Ignore)) huecos++; }
            Decir("techo del laberinto sólido", huecos == 0 && mirados > 50, huecos + " huecos en " + mirados + " puntos");
            Partida.Recargar(); yield return null; yield return new WaitForSeconds(1f);
            Decir("el contador empieza de cero", Recogible.Cogidos("Coin") == 0 && Recogible.Todos.Count == 110, Recogible.Todos.Count + " objetos otra vez");
        }

        // el monstruo va de verdad del principio del laberinto a lo más lejano (por el hueco estrecho y rompiendo las cajas que tapan)
        {
            c = ControlesPC.Inst; mon = Monstruo; var am = mon.GetComponent<UnityEngine.AI.NavMeshAgent>(); Vector3 sale = FindAnyObjectByType<Trampa>().vuelta;
            foreach (var ll in Recogible.Todos.Where(o => o.transform.position.y < -2f && o.transform.position.y > -7f).OrderByDescending(o => Vector3.Distance(o.transform.position, sale)).Take(3).ToList())
            {
                UnityEngine.AI.NavMesh.SamplePosition(sale, out var s, 2f, UnityEngine.AI.NavMesh.AllAreas); am.Warp(s.position); int antes = mon.Rotos; float tk = Time.time; Vector3 p = ll.transform.position; float cerca = 999f;
                var cm = new UnityEngine.AI.NavMeshPath(); UnityEngine.AI.NavMesh.SamplePosition(new Vector3(p.x, -4f, p.z), out var hp, 2f, UnityEngine.AI.NavMesh.AllAreas); UnityEngine.AI.NavMesh.CalculatePath(s.position, hp.position, UnityEngine.AI.NavMesh.AllAreas, cm);
                float largo = 0f; for (int i = 1; i < cm.corners.Length; i++) largo += Vector3.Distance(cm.corners[i - 1], cm.corners[i]); float limite = largo / 3f * 1.5f + 30f;
                while (Time.time - tk < limite && cerca > 2f)
                { if (mon.estado != MonstruoIA.Estado.Investigar) mon.Investigar(new Vector3(p.x, -4f, p.z)); cerca = Mathf.Min(cerca, Vector2.Distance(new Vector2(hp.position.x, hp.position.z), new Vector2(mon.transform.position.x, mon.transform.position.z))); yield return new WaitForSeconds(0.2f); }
                Decir("el monstruo anda hasta " + ll.name, cerca <= 2f, (Time.time - tk).ToString("F0") + " s de " + limite.ToString("F0") + " (camino " + largo.ToString("F0") + " m), rompe " + (mon.Rotos - antes) + ", se queda a " + cerca.ToString("F1") + " m en " + mon.transform.position.ToString("F1"));
            }
        }

        // dos monstruos: uno en el laberinto y otro en las minas, de tipos distintos, cada uno en su zona
        dormirMinas = false; Partida.Recargar(); yield return null; yield return new WaitForSeconds(1f);
        {
            var a = Monstruo; var b = DeMinas; int total = FindObjectsByType<MonstruoIA>().Length;
            Decir("dos monstruos", total == 2 && a && b && a.tipo != b.tipo && a.transform.position.y > -6f && b.transform.position.y < -9f, total + ": " + (a ? a.name + " " + a.transform.position.ToString("F0") : "-") + ", " + (b ? b.name + " " + b.transform.position.ToString("F0") : "-"));
            Vector3 ia = a.transform.position, ib = b.transform.position; float ra = 0f, rb = 0f; bool zona = true;
            for (float t = 0f; t < 25f; t += Time.deltaTime)
            {
                ra = Mathf.Max(ra, Vector3.Distance(ia, a.transform.position)); rb = Mathf.Max(rb, Vector3.Distance(ib, b.transform.position));
                zona &= a.transform.position.y > -6f && b.transform.position.y < -9f; yield return null;
            }
            Decir("cada uno recorre su zona", zona && ra > 5f && rb > 5f, "laberinto se aleja " + ra.ToString("F0") + " m, minas " + rb.ToString("F0") + " m");
            c = ControlesPC.Inst; bool sitio = Acercar(c, b, 4f, 9f); float tm = Time.time;
            while (!Partida.Atrapado && Time.time - tm < 25f) { Ruido.Emitir(c.transform.position, 16f); yield return new WaitForSeconds(0.25f); }
            Decir("el de las minas te atrapa", Partida.Atrapado, "sitio=" + sitio + ", " + (Time.time - tm).ToString("F1") + " s" + (b ? ", estado " + b.estado + " a " + Vector3.Distance(c.transform.position, b.transform.position).ToString("F1") + " m" : ""));
            tm = Time.time; while (Partida.Atrapado && Time.time - tm < 10f) yield return null;
        }
        dormirMinas = true; yield return new WaitForSeconds(1f);

        // minas: la salida queda en un sitio al que se llega andando, y las cuevas nuevas también
        {
            var minas = NivelBunker.Instancia.puntos.Where(p => p.y < -9f).ToList(); var cam = new UnityEngine.AI.NavMeshPath();
            UnityEngine.AI.NavMesh.SamplePosition(NivelBunker.Instancia.escaleraMinas.GetComponent<BoxCollider>().bounds.center + Vector3.down * 4.6f, out var pie, 3f, UnityEngine.AI.NavMesh.AllAreas);
            var sal = FindAnyObjectByType<SalidaNivel>().transform.position;
            bool llega = UnityEngine.AI.NavMesh.CalculatePath(pie.position, sal, UnityEngine.AI.NavMesh.AllAreas, cam) && cam.status == UnityEngine.AI.NavMeshPathStatus.PathComplete;
            float largo = 0f; for (int i = 1; i < cam.corners.Length; i++) largo += Vector3.Distance(cam.corners[i - 1], cam.corners[i]);
            Decir("se llega a la salida", llega, "de " + pie.position.ToString("F0") + " a " + sal.ToString("F0") + ", " + largo.ToString("F0") + " m andando");
            float ancho = minas.Max(p => p.x) - minas.Min(p => p.x), fondo = minas.Max(p => p.z) - minas.Min(p => p.z);
            Decir("minas grandes", ancho > 100f && fondo > 60f, minas.Count + " puntos, " + ancho.ToString("F0") + " x " + fondo.ToString("F0") + " m");
            int caidas = 0; c = ControlesPC.Inst; mon = Monstruo; mon.enabled = false; mon.GetComponent<UnityEngine.AI.NavMeshAgent>().enabled = false; mon.transform.position = Vector3.up * 50f;
            for (int i = 0; i < 25; i++)
            {
                var p = minas[i * minas.Count / 25]; c.Teletransportar(p + Vector3.up * 0.15f); yield return new WaitForSeconds(0.5f);
                if (Mathf.Abs(c.transform.position.y - p.y) > 0.8f) { caidas++; Debug.Log("PRUEBA   mal suelo en " + p.ToString("F1") + " acaba en " + c.transform.position.ToString("F1")); }
            }
            Decir("suelo firme en las minas", caidas == 0, caidas + " de 25 mal");
            // lava: te quemas y vuelves a empezar el mismo nivel
            var lava = FindAnyObjectByType<Lava>(); int niv = Partida.Nivel;
            if (lava)
            {
                c.Teletransportar(lava.transform.position + Vector3.up * 1f + Vector3.forward * 8f);
                float tl = Time.time; while (!Partida.Atrapado && Time.time - tl < 4f) yield return null;
                bool quema = Partida.Atrapado; tl = Time.time;
                while (Partida.Atrapado && Time.time - tl < 8f) yield return null;
                yield return new WaitForSeconds(1.5f);
                Decir("la lava quema", quema && !Partida.Atrapado && Partida.Nivel == niv && ControlesPC.Inst.transform.position.y > -1f, "quema=" + quema + ", empieza otra vez en " + ControlesPC.Inst.transform.position.ToString("F1"));
            }
            else Decir("la lava quema", false, "no hay lava");
        }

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
