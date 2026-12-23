// La lava de las minas: si caes dentro, te quemas y el nivel vuelve a empezar. Lo coloca MontarBunker.
using System.Collections;
using UnityEngine;

public class Lava : MonoBehaviour
{
    bool usada;

    void OnTriggerEnter(Collider otro)
    {
        if (usada || Partida.Atrapado) return;
        var rb = otro.attachedRigidbody;
        var mov = rb ? rb.GetComponent<MovimientoBrazosVR>() : null;
        if (mov == null) return;
        usada = true;
        Partida.Atrapado = true;
        mov.enabled = false; rb.isKinematic = true;
        StartCoroutine(Quemar());
    }

    IEnumerator Quemar()
    {
        Sonidos.Reproducir2D(Sonidos.Susto, 0.8f, 0.8f);
        TextoHUD.Mostrar("YOU BURNED", new Color(1f, 0.4f, 0.1f), 2f);
        yield return new WaitForSeconds(1.2f);
        Partida.PantallaNegra();
        Sonidos.CortarTodo();
        yield return new WaitForSeconds(1.5f);
        Partida.Recargar();
    }
}
