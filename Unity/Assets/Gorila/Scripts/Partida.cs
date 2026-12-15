// Estado de la partida: en qué nivel estás (cuanto más bajas, más difícil) y cómo se pasa de nivel o se muere.
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Partida
{
    /// Nivel actual: 0 = la primera vez en el búnker. Cada salida te baja uno más (más oscuro, más difícil).
    public static int Nivel = 0;
    /// Se ve al empezar. Cuando deje de ser un prototipo, déjalo vacío.
    public const string ETIQUETA = "PROTOTYPE 0.1";
    public const string VERSION = "0.1.0";
    public const string ESCENA_BUNKER = "EscenaBunker";
    /// true cuando un monstruo te ha atrapado (los demás se quedan quietos).
    public static bool Atrapado;

    public static void SiguienteNivel()
    {
        Nivel++;
        Atrapado = false;
        SceneManager.LoadScene(ESCENA_BUNKER);     // otra vez el búnker, más oscuro y más difícil
    }

    public static void Recargar()
    {
        Atrapado = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// Corte a negro: la cámara deja de ver nada.
    public static void PantallaNegra()
    {
        var cam = Camera.main;
        if (cam == null) return;
        cam.cullingMask = 0;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
    }

    /// Multiplicador de dificultad: monstruos más rápidos cuanto más bajas.
    public static float Dificultad(int nivel) => Mathf.Min(1f + 0.07f * (nivel - 1), 1.45f);
}
