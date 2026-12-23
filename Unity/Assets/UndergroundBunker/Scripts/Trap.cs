using UnityEngine;

// Laser beam / spike strip: touching it sends the player back to the maze start.
public class Trap : MonoBehaviour
{
    public Vector3 respawn;

    void OnTriggerEnter(Collider other)
    {
        var p = other.GetComponent<BunkerFPS>();
        if (p == null) return;
        p.Teleport(respawn);
        var parts = name.Split('_');
        MazeHUD.Hit(parts.Length > 1 ? parts[1] : "trap");
    }
}
