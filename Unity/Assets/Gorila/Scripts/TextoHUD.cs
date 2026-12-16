// Texto flotante delante de los ojos (NIVEL -2, TE ATRAPÓ...). Funciona en VR (canvas en el mundo).
using UnityEngine;
using UnityEngine.UI;

public class TextoHUD : MonoBehaviour
{
    static TextoHUD inst;
    Text texto;
    CanvasGroup grupo;
    float inicio, duracion;

    public static void Mostrar(string mensaje, Color color, float segundos)
    {
        if (inst == null)
        {
            var cam = Camera.main;
            if (cam == null) return;
            var canvas = CrearTexto(cam.transform, "", color, 80);
            canvas.name = "HUD";
            canvas.transform.localPosition = new Vector3(0f, 0.02f, 0.6f);
            canvas.transform.localRotation = Quaternion.identity;
            canvas.transform.localScale = Vector3.one * 0.0009f;
            inst = canvas.gameObject.AddComponent<TextoHUD>();
            inst.texto = canvas.GetComponentInChildren<Text>();
            inst.grupo = canvas.gameObject.AddComponent<CanvasGroup>();
        }
        inst.texto.text = mensaje;
        inst.texto.color = color;
        inst.inicio = Time.time; inst.duracion = segundos;
    }

    /// Un fogonazo de color que se apaga solo.
    public static void Destello(Color color, float segundos)
    {
        var cam = Camera.main; if (cam == null) return;
        var canvas = CrearTexto(cam.transform, "", color, 10); canvas.name = "Destello";
        canvas.transform.localPosition = new Vector3(0f, 0f, 0.65f); canvas.transform.localScale = Vector3.one * 0.004f;
        canvas.gameObject.AddComponent<Image>().color = color;
        var h = canvas.gameObject.AddComponent<TextoHUD>(); h.grupo = canvas.gameObject.AddComponent<CanvasGroup>();
        h.inicio = Time.time; h.duracion = segundos; h.fogonazo = true;
        Destroy(canvas.gameObject, segundos);
    }

    bool fogonazo;

    void Update()
    {
        float t = Time.time - inicio;
        if (fogonazo) { grupo.alpha = 1f - t / duracion; return; }
        float a = t < 0.4f ? t / 0.4f : t > duracion - 0.8f ? Mathf.Clamp01((duracion - t) / 0.8f) : 1f;
        grupo.alpha = a;
    }

    /// Texto en el mundo (sirve en VR).
    public static Canvas CrearTexto(Transform padre, string texto, Color color, int tamano)
    {
        var go = new GameObject("Texto", typeof(RectTransform));
        go.transform.SetParent(padre, false);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.WorldSpace;
        ((RectTransform)go.transform).sizeDelta = new Vector2(900f, 300f);
        var txt = new GameObject("T", typeof(RectTransform)).AddComponent<Text>();
        txt.transform.SetParent(go.transform, false);
        var rt = (RectTransform)txt.transform; rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.sizeDelta = Vector2.zero;
        txt.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        txt.fontSize = tamano; txt.alignment = TextAnchor.MiddleCenter; txt.color = color; txt.supportRichText = true;
        txt.horizontalOverflow = HorizontalWrapMode.Overflow; txt.verticalOverflow = VerticalWrapMode.Overflow;
        txt.text = texto;
        var sombra = txt.gameObject.AddComponent<Outline>(); sombra.effectColor = new Color(0f, 0f, 0f, 0.8f); sombra.effectDistance = new Vector2(3f, -3f);
        return canvas;
    }
}
