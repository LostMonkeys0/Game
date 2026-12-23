// El mapa del paquete viene pegado en bloques grandes (Maze_Solid, Mines_Solid...). Esto saca de ellos las cajas,
// barriles, conos y TNT y hace de cada uno un objeto aparte que el monstruo puede romper (Rompible.cs).
// Las paredes, columnas y rocas no se tocan. Lo llama MontarBunker antes de hornear el NavMesh.
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;
using UnityEngine.AI;

public static class SepararRompibles
{
    static readonly HashSet<string> SUELTOS = new HashSet<string> { "Crate_Wood", "Crate_Wood_Frame", "Barrel_Blue", "Cone_Orange", "TNT_Red" };

    static bool Suelto(string m) => SUELTOS.Contains(m) || m.StartsWith("Pic_spr_barrel_") || m.StartsWith("Pic_spr_crate_");

    internal class Pieza { public MeshRenderer r; public Bounds b; public HashSet<string> mats = new HashSet<string>(); public List<(int sub, int tri)> tris = new List<(int, int)>(); }

    static string Limpio(Material m) => m == null ? "" : m.name.Replace(" (Instance)", "");

    static bool EsRompible(Pieza p)
    {
        Vector3 s = p.b.size; float ancho = Mathf.Max(s.x, s.z), estrecho = Mathf.Min(s.x, s.z);
        if (p.mats.All(Suelto)) return ancho < 1.3f && s.y < 2.2f;
        // barriles y bidones de metal del laberinto
        return p.mats.Count == 1 && (p.mats.Contains("Iron_Dark") || p.mats.Contains("Pipe_Rust"))
            && s.y > 1f && s.y < 1.35f && estrecho > 0.65f && ancho < 1.45f;
    }

    public static int Separar(GameObject mapa, string rutaMallas)
    {
        var solidas = new List<Pieza>(); var adornos = new List<Pieza>(); var fijas = new List<Pieza>();
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>())
        {
            if (ContenidoLaberinto.EsSuelto(r.name) || r.name.StartsWith("Brillo_")) continue;
            var piezas = Piezas(r);
            if (r.GetComponent<MeshCollider>()) foreach (var p in piezas) (EsRompible(p) ? solidas : fijas).Add(p); else adornos.AddRange(piezas);
        }

        // las piezas que se tocan son el mismo objeto (la caja y su marco, o una pila)
        var grupos = new List<List<Pieza>>(); var usadas = new bool[solidas.Count];
        for (int i = 0; i < solidas.Count; i++)
        {
            if (usadas[i]) continue;
            var g = new List<Pieza>(); var cola = new Queue<int>(); cola.Enqueue(i); usadas[i] = true;
            while (cola.Count > 0)
            {
                var a = solidas[cola.Dequeue()]; g.Add(a);
                var caja = a.b; caja.Expand(0.06f);
                for (int j = 0; j < solidas.Count; j++)
                    if (!usadas[j] && caja.Intersects(solidas[j].b)) { usadas[j] = true; cola.Enqueue(j); }
            }
            grupos.Add(g);
        }

