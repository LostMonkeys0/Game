// La escotilla de SALIDA: al entrar, bajas al siguiente nivel.
using System.Collections;
using UnityEngine;

public class SalidaNivel : MonoBehaviour
{
    bool usada;

    void OnTriggerEnter(Collider otro)
    {
        if (usada || Partida.Atrapado) return;
        var rb = otro.attachedRigidbody;
        if (rb == null || rb.GetComponent<MovimientoBrazosVR>() == null) return;
        usada = true;
        StartCoroutine(Bajar());
    }

    IEnumerator Bajar()
    {
        Sonidos.Reproducir2D(Sonidos.Bajada, 0.7f, 0.8f);
        TextoHUD.Mostrar("GOING DOWN...\n<size=40>LEVEL -" + (Partida.Nivel + 1) + "</size>", new Color(0.3f, 1f, 0.4f), 3f);
        LuzParpadeante.Energia = 0f;
        yield return new WaitForSeconds(1.8f);
        Partida.SiguienteNivel();
    }
}
