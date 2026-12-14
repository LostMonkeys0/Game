using UnityEngine;

// Trigger volume around a ladder: while the player is inside, W/S climbs up/down.
public class LadderZone : MonoBehaviour
{
    void OnTriggerEnter(Collider other) { var p = other.GetComponent<BunkerFPS>(); if (p) p.ladders++; }
    void OnTriggerExit(Collider other)  { var p = other.GetComponent<BunkerFPS>(); if (p) p.ladders = Mathf.Max(0, p.ladders - 1); }
}
