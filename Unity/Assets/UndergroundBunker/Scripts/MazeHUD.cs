using System.Collections.Generic;
using UnityEngine;

// Counts what the player picked up (coins x / total) and shows a red flash when a trap catches them.
public class MazeHUD : MonoBehaviour
{
    static readonly Dictionary<string, int> got = new Dictionary<string, int>();
    static float hitTime = -10; static string hitBy = "";
    static int totalCoins;

    void Awake()
    {
        got.Clear(); hitTime = -10; totalCoins = 0;
        foreach (var t in FindObjectsOfType<Transform>())       // coins are hidden all over the map
            if (t.name.StartsWith("PICKUP_Coin")) totalCoins++;
    }

    public static void Add(string kind) { got.TryGetValue(kind, out int n); got[kind] = n + 1; }
    public static void Hit(string by) { hitTime = Time.time; hitBy = by; }
    static int N(string k) { got.TryGetValue(k, out int n); return n; }

    void OnGUI()
    {
        var st = new GUIStyle(GUI.skin.label) { fontSize = 18, fontStyle = FontStyle.Bold };
        st.normal.textColor = Color.white;
        GUI.Label(new Rect(16, 12, 600, 30), $"Coins {N("Coin")}/{totalCoins}   Batteries {N("Battery")}   Medkits {N("Medkit")}", st);
        float t = Time.time - hitTime;
        if (t < 1.5f)
        {
            GUI.color = new Color(0.8f, 0, 0, 0.55f * (1 - t / 1.5f));
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = Color.white;
            var big = new GUIStyle(st) { fontSize = 34, alignment = TextAnchor.MiddleCenter };
            GUI.Label(new Rect(0, Screen.height / 2 - 40, Screen.width, 80), $"Caught by the {hitBy.ToLower()}! Back to the start.", big);
        }
    }
}
