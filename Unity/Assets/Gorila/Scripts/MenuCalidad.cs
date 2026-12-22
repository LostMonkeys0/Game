// Calidad gráfica: BAJA, MEDIA o ALTA. Se elige al empezar (si las gafas o el PC no lo aguantan, se baja)
// y se guarda para la próxima vez.
//   - PC: botones en la pantalla de inicio (o teclas 1, 2, 3).
//   - Gafas: tres botones flotando delante de ti al empezar; se tocan con la mano.
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class MenuCalidad : MonoBehaviour
{
    public static readonly string[] NOMBRES = { "LOW", "MEDIUM", "HIGH" };
    const string CLAVE = "LostMonkeys_calidad";
    public static int Actual { get; private set; } = 2;

    // lo que trae el juego de serie (= ALTA), para poder volver a ello
    static bool guardado; static float escalaBase, sombrasBase; static int msaaBase, lucesBase;
    static readonly Dictionary<Light, LightShadows> sombrasLuz = new Dictionary<Light, LightShadows>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Iniciar()
    {
        Actual = Mathf.Clamp(PlayerPrefs.GetInt(CLAVE, 2), 0, 2);
        SceneManager.sceneLoaded += (s, m) => Aplicar();
        Application.quitting += Restaurar;
        Aplicar();
    }

    public static void Poner(int nivel)
    {
        Actual = Mathf.Clamp(nivel, 0, 2);
        PlayerPrefs.SetInt(CLAVE, Actual); PlayerPrefs.Save();
        Aplicar();
    }

    static void Aplicar()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (urp)
        {
            if (!guardado) { guardado = true; escalaBase = urp.renderScale; sombrasBase = urp.shadowDistance; msaaBase = urp.msaaSampleCount; lucesBase = urp.maxAdditionalLightsCount; }
            urp.renderScale = escalaBase * new[] { 0.7f, 0.85f, 1f }[Actual];             // menos píxeles = más fluido
            urp.msaaSampleCount = Actual == 2 ? msaaBase : Actual == 1 ? Mathf.Min(msaaBase, 2) : 1;
            urp.shadowDistance = sombrasBase * new[] { 0.35f, 0.7f, 1f }[Actual];
            urp.maxAdditionalLightsCount = Actual == 2 ? lucesBase : Mathf.Min(lucesBase, Actual == 1 ? 6 : 4);
        }
        // en BAJA las luces no hacen sombras
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (!sombrasLuz.ContainsKey(l)) sombrasLuz[l] = l.shadows;
            l.shadows = Actual == 0 && l.type != LightType.Directional ? LightShadows.None : sombrasLuz[l];
        }
        var cam = Camera.main;
        if (cam && cam.TryGetComponent<UniversalAdditionalCameraData>(out var datos)) datos.renderPostProcessing = Actual > 0;   // brillos y color de cine
        // en las gafas, los bordes de la imagen se dibujan con menos detalle (casi no se nota y va mucho más fluido)
        var pantallas = new List<UnityEngine.XR.XRDisplaySubsystem>();
        SubsystemManager.GetSubsystems(pantallas);
        foreach (var p in pantallas) if (p.running) p.foveatedRenderingLevel = new[] { 1f, 0.6f, 0.25f }[Actual];
    }

    // en el editor el asset se queda cambiado al parar: lo dejamos como venía
    static void Restaurar()
    {
        var urp = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
        if (!urp || !guardado) return;
        urp.renderScale = escalaBase; urp.shadowDistance = sombrasBase; urp.msaaSampleCount = msaaBase; urp.maxAdditionalLightsCount = lucesBase;
    }

    // ------------------------------------------------------------------ menú en las gafas
    MovimientoBrazosVR jugador;
    readonly List<(Image fondo, Vector3 local)> botones = new List<(Image, Vector3)>();
    float tEspera, tToque;
    bool colocado;
    static readonly Color NORMAL = new Color(0.15f, 0.15f, 0.17f, 0.9f), ELEGIDO = new Color(0.15f, 0.65f, 0.25f, 0.95f);

    public static void CrearVR(MovimientoBrazosVR jugador)
    {
        if (!jugador || !jugador.cabeza) return;
        var go = new GameObject("MenuCalidad");
        var m = go.AddComponent<MenuCalidad>(); m.jugador = jugador; m.tEspera = Time.time + 3.5f;   // después de medir tu altura
        go.SetActive(true);
    }

    void Update()
    {
        if (!jugador) { Destroy(gameObject); return; }
        var cab = jugador.cabeza;
        if (!colocado)
        {
            if (Time.time < tEspera) return;
            colocado = true;
            Vector3 f = cab.forward; f.y = 0f; f = f.sqrMagnitude > 0.01f ? f.normalized : jugador.transform.forward;
            transform.position = cab.position + f * 0.5f + Vector3.down * 0.22f;
            transform.rotation = Quaternion.LookRotation(f, Vector3.up);
            Construir();
        }
        // te alejas: se esconde; vuelves al inicio: aparece otra vez
        bool cerca = (cab.position - transform.position).sqrMagnitude < 2.5f * 2.5f;
        foreach (Transform h in transform) h.gameObject.SetActive(cerca);
        if (!cerca || Time.time < tToque) return;
        for (int i = 0; i < botones.Count; i++)
        {
            Vector3 c = transform.TransformPoint(botones[i].local);
            foreach (var mano in new[] { jugador.mandoIzquierdo, jugador.mandoDerecho })
                if (mano && (mano.position - c).sqrMagnitude < 0.09f * 0.09f)
                {
                    Poner(i); Pintar(); tToque = Time.time + 0.6f;
                    Sonidos.Reproducir(Sonidos.Palmada, c, 0.3f, 1.3f, 4f);
                    return;
                }
        }
    }

    void Construir()
    {
        var titulo = TextoHUD.CrearTexto(transform, "QUALITY\n<size=22>Touch one with your hand. If the game is not smooth, choose a lower one.</size>", new Color(0.95f, 0.95f, 0.9f), 40);
        titulo.transform.localPosition = new Vector3(0f, 0.17f, 0f); titulo.transform.localScale = Vector3.one * 0.0006f;
        for (int i = 0; i < 3; i++)
        {
            Vector3 local = new Vector3((i - 1) * 0.2f, 0f, 0f);
            var lienzo = TextoHUD.CrearTexto(transform, NOMBRES[i], Color.white, 46);
            lienzo.transform.localPosition = local; lienzo.transform.localScale = Vector3.one * 0.0006f;
            ((RectTransform)lienzo.transform).sizeDelta = new Vector2(260f, 160f);
            var fondo = new GameObject("Fondo", typeof(RectTransform)).AddComponent<Image>();
            fondo.transform.SetParent(lienzo.transform, false); fondo.transform.SetAsFirstSibling();
            var rt = (RectTransform)fondo.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
            botones.Add((fondo, local));
        }
        Pintar();
    }

    void Pintar() { for (int i = 0; i < botones.Count; i++) botones[i].fondo.color = i == Actual ? ELEGIDO : NORMAL; }
}
