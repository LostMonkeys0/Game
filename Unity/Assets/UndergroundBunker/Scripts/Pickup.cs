using UnityEngine;

// Collectable in the maze (key, coin, battery, medkit): spins, bobs, and is picked up when the player walks into it.
public class Pickup : MonoBehaviour
{
    public string kind = "Item";
    Vector3 start; float phase;

    void Start()
    {
        start = transform.position; phase = Random.value * 6.28f;
        var p = name.Split('_'); if (p.Length > 1) kind = p[1];      // PICKUP_<kind>_<n>
    }

    void Update()
    {
        transform.Rotate(0, 90 * Time.deltaTime, 0, Space.World);
        transform.position = start + Vector3.up * Mathf.Sin(Time.time * 2 + phase) * 0.08f;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.GetComponent<BunkerFPS>() == null) return;
        MazeHUD.Add(kind);
        Destroy(gameObject);
    }
}