        AssetDatabase.DeleteAsset(rutaMallas);
        var almacen = ScriptableObject.CreateInstance<MallasRompibles>();
        AssetDatabase.CreateAsset(almacen, rutaMallas);
        var raiz = new GameObject("Rompibles"); raiz.transform.SetParent(mapa.transform, false);
        raiz.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        var quitar = new Dictionary<MeshRenderer, HashSet<(int, int)>>();
        int n = 0;
        foreach (var g in grupos)
        {
            var b = g[0].b; foreach (var p in g) b.Encapsulate(p.b);
            if (Mathf.Max(b.size.x, b.size.z) > 3.2f || b.size.y < 0.25f || Mathf.Max(b.size.x, b.size.z) < 0.35f) continue;      // una fila enorme: se queda como está
            // lo que tiene encima o pegado (tapas, huesos, bustos) se rompe con él: que no se quede flotando
            for (bool mas = true; mas;)
            {
                mas = false;
                for (int f = fijas.Count - 1; f >= 0; f--)
                {
                    var c = fijas[f].b;
                    if (c.min.x < b.min.x - 0.06f || c.max.x > b.max.x + 0.06f || c.min.z < b.min.z - 0.06f || c.max.z > b.max.z + 0.06f) continue;
                    if (c.min.y < b.min.y + 0.1f || c.min.y > b.max.y + 0.05f || c.size.y > 1.3f) continue;
                    g.Add(fijas[f]); b.Encapsulate(c); fijas.RemoveAt(f); mas = true;
                }
            }
            var dentro = b; dentro.Expand(0.1f);
            g.AddRange(adornos.Where(a => dentro.Contains(a.b.min) && dentro.Contains(a.b.max)));   // pegatinas y bandas

            var go = new GameObject("Rompible_" + n++ + "_" + g[0].mats.First());
            go.transform.SetParent(raiz.transform, true); go.transform.position = b.center;
            var malla = Juntar(g, b.center, out var mats); malla.name = go.name;
            AssetDatabase.AddObjectToAsset(malla, almacen);
            go.AddComponent<MeshFilter>().sharedMesh = malla;
            go.AddComponent<MeshRenderer>().sharedMaterials = mats;
            var col = go.AddComponent<MeshCollider>(); col.sharedMesh = malla; col.convex = true;
            var obs = go.AddComponent<NavMeshObstacle>();
            obs.shape = NavMeshObstacleShape.Box; obs.center = Vector3.zero; obs.size = b.size;
            obs.carving = true; obs.carveOnlyStationary = true; obs.carvingTimeToStationary = 0.2f;
            go.AddComponent<NavMeshModifier>().ignoreFromBuild = true;                  // el suelo de debajo sí se puede pisar cuando se rompe
            go.AddComponent<Rompible>().tamano = b.size;
            foreach (var p in g)
            {
                if (!quitar.TryGetValue(p.r, out var q)) quitar[p.r] = q = new HashSet<(int, int)>();
                foreach (var t in p.tris) q.Add(t);
            }
        }

