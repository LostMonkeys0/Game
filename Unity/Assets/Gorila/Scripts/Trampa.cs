// Láser o pinchos del laberinto: quitan un cuarto de vida. Si te quedas sin vida, vuelves al principio del
// laberinto con la barra llena. Se saltan corriendo.
using UnityEngine;

public class Trampa : MonoBehaviour
{
    public Vector3 vuelta;
    public string nombre = "LASER";
    static float ultima = -10f;

    void OnTriggerEnter(Collider otro) { Tocar(otro); }
    void OnTriggerStay(Collider otro) { Tocar(otro); }       // si te quedas encima, sigue haciendo daño

    void Tocar(Collider otro)
    {
        if (Partida.Atrapado || Mathf.Abs(Time.time - ultima) < 1f) return;
        var mov = otro.attachedRigidbody ? otro.attachedRigidbody.GetComponent<MovimientoBrazosVR>() : null;
        if (mov == null) return;
        ultima = Time.time;
        Sonidos.Reproducir2D(nombre == "LASER" ? Sonidos.Chispa : Sonidos.Golpe, 0.9f);
        if (!Vida.Quitar(Vida.TRAMPA))
        {
            TextoHUD.Destello(new Color(0.8f, 0f, 0f, 0.35f), 0.6f);
            return;
        }
        Vida.Curar(Vida.MAXIMA);
        TextoHUD.Mostrar("<size=60>YOU RAN OUT OF HEALTH</size>\n<size=40>BACK TO THE MAZE START</size>", new Color(1f, 0.25f, 0.2f), 2f);
        TextoHUD.Destello(new Color(0.8f, 0f, 0f, 0.55f), 1.2f);
#if LOSTMONKEYS_PC || UNITY_EDITOR
        if (ControlesPC.Inst) { ControlesPC.Inst.Teletransportar(vuelta + Vector3.up * 0.1f); return; }
#endif
        mov.Recolocar(vuelta + Vector3.up * 0.1f);
    }
}
