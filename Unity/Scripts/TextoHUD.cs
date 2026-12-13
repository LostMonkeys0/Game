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
            var canvas = GeneradorNivel.CrearTexto(cam.transform, "", color, 80);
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

    void Update()
    {
        float t = Time.time - inicio;
        float a = t < 0.4f ? t / 0.4f : t > duracion - 0.8f ? Mathf.Clamp01((duracion - t) / 0.8f) : 1f;
        grupo.alpha = a;
    }
}