        Quitar(quitar);
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA rompibles: " + n + " objetos (" + string.Join(", ", raiz.GetComponentsInChildren<Rompible>()
            .GroupBy(x => x.name.Substring(x.name.IndexOf('_', 9) + 1)).Select(x => x.Count() + " " + x.Key)) + ")");
        return n;
    }

    /// Los bloques grandes, sin las piezas que se han sacado.
    internal static void Quitar(Dictionary<MeshRenderer, HashSet<(int, int)>> quitar)
    {
        foreach (var (r, q) in quitar.Select(k => (k.Key, k.Value)))
        {
            var mf = r.GetComponent<MeshFilter>();
            var m = Object.Instantiate(mf.sharedMesh); m.name = mf.sharedMesh.name + "_sin_rompibles";
            for (int s = 0; s < m.subMeshCount; s++)
            {
                var t = m.GetTriangles(s); var queda = new List<int>(t.Length);
                for (int i = 0; i < t.Length; i += 3) if (!q.Contains((s, i))) { queda.Add(t[i]); queda.Add(t[i + 1]); queda.Add(t[i + 2]); }
                m.SetTriangles(queda, s, false);
            }
            mf.sharedMesh = m;          // no se guarda: TrocearMapa la parte después en trozos
            var mc = r.GetComponent<MeshCollider>(); if (mc) mc.sharedMesh = m;
        }
    }

    // trozos conectados de una malla (uniendo vértices que están en el mismo sitio)
    internal static List<Pieza> Piezas(MeshRenderer r)
    {
        var m = r.GetComponent<MeshFilter>().sharedMesh; var v = m.vertices; var mats = r.sharedMaterials;
        var id = new Dictionary<Vector3Int, int>(); var de = new int[v.Length]; var padre = new List<int>();
        for (int i = 0; i < v.Length; i++)
        {
            var k = Vector3Int.RoundToInt(v[i] * 1000f);
            if (!id.TryGetValue(k, out int x)) { x = padre.Count; padre.Add(x); id[k] = x; }
            de[i] = x;
        }
        int Raiz(int x) { while (padre[x] != x) { padre[x] = padre[padre[x]]; x = padre[x]; } return x; }
        var subs = Enumerable.Range(0, m.subMeshCount).Select(s => m.GetTriangles(s)).ToArray();
        foreach (var t in subs)
            for (int i = 0; i < t.Length; i += 3) { padre[Raiz(de[t[i + 1]])] = Raiz(de[t[i]]); padre[Raiz(de[t[i + 2]])] = Raiz(de[t[i]]); }
        var res = new Dictionary<int, Pieza>(); var mundo = r.transform.localToWorldMatrix;
        for (int s = 0; s < subs.Length; s++)
            for (int i = 0; i < subs[s].Length; i += 3)
            {
                int q = Raiz(de[subs[s][i]]);
                if (!res.TryGetValue(q, out var p)) res[q] = p = new Pieza { r = r, b = new Bounds(mundo.MultiplyPoint3x4(v[subs[s][i]]), Vector3.zero) };
                for (int j = 0; j < 3; j++) p.b.Encapsulate(mundo.MultiplyPoint3x4(v[subs[s][i + j]]));
                p.mats.Add(Limpio(mats[Mathf.Min(s, mats.Length - 1)])); p.tris.Add((s, i));
            }
        return res.Values.ToList();
    }

    internal static Mesh Juntar(List<Pieza> g, Vector3 centro, out Material[] mats)
    {
        var ver = new List<Vector3>(); var nor = new List<Vector3>(); var tan = new List<Vector4>(); var uv = new List<Vector2>();
        var porMat = new Dictionary<Material, List<int>>();
        foreach (var dem in g.GroupBy(p => p.r))
        {
            var r = dem.Key; var m = r.GetComponent<MeshFilter>().sharedMesh; var mundo = r.transform.localToWorldMatrix;
            var v = m.vertices; var nn = m.normals; var tt = m.tangents; var uu = m.uv; var sm = r.sharedMaterials;
            var subs = Enumerable.Range(0, m.subMeshCount).Select(s => m.GetTriangles(s)).ToArray();
            bool espejo = mundo.determinant < 0f; var nuevo = new Dictionary<int, int>();
            int Pasar(int i)
            {
                if (nuevo.TryGetValue(i, out int k)) return k;
                k = nuevo[i] = ver.Count;
                ver.Add(mundo.MultiplyPoint3x4(v[i]) - centro);
                nor.Add(nn.Length > 0 ? mundo.MultiplyVector(nn[i]).normalized : Vector3.up);
                Vector4 t = tt.Length > 0 ? tt[i] : new Vector4(1, 0, 0, 1); Vector3 t3 = mundo.MultiplyVector(t).normalized;
                tan.Add(new Vector4(t3.x, t3.y, t3.z, espejo ? -t.w : t.w));
                uv.Add(uu.Length > 0 ? uu[i] : Vector2.zero);
                return k;
            }
            foreach (var p in dem)
                foreach (var (s, i) in p.tris)
                {
                    var mat = sm[Mathf.Min(s, sm.Length - 1)];
                    if (!porMat.TryGetValue(mat, out var l)) porMat[mat] = l = new List<int>();
                    int a = Pasar(subs[s][i]), b = Pasar(subs[s][i + 1]), c = Pasar(subs[s][i + 2]);
                    l.Add(a); l.Add(espejo ? c : b); l.Add(espejo ? b : c);
                }
        }
        var malla = new Mesh(); if (ver.Count > 65000) malla.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32; malla.SetVertices(ver); malla.SetNormals(nor); malla.SetTangents(tan); malla.SetUVs(0, uv);
        mats = porMat.Keys.ToArray(); malla.subMeshCount = mats.Length;
        for (int s = 0; s < mats.Length; s++) malla.SetTriangles(porMat[mats[s]], s);
        malla.RecalculateBounds();
        return malla;
    }
}
