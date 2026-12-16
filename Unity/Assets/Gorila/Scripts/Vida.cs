// La vida del jugador: las trampas del laberinto la van quitando y los botiquines la curan. Si se acaba, vuelves
// al principio del laberinto con la barra llena. El monstruo y la lava siguen atrapándote a la primera.
using UnityEngine;
using UnityEngine.UI;

public class Vida : MonoBehaviour
{
    public const int MAXIMA = 100, TRAMPA = 25, BOTIQUIN = 50;
    public static int Actual { get; private set; } = MAXIMA;

    static Vida barra;
    RectTransform relleno;
    Image color;
    float visto = MAXIMA;

    /// Al empezar el nivel: vida llena y la barra delante de la cámara.
    public static void Preparar()
    {
        Actual = MAXIMA;
        var cam = Camera.main;
        if (cam == null || barra != null) return;
        var canvas = TextoHUD.CrearTexto(cam.transform, "HEALTH", Color.white, 20);
        canvas.name = "Barra de vida";
        ((RectTransform)canvas.transform).sizeDelta = new Vector2(300f, 26f);
        bool pc = false;
#if LOSTMONKEYS_PC || UNITY_EDITOR
        pc = ControlesPC.Inst != null;
#endif
        if (pc)
        {
        canvas.transform.localPosition = new Vector3(-0.64f, 0.375f, 0.6f);      // arriba a la izquierda, bajo el contador
        canvas.transform.localScale = Vector3.one * 0.001f;
        }
        else
        {
        canvas.transform.localPosition = new Vector3(0f, -0.19f, 0.6f);          // en las gafas: abajo, en el centro
        canvas.transform.localScale = Vector3.one * 0.0007f;
        }
        barra = canvas.gameObject.AddComponent<Vida>();
        // se ve aunque tengas una pared pegada a la cara
        var encima = new Material(Canvas.GetDefaultCanvasMaterial());
        encima.SetInt("unity_GUIZTestMode", (int)UnityEngine.Rendering.CompareFunction.Always);
        var texto = canvas.GetComponentInChildren<Text>(); texto.material = encima;
        barra.Franja("Fondo", new Color(0f, 0f, 0f, 0.65f), 0f, encima);
        barra.color = barra.Franja("Relleno", Color.green, 3f, encima);
        barra.relleno = barra.color.rectTransform;
        texto.transform.SetAsLastSibling();
        barra.Pintar();
    }

    Image Franja(string n, Color c, float margen, Material m)
    {
        var i = new GameObject(n, typeof(RectTransform)).AddComponent<Image>();
        i.transform.SetParent(transform, false); i.color = c; i.material = m; i.raycastTarget = false;
        var r = i.rectTransform; r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one;
        r.offsetMin = Vector2.one * margen; r.offsetMax = -Vector2.one * margen;
        return i;
    }

    /// Quita vida. Devuelve true si se ha acabado.
    public static bool Quitar(int cuanto)
    {
        Actual = Mathf.Max(0, Actual - cuanto);
        return Actual == 0;
    }

    public static void Curar(int cuanto) { Actual = Mathf.Min(MAXIMA, Actual + cuanto); }

    void Update()
    {
        if (Mathf.Approximately(visto, Actual)) return;
        visto = Mathf.MoveTowards(visto, Actual, 120f * Time.deltaTime);
        Pintar();
    }

    void Pintar()
    {
        float k = visto / MAXIMA;
        relleno.offsetMax = new Vector2(-3f - 294f * (1f - k), -3f);
        color.color = k > 0.5f ? new Color(0.2f, 0.65f, 0.25f) : k > 0.25f ? new Color(0.85f, 0.6f, 0.1f) : new Color(0.8f, 0.12f, 0.1f);
    }
}
