// En el laberinto hay huecos por los que el jugador cabe y el NavMesh no pasa por unos centímetros: media zona (con las
// llaves) quedaba sin monstruo. Sigue el camino del jugador hasta cada objeto y, donde se sale del NavMesh, pone un enlace.
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEngine;
using UnityEngine.AI;

public static class SaltosMonstruo
{
    const float F = 0.125f;

    public static int Poner(Transform mapa, NavMeshSurface sup)
    {
        var zona = MontarEscenaVR.BuscarHijo(mapa, "Maze_Solid"); var inicio = MontarEscenaVR.BuscarHijo(mapa, "MAZE_RESPAWN");
        var objetos = Object.FindObjectsByType<Recogible>().OrderBy(o => o.name).ToList();
        if (!zona || !inicio || objetos.Count == 0 || !Physics.Raycast(inicio.position + Vector3.up * 0.5f, Vector3.down, out var pie, 3f, 1, QueryTriggerInteraction.Ignore)) return 0;
        // sin las cajas: esas el monstruo las rompe
        var cajas = Object.FindObjectsByType<Rompible>().Select(r => r.gameObject).ToList();
        sup.RemoveData(); foreach (var c in cajas) c.SetActive(false); sup.AddData(); Physics.SyncTransforms();

        var b = zona.GetComponent<Collider>().bounds; float y = pie.point.y;
        // solo lo que está en el laberinto (también hay monedas en el búnker y en las minas)
        objetos = objetos.Where(o => { var p = o.transform.position; return p.x > b.min.x + 0.2f && p.x < b.max.x - 0.2f && p.z > b.min.z + 0.2f && p.z < b.max.z - 0.2f && p.y > y - 1f && p.y < y + 3f; }).ToList();
        int W = Mathf.CeilToInt(b.size.x / F) + 1, H = Mathf.CeilToInt(b.size.z / F) + 1;
        Vector3 P(int c) => new Vector3(b.min.x + c % W * F, y, b.min.z + c / W * F);
        int C(Vector3 p) => Mathf.RoundToInt((p.x - b.min.x) / F) + W * Mathf.RoundToInt((p.z - b.min.z) / F);
        var coste = new int[W * H];      // 0 pared, 1 NavMesh, 30 el jugador cabe, 60 cabe saltando
        for (int c = 0; c < coste.Length; c++)
        {
            var p = P(c);
            bool Cabe(float alto) => !Physics.CheckCapsule(p + Vector3.up * (alto + 0.3f), p + Vector3.up * (alto + 0.6f), 0.28f, 1, QueryTriggerInteraction.Ignore);
            if (NavMesh.SamplePosition(p, out var h, 0.9f, NavMesh.AllAreas) && new Vector2(h.position.x - p.x, h.position.z - p.z).magnitude < 0.1f) coste[c] = 1;
            else if (Physics.Raycast(p + Vector3.up * 1.2f, Vector3.down, 1.6f, 1, QueryTriggerInteraction.Ignore)) coste[c] = Cabe(0.05f) ? 30 : Cabe(0.8f) ? 60 : 0;
        }

        int n = 0, ini = C(inicio.position); var camino = new NavMeshPath();
        foreach (var o in objetos)
        {
            if (!NavMesh.SamplePosition(pie.point, out var ha, 1f, NavMesh.AllAreas)) break;
            var suelo = new Vector3(o.transform.position.x, y, o.transform.position.z);
            if (NavMesh.SamplePosition(suelo, out var hb, 0.8f, NavMesh.AllAreas) && NavMesh.CalculatePath(ha.position, hb.position, NavMesh.AllAreas, camino) && camino.status == NavMeshPathStatus.PathComplete) continue;

            int fin = C(suelo); var d = new int[W * H]; System.Array.Fill(d, int.MaxValue); var de = new int[W * H];
            var cola = new SortedSet<(int, int)> { (0, ini) }; d[ini] = 0;
            while (cola.Count > 0)
            {
                var m = cola.Min; cola.Remove(m); int c = m.Item2; if (c == fin) break;
                foreach (int v in new[] { c + 1, c - 1, c + W, c - W })
                    if (v >= 0 && v < coste.Length && coste[v] > 0 && d[c] + coste[v] < d[v]) { cola.Remove((d[v], v)); d[v] = d[c] + coste[v]; de[v] = c; cola.Add((d[v], v)); }
            }
            if (d[fin] == int.MaxValue) { Debug.LogWarning("GORILA: no se llega a " + o.name); continue; }
            var ruta = new List<int>(); for (int c = fin; c != ini; c = de[c]) ruta.Add(c); ruta.Reverse();
            for (int i = 1; i < ruta.Count; i++)
            {
                if (coste[ruta[i]] == 1) continue;
                int j = i; while (j < ruta.Count && coste[ruta[j]] > 1) j++;
                if (j < ruta.Count && Enlazar(mapa, P(ruta[i - 1]), P(ruta[j]), n)) n++;
                i = j;
            }
        }
        foreach (var c in cajas) c.SetActive(true);
        AbrirCajas(cajas, objetos, coste, W, ini, P, C);
        Physics.SyncTransforms();
        return n;
    }

