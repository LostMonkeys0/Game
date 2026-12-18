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
    Quaternion giroI, giroD;
    float vy, fase;
    float tSuelo = -1f, tPulsado = -1f;     // el salto vale un momento después de salir de un borde o pulsado justo antes de aterrizar
    Vector3 inicio, seguro;      // seguro: último suelo del mapa que pisaste
    GUIStyle titulo, texto, marcador;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Arrancar()
    {
        if (!Application.isEditor) Ventana();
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
            if (tecla || (r != null && r.leftButton.wasPressedThisFrame)) Pausar(false);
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
        float s = Mathf.Sin(fase), fuerza = mueve ? (trepa ? 1.3f : sigilo ? 0.5f : 1f) : 0.15f;
        PonerMano(manoI, giroI, -1f, s * fuerza, trepa, dt);
        PonerMano(manoD, giroD, 1f, -s * fuerza, trepa, dt);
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
    }
}
#endif
