// Ruidos que hace el jugador (golpes de las manos al moverse). Los monstruos los oyen,
// pero solo si el sonido llega por los pasillos: la distancia se mide por el camino, no a través de las paredes.
using UnityEngine;

public static class Ruido
{
    public static event System.Action<Vector3, float> AlEmitir;

    /// radio: hasta cuántos metros de pasillo se oye.
    public static void Emitir(Vector3 posicion, float radio) => AlEmitir?.Invoke(posicion, radio);
}
