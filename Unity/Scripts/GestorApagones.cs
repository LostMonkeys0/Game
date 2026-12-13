// Apagones: de vez en cuando se va la luz de todo el nivel. Durante el apagón los monstruos
// corren más y se oyen gritos. Solo la luz verde de la SALIDA sigue encendida.
using System.Collections;
using UnityEngine;

public class GestorApagones : MonoBehaviour
{
    public static bool Apagado => LuzParpadeante.Energia < 0.5f;

    public float intervaloMin = 40f, intervaloMax = 75f;
    public float duracionMin = 4f, duracionMax = 7f;
    [Tooltip("Mayor que 0: el primer apagón llega a los X segundos (video de avance)")]
    public float primerApagon = -1f;

    IEnumerator Start()
    {
        int nivel = GeneradorNivel.Instancia ? GeneradorNivel.Instancia.Nivel : 1;
        // más abajo: apagones más frecuentes y más largos
        float k = Mathf.Clamp01((nivel - 1) / 6f);
        intervaloMin = Mathf.Lerp(intervaloMin, 20f, k); intervaloMax = Mathf.Lerp(intervaloMax, 40f, k);
        duracionMin = Mathf.Lerp(duracionMin, 7f, k); duracionMax = Mathf.Lerp(duracionMax, 12f, k);

        yield return new WaitForSeconds(primerApagon > 0f ? primerApagon : Random.Range(intervaloMin, intervaloMax));
        while (true)
        {
            yield return Apagon(Random.Range(duracionMin, duracionMax));
            yield return new WaitForSeconds(Random.Range(intervaloMin, intervaloMax));
        }
    }

    public IEnumerator Apagon(float duracion)
    {
        Sonidos.Reproducir2D(Sonidos.Apagon, 0.9f);
        foreach (float e in new[] { 0.3f, 1f, 0.15f, 0.7f, 0.05f, 0.4f, 0f })
        {
            LuzParpadeante.Energia = e;
            yield return new WaitForSeconds(0.07f);
        }
        LuzParpadeante.Energia = 0f;
        yield return new WaitForSeconds(duracion * 0.45f);
        GestorMusica.SustoLejano(true);
        yield return new WaitForSeconds(duracion * 0.55f);

        Sonidos.Reproducir2D(Sonidos.Encendido, 0.8f);
        foreach (float e in new[] { 0.6f, 0f, 0.9f, 0.1f, 1f, 0.3f, 1f })
        {
            LuzParpadeante.Energia = e;
            yield return new WaitForSeconds(0.08f);
        }
        LuzParpadeante.Energia = 1f;
    }
}
