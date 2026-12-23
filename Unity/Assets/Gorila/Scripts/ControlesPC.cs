// Emulador para PC: juega el juego completo sin gafas, con teclado y ratón.
// El ratón es la cabeza, WASD mueve el cuerpo y las manos de gorila se animan solas; cada palmada
// hace el mismo ruido que en VR, así que los monstruos te oyen igual.
// Solo existe en la versión de PC (define LOSTMONKEYS_PC, lo pone "Gorila VR > Crear emulador para PC"):
// el APK de las Quest no lo lleva. También va con el botón Play de Unity, si no hay unas gafas conectadas.
#if LOSTMONKEYS_PC || UNITY_EDITOR
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

public class ControlesPC : MonoBehaviour
{
    public struct Entrada { public Vector2 mover, mirar; public bool correr, agachar, saltar; }
    /// La prueba automática maneja al jugador por aquí en lugar del teclado.
    public static System.Func<Entrada> Simulada;
    public static ControlesPC Inst;
    public static bool EnPausa => pausa;
    static bool pausa = true;      // al abrir el juego sale la pantalla de controles

    const float ANDAR = 3.2f, CORRER = 5.5f, SIGILO = 1.5f, TREPAR = 2.4f, SALTO = 4.8f, GRAVEDAD = 14f;
    const float ALTO = 1.6f, ALTO_AGACHADO = 1f, SENSIBILIDAD = 0.11f;

    public CharacterController cc;
    public Transform camara;
    public float guinada, cabeceo;
    public bool EnEscalera { get; private set; }
    readonly List<BoxCollider> escaleras = new List<BoxCollider>();
    Transform manoI, manoD;
    BrazosGorila brazos;
    readonly Vector3[] apoyo = new Vector3[2], desde = new Vector3[2];
    readonly bool[] apoyada = new bool[2];
    Quaternion giroI, giroD;
    float vy, fase;
    float tSuelo = -1f, tPulsado = -1f;     // el salto vale un momento después de salir de un borde o pulsado justo antes de aterrizar
    Vector3 inicio, seguro;      // seguro: último suelo del mapa que pisaste
    GUIStyle titulo, texto, marcador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Arrancar()
    {
        if (!Application.isEditor) Ventana();
        if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-vr") >= 0) return;      // prueba del movimiento de las gafas (PruebaVR)
        Application.targetFrameRate = 72;         // como las Quest
        SceneManager.sceneLoaded += (e, m) =>
        {
            if (Application.isEditor && UnityEngine.XR.XRSettings.isDeviceActive) return;      // Play con gafas: se juega en VR
            var mov = FindAnyObjectByType<MovimientoBrazosVR>();
            if (mov && !mov.GetComponent<ControlesPC>()) mov.gameObject.AddComponent<ControlesPC>();
        };
    }

    static void Ventana()
    {
        bool grande = Display.main.systemHeight >= 1080;
        Screen.SetResolution(grande ? 1600 : 1280, grande ? 900 : 720, FullScreenMode.Windowed);
    }

    void Awake()
    {
        Inst = this;
        var mov = GetComponent<MovimientoBrazosVR>();
        camara = mov.cabeza;

        // las manos pasan a colgar de la cámara; los mandos, rayos y seguimiento de las gafas se apagan
        manoI = Colgar("Mano_L"); manoD = Colgar("Mano_R");
        // en la malla los dedos miran a -Z: media vuelta para que apunten hacia delante y el brazo venga hacia ti
        giroI = giroD = Quaternion.Euler(0f, 180f, 0f);
        foreach (var m in new[] { manoI, manoD }) if (m) m.localScale = Vector3.one * 0.6f;
        foreach (var b in GetComponentsInChildren<MonoBehaviour>(true))
            if (b != null && b != this && !b.GetType().Name.StartsWith("UniversalAdditional")) b.enabled = false;
        if (mov.mandoIzquierdo) mov.mandoIzquierdo.gameObject.SetActive(false);
        if (mov.mandoDerecho) mov.mandoDerecho.gameObject.SetActive(false);
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name.Contains("Vignette")) t.gameObject.SetActive(false);
        // el gorila entero, con hombros y brazos: sustituye a las dos manos sueltas
        var cuerpo = transform.Find("CuerpoGorila");
        if (cuerpo)
        {
            cuerpo.gameObject.SetActive(true); brazos = cuerpo.GetComponent<BrazosGorila>(); brazos.enabled = true; brazos.Preparar(camara);
            if (manoI) manoI.gameObject.SetActive(false);
            if (manoD) manoD.gameObject.SetActive(false);
        }