    /// Cajas que tapan el único camino: no cortan el NavMesh, así el monstruo va hacia ellas, se atasca y las rompe.
    static int AbrirCajas(List<GameObject> cajas, List<Recogible> objetos, int[] coste, int W, int ini, System.Func<int, Vector3> P, System.Func<Vector3, int> C)
    {
        var dueno = new int[coste.Length]; var con = (int[])coste.Clone();
        for (int k = 0; k < cajas.Count; k++)
        {
            var z = cajas[k].GetComponent<Rompible>().Caja; z.Expand(new Vector3(0.9f, 1f, 0.9f));
            for (int c = 0; c < coste.Length; c++)
            { var p = P(c); if (p.x > z.min.x && p.x < z.max.x && p.z > z.min.z && p.z < z.max.z && z.min.y < p.y + 1f && z.max.y > p.y) { dueno[c] = k + 1; if (con[c] > 0) con[c] += 20; } }
        }
        var d = new int[coste.Length]; System.Array.Fill(d, int.MaxValue); var de = new int[coste.Length]; d[ini] = 0;
        var cola = new SortedSet<(int, int)> { (0, ini) };
        while (cola.Count > 0)
        {
            var m = cola.Min; cola.Remove(m); int c = m.Item2;
            foreach (int v in new[] { c + 1, c - 1, c + W, c - W })
                if (v >= 0 && v < con.Length && con[v] > 0 && d[c] + con[v] < d[v]) { cola.Remove((d[v], v)); d[v] = d[c] + con[v]; de[v] = c; cola.Add((d[v], v)); }
        }
        var abiertas = new HashSet<int>();
        foreach (var o in objetos)
        {
            int fin = C(o.transform.position); if (d[fin] == int.MaxValue) continue;
            for (int c = fin; c != ini; c = de[c]) if (dueno[c] > 0) abiertas.Add(dueno[c] - 1);
        }
        foreach (int k in abiertas) { cajas[k].GetComponent<NavMeshObstacle>().carving = false; Debug.Log("GORILA caja en el único camino: " + cajas[k].name + " " + cajas[k].transform.position.ToString("F1")); }
        return abiertas.Count;
    }

    static bool Enlazar(Transform mapa, Vector3 a, Vector3 c, int n)
    {
        if (!NavMesh.SamplePosition(a, out var ha, 0.9f, NavMesh.AllAreas) || !NavMesh.SamplePosition(c, out var hc, 0.9f, NavMesh.AllAreas)) return false;
        a = ha.position; c = hc.position;
        if (Vector3.Distance(a, c) > 3f) { Debug.LogWarning("GORILA: hueco demasiado largo " + a.ToString("F1") + " -> " + c.ToString("F1")); return false; }
        // un poco hacia dentro de cada lado, para que el enlace agarre bien
        Vector3 dir = (c - a).normalized * 0.15f;
        if (NavMesh.SamplePosition(a - dir, out ha, 0.1f, NavMesh.AllAreas)) a = ha.position;
        if (NavMesh.SamplePosition(c + dir, out hc, 0.1f, NavMesh.AllAreas)) c = hc.position;
        var go = new GameObject("Paso_monstruo_" + n); go.transform.position = (a + c) / 2f;
        go.transform.SetParent(mapa, true);
        var e = go.AddComponent<NavMeshLink>();
        e.startPoint = go.transform.InverseTransformPoint(a); e.endPoint = go.transform.InverseTransformPoint(c); e.bidirectional = true; e.width = 0f; e.UpdateLink();
        Debug.Log("GORILA paso: " + a.ToString("F2") + " <-> " + c.ToString("F2"));
        return true;
    }
}
