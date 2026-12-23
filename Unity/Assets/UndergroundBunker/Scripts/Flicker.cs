using UnityEngine;

// Makes a light flicker like a dying bulb.
[RequireComponent(typeof(Light))]
public class Flicker : MonoBehaviour
{
    Light l; float baseI, next; bool off;

    void Start() { l = GetComponent<Light>(); baseI = l.intensity; }

    void Update()
    {
        if (Time.time < next) return;
        off = !off && Random.value < 0.35f;
        l.intensity = off ? baseI * Random.Range(0f, 0.15f) : baseI * Random.Range(0.7f, 1.1f);
        next = Time.time + (off ? Random.Range(0.03f, 0.15f) : Random.Range(0.05f, 1.2f));
    }
}