        // el cuerpo: cápsula que anda y sube escalones; la esfera de VR queda solo para activar la salida
        var rb = GetComponent<Rigidbody>();
        rb.interpolation = RigidbodyInterpolation.None;
        rb.collisionDetectionMode = CollisionDetectionMode.ContinuousSpeculative;
        rb.isKinematic = true;
        foreach (var s in GetComponents<SphereCollider>()) s.isTrigger = true;
        cc = GetComponent<CharacterController>();
        if (cc == null) cc = gameObject.AddComponent<CharacterController>();
        cc.radius = 0.28f; cc.stepOffset = 0.4f; cc.slopeLimit = 55f; cc.skinWidth = 0.03f;
        cc.height = ALTO; cc.center = Vector3.up * (ALTO * 0.5f);
        cc.enabled = true;

        for (var p = camara.parent; p != null && p != transform; p = p.parent)
        { p.localPosition = Vector3.zero; p.localRotation = Quaternion.identity; }
        camara.GetComponent<Camera>().fieldOfView = 75f;
        guinada = transform.eulerAngles.y;
        inicio = seguro = transform.position;

        foreach (var b in FindObjectsByType<BoxCollider>())
            if (b.name.StartsWith("LADDERZONE") && !b.name.EndsWith("MazeExit")) escaleras.Add(b);   // MazeExit sale al vacío: no hay mapa encima
        foreach (var l in FindObjectsByType<Light>()) l.shadows = LightShadows.None;                 // como en las Quest, y va mucho más fluido
        ColocarCamara(ALTO);
        Pausar(pausa && Simulada == null);
    }

    Transform Colgar(string nombre)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
            if (t.name == nombre) { var r = t.localRotation; t.SetParent(camara, false); t.localRotation = r; return t; }
        return null;
    }

    public static void Pausar(bool si)
    {
        pausa = si;
        Time.timeScale = si ? 0f : 1f;
        AudioListener.pause = si;
        if (Simulada != null) return;
        Cursor.lockState = si ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = si;
    }

    void OnApplicationFocus(bool foco) { if (!foco && Simulada == null) Pausar(true); }

    void Update()
    {
        var k = Keyboard.current; var r = Mouse.current;
        if (k != null && k.f11Key.wasPressedThisFrame)
        {
            if (Screen.fullScreen) Ventana();
            else Screen.SetResolution(Display.main.systemWidth, Display.main.systemHeight, FullScreenMode.FullScreenWindow);
        }
        if (pausa)
        {
            bool tecla = k != null && (k.wKey.wasPressedThisFrame || k.aKey.wasPressedThisFrame || k.sKey.wasPressedThisFrame || k.dKey.wasPressedThisFrame
                                    || k.upArrowKey.wasPressedThisFrame || k.spaceKey.wasPressedThisFrame || k.enterKey.wasPressedThisFrame);
            // botones de calidad: teclas 1 2 3 o clic encima (ese clic no empieza la partida)
            if (k != null && (k.digit1Key.wasPressedThisFrame || k.numpad1Key.wasPressedThisFrame)) MenuCalidad.Poner(0);
            else if (k != null && (k.digit2Key.wasPressedThisFrame || k.numpad2Key.wasPressedThisFrame)) MenuCalidad.Poner(1);
            else if (k != null && (k.digit3Key.wasPressedThisFrame || k.numpad3Key.wasPressedThisFrame)) MenuCalidad.Poner(2);
            bool enBotones = r != null && zonaCalidad.Contains(new Vector2(r.position.ReadValue().x, Screen.height - r.position.ReadValue().y));
            if (tecla || (r != null && r.leftButton.wasPressedThisFrame && !enBotones)) Pausar(false);
            else if (k != null && k.qKey.wasPressedThisFrame) Application.Quit();
            return;
        }
        if (k != null && k.escapeKey.wasPressedThisFrame) { Pausar(true); return; }
        if (Partida.Atrapado) return;              // te ha cogido: ya no te mueves

        Mover(Simulada != null ? Simulada() : Leer(k, r));
    }

    static Entrada Leer(Keyboard k, Mouse r)
    {
        var e = new Entrada();
        if (k != null)
        {
            e.mover.x = (k.dKey.isPressed || k.rightArrowKey.isPressed ? 1 : 0) - (k.aKey.isPressed || k.leftArrowKey.isPressed ? 1 : 0);
            e.mover.y = (k.wKey.isPressed || k.upArrowKey.isPressed ? 1 : 0) - (k.sKey.isPressed || k.downArrowKey.isPressed ? 1 : 0);
            e.correr = k.leftShiftKey.isPressed;
            e.agachar = k.leftCtrlKey.isPressed || k.cKey.isPressed;
            e.saltar = k.spaceKey.wasPressedThisFrame;
        }
        if (r != null) e.mirar = r.delta.ReadValue() * SENSIBILIDAD;
        return e;
    }

    void Mover(Entrada e)
    {
        float dt = Time.deltaTime;
        if (e.mover.sqrMagnitude > 1f) e.mover.Normalize();
        guinada += e.mirar.x;
        cabeceo = Mathf.Clamp(cabeceo - e.mirar.y, -85f, 85f);
        transform.rotation = Quaternion.Euler(0f, guinada, 0f);

        // agacharse (y no levantarse si hay techo encima)
        bool techo = cc.height < ALTO - 0.05f && Physics.SphereCast(transform.position + Vector3.up * 0.5f, 0.25f, Vector3.up, out _, ALTO - 0.7f,
                                                                  ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
        cc.height = Mathf.MoveTowards(cc.height, e.agachar || techo ? ALTO_AGACHADO : ALTO, 4f * dt);
        cc.center = Vector3.up * (cc.height * 0.5f);
        bool sigilo = cc.height < ALTO - 0.1f;

        Vector3 dir = transform.right * e.mover.x + transform.forward * e.mover.y;
        float rapidez = sigilo ? SIGILO : e.correr ? CORRER : ANDAR;
        Vector3 vel = dir * rapidez;

        EnEscalera = false;
        foreach (var z in escaleras) if (z && z.bounds.Intersects(cc.bounds)) { EnEscalera = true; break; }
        // para subir hay que tener la escalera delante (si no, al pasar por encima del hueco saldrías flotando)
        Vector3 delante = transform.position + transform.forward * 0.45f;
        bool tope = Physics.CheckCapsule(delante + Vector3.up * 0.33f, delante + Vector3.up * (cc.height - 0.3f), 0.25f,
                                         ~(1 << gameObject.layer), QueryTriggerInteraction.Ignore);
        bool trepa = EnEscalera && (e.mover.y < -0.1f || (e.mover.y > 0.1f && (tope || (cabeceo > 35f && !cc.isGrounded))));
        if (e.saltar) tPulsado = Time.time;
        if (cc.isGrounded) tSuelo = Time.time;
        if (trepa)
        {
            // W sube y S baja; mirando hacia abajo, W también baja
            float sentido = e.mover.y * (cabeceo > 35f ? -1f : 1f);
            vy = sentido * TREPAR;
            vel = dir * (sentido < 0f && cc.isGrounded ? rapidez : 0.8f);
        }
        else if (Time.time - tPulsado < 0.15f && Time.time - tSuelo < 0.15f && vy <= 0f) { vy = SALTO; tPulsado = tSuelo = -1f; }
        else if (cc.isGrounded) vy = -2f;
        else vy = Mathf.Max(vy - GRAVEDAD * dt, -18f);
        vel.y = vy;
        var golpe = cc.Move(vel * dt);
        if ((golpe & CollisionFlags.Above) != 0 && vy > 0f && !trepa) vy = 0f;

        // por si te sales del mapa: vuelves al último suelo bueno
        if (cc.isGrounded && UnityEngine.AI.NavMesh.SamplePosition(transform.position, out var suelo, 0.4f, UnityEngine.AI.NavMesh.AllAreas)) seguro = suelo.position;
        if (transform.position.y < seguro.y - 18f || transform.position.y < inicio.y - 60f) Teletransportar(seguro + Vector3.up * 0.1f);

        Manos(dt, dir.magnitude * rapidez, trepa, sigilo);
        ColocarCamara(cc.height);
    }

    public void Teletransportar(Vector3 p)
    {
        cc.enabled = false;
        transform.position = p;
        GetComponent<Rigidbody>().position = p;
        vy = 0f;
        cc.enabled = true;
    }

    void ColocarCamara(float alto)
    {
        float bote = Mathf.Abs(Mathf.Sin(fase)) * 0.035f;
        camara.localPosition = Vector3.up * (alto - 0.12f + bote);
        camara.localRotation = Quaternion.Euler(cabeceo, 0f, 0f);
    }

    // una palmada con cada mano por turnos, como cuando te empujas con los brazos en VR
    void Manos(float dt, float v, bool trepa, bool sigilo)
    {
        bool mueve = trepa || (cc.isGrounded && v > 0.2f);
        if (mueve)
        {
            float antes = fase;
            fase += dt * (trepa ? 5f : 2.2f + v * 1.25f);
            int a = Mathf.FloorToInt(antes / Mathf.PI), b = Mathf.FloorToInt(fase / Mathf.PI);
            if (a != b)
            {
                Vector3 pos = transform.position + transform.right * (b % 2 == 0 ? -0.3f : 0.3f) + transform.forward * 0.4f;
                // mismo alcance que las palmadas de VR (3 a 16 m); agachado casi no se oye
                Ruido.Emitir(pos, sigilo ? 2f : Mathf.Clamp(1f + v * 2.3f, 3f, 16f));
                Sonidos.Reproducir(Sonidos.Palmada, pos, sigilo ? 0.08f : Mathf.Clamp(v * 0.1f, 0.2f, 0.6f), Random.Range(0.92f, 1.08f), 10f);
            }
        }
        if (brazos) { Andar(dt, v, trepa); return; }
        float s = Mathf.Sin(fase), fuerza = mueve ? (trepa ? 1.3f : sigilo ? 0.5f : 1f) : 0.15f;
        PonerMano(manoI, giroI, -1f, s * fuerza, trepa, dt);
        PonerMano(manoD, giroD, 1f, -s * fuerza, trepa, dt);
    }

    // A cuatro patas: cada mano se planta en el suelo por delante, el cuerpo pasa por encima y, cuando le toca,
    // se levanta, sube hasta verse delante de ti y baja a plantarse otra vez más adelante.
    void Andar(float dt, float v, bool trepa)
    {
        Vector3 fw = transform.forward, der = transform.right;
        bool suelo = cc.isGrounded && !trepa;
        float paso = Mathf.Lerp(0.55f, 1.25f, Mathf.InverseLerp(0f, CORRER, v));      // cuánto por delante se planta
        for (int i = 0; i < 2; i++)
        {
            float lado = i == 0 ? -1f : 1f;
            Vector3 hombro = brazos.Hombro(lado);
            if (!suelo)
            {
                // en el aire o trepando: las manos por delante, como agarrándose
                float sb = Mathf.Sin(fase + i * Mathf.PI);
                Vector3 local = trepa ? new Vector3(lado * 0.35f, -0.15f + sb * 0.22f, 0.65f) : new Vector3(lado * 0.42f, -0.45f, 0.7f);
                Mover(i, camara.TransformPoint(local), dt, 12f); apoyada[i] = false; continue;
            }
            Vector3 nuevo = Suelo(transform.position + fw * paso + der * lado * 0.38f, hombro.y);
            float u = Mathf.Repeat(fase + i * Mathf.PI, 2f * Mathf.PI);
            bool muevePaso = v > 0.2f && u >= Mathf.PI;
            if (!apoyada[i] || Vector3.Distance(hombro, apoyo[i]) > brazos.Alcance * 1.15f) { apoyo[i] = desde[i] = nuevo; apoyada[i] = true; }
            if (muevePaso)
            {
                float k = (u - Mathf.PI) / Mathf.PI;               // 0 al despegar, 1 al plantar
                if (k < 0.08f) desde[i] = apoyo[i];
                // sube hasta delante de los ojos y baja a plantarse
                Vector3 alto = Vector3.Lerp(desde[i], nuevo, 0.6f); alto.y = hombro.y - 0.05f; alto += der * lado * 0.05f;
                float a = 1f - k;
                Vector3 p = a * a * desde[i] + 2f * a * k * alto + k * k * nuevo;
                brazosMeta[i] = p + Vector3.up * 0.22f;
                if (k > 0.92f) apoyo[i] = nuevo;
            }
            else
            {
                // quieto: si al girar la mano se queda atrás o lejos de su sitio, se vuelve a apoyar delante
                Vector3 sitio = Suelo(transform.position + fw * 0.55f + der * lado * 0.38f, hombro.y);
                if (Vector3.Distance(apoyo[i], sitio) > 0.45f) apoyo[i] = sitio;
                brazosMeta[i] = apoyo[i] + Vector3.up * 0.22f;
            }
            Mover(i, brazosMeta[i], dt, 30f);
        }
        brazos.inclinacion = Mathf.MoveTowards(brazos.inclinacion, suelo ? Mathf.Lerp(8f, 22f, Mathf.InverseLerp(0f, CORRER, v)) : 4f, 40f * dt);
    }

    readonly Vector3[] brazosMeta = new Vector3[2];

    void Mover(int i, Vector3 p, float dt, float rapidez)
    {
        float k = 1f - Mathf.Exp(-rapidez * dt);
        if (i == 0) brazos.munecaI = Vector3.Lerp(brazos.munecaI, p, k); else brazos.munecaD = Vector3.Lerp(brazos.munecaD, p, k);
    }

    static Vector3 Suelo(Vector3 p, float alto)
    {
        return Physics.Raycast(new Vector3(p.x, alto, p.z), Vector3.down, out var h, alto - p.y + 1.5f, ~(1 << 2), QueryTriggerInteraction.Ignore) ? h.point : p;
    }

    static void PonerMano(Transform mano, Quaternion giro, float lado, float s, bool trepa, float dt)
    {
        if (!mano) return;
        Vector3 p = trepa ? new Vector3(lado * 0.22f, -0.12f + s * 0.16f, 0.55f)
                          : new Vector3(lado * 0.32f, -0.36f + Mathf.Max(0f, s) * 0.09f, 0.6f + s * 0.12f);
        float k = 1f - Mathf.Exp(-14f * dt);
        mano.localPosition = Vector3.Lerp(mano.localPosition, p, k);
        mano.localRotation = Quaternion.Slerp(mano.localRotation, Quaternion.Euler(trepa ? -35f : -8f, -lado * 8f, 0f) * giro, k);
    }

    static Rect zonaCalidad;
    GUIStyle botonCalidad;

    void OnGUI()
    {
        float u = Screen.height / 720f;
        if (titulo == null)
        {
            titulo = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            texto = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.UpperCenter, richText = true };
            titulo.normal.textColor = Color.white; texto.normal.textColor = new Color(0.85f, 0.85f, 0.82f);
        }
        if (!pausa)
        {
            if (Partida.Atrapado || Recogible.Todos.Count + Recogible.Cogidos("Coin") == 0) return;
            marcador ??= new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold };
            marcador.normal.textColor = new Color(1f, 0.9f, 0.6f); marcador.fontSize = Mathf.RoundToInt(18 * u);
            GUI.Label(new Rect(16 * u, 12 * u, Screen.width, 30 * u), (Recogible.Total("Key") > 0 ? "Keys " + Recogible.Cogidos("Key") + "/" + Recogible.Total("Key") + "    " : "") + "Coins " + Recogible.Cogidos("Coin") + "/" + Recogible.Total("Coin")
                + "    Batteries " + Recogible.Cogidos("Battery") + "    Medkits " + Recogible.Cogidos("Medkit"), marcador);
            return;
        }
        titulo.fontSize = Mathf.RoundToInt(64 * u); texto.fontSize = Mathf.RoundToInt(22 * u);
        GUI.color = new Color(0f, 0f, 0f, 0.8f);
        GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(0, 90 * u, Screen.width, 90 * u), "LOST MONKEYS", titulo);
        GUI.Label(new Rect(0, 172 * u, Screen.width, 36 * u), Partida.ETIQUETA, texto);
        GUI.Label(new Rect(0, 210 * u, Screen.width, 460 * u),
            "<b>CLICK OR PRESS W TO PLAY</b>\n\n" +
            "W A S D  -  Move          Mouse  -  Look\n" +
            "Shift  -  Run (loud)          Ctrl / C  -  Sneak (quiet)\n" +
            "Space  -  Jump\n" +
            "Ladders:  W  -  Climb up          S  -  Climb down\n\n" +
            "Find the green EXIT at the bottom of the mines.\nThe monsters can hear you.\nIn the maze, run and jump over the lasers and spikes: they hurt. Medkits heal you.\n\n" +
            "Esc  -  Pause          F11  -  Full screen          Q  -  Quit (in this menu)", texto);
        // calidad: si no va fluido, elige una más baja
        botonCalidad ??= new GUIStyle(GUI.skin.button) { fontStyle = FontStyle.Bold };
        botonCalidad.fontSize = Mathf.RoundToInt(20 * u);
        float bw = 150 * u, bh = 40 * u, y0 = Screen.height - 62 * u, x0 = Screen.width * 0.5f - bw * 1.5f - 10 * u;
        zonaCalidad = new Rect(x0 - 160 * u, y0 - 4 * u, bw * 3 + 20 * u + 160 * u, bh + 8 * u);
        var etiqueta = new GUIStyle(texto) { alignment = TextAnchor.MiddleRight };
        GUI.Label(new Rect(x0 - 170 * u, y0, 160 * u, bh), "<b>QUALITY</b>", etiqueta);
        for (int i = 0; i < 3; i++)
        {
            GUI.backgroundColor = i == MenuCalidad.Actual ? new Color(0.3f, 0.9f, 0.4f) : Color.white;
            if (GUI.Button(new Rect(x0 + i * (bw + 10 * u), y0, bw, bh), (i + 1) + "  " + MenuCalidad.NOMBRES[i], botonCalidad)) MenuCalidad.Poner(i);
        }
        GUI.backgroundColor = Color.white;
    }
}
#endif
