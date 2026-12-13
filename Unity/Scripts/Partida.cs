// Estado de la partida: en qué nivel estás (cuanto más bajas, más difícil) y cómo se pasa de nivel o se muere.
using UnityEngine;
using UnityEngine.SceneManagement;

public static class Partida
{
    /// Nivel actual: 1 = el primer piso bajo el búnker. Cada salida te baja uno más.
    public static int Nivel = 1;
    /// true mientras se graba el video de avance (no se recarga la escena al morir).
    public static bool EnAvance;
    /// true cuando un monstruo te ha atrapado (los demás se quedan quietos).
    public static bool Atrapado;

    public static void SiguienteNivel()
    {
        Nivel++;
        Recargar();
    }

    public static void Recargar()
    {
        Atrapado = false;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// Multiplicador de dificultad: monstruos más rápidos cuanto más bajas.
    public static float Dificultad(int nivel) => Mathf.Min(1f + 0.07f * (nivel - 1), 1.45f);
}
