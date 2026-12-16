// El paquete del mapa trae llaves, monedas y trampas con scripts que solo sirven para su propio jugador.
// Aquí se cambian por los del juego (Recogible y Trampa). Lo llama MontarBunker antes de separar y trocear.
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEngine;

public static class ContenidoLaberinto
{
    public static bool EsSuelto(string n) => n.StartsWith("PICKUP_") || n.StartsWith("TRAP_");

    public static void Adaptar(GameObject mapa, string rutaMallas)
    {
        foreach (var t in mapa.GetComponentsInChildren<Transform>(true))
            foreach (var n in new[] { "Pickup", "Trap", "Flicker" }) { var c = t.GetComponent(n); if (c) Object.DestroyImmediate(c); }

        var inicio = MontarEscenaVR.BuscarHijo(mapa.transform, "MAZE_RESPAWN");
        var objetos = new List<Recogible>(); int trampas = 0;
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>().Where(x => EsSuelto(x.name)))
        {
            var p = r.name.Split('_'); r.gameObject.layer = 2;
            r.gameObject.AddComponent<NavMeshModifier>().ignoreFromBuild = true;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            if (p[0] == "PICKUP")
            {
                foreach (var c in r.GetComponents<Collider>()) Object.DestroyImmediate(c);      // Recogible mira la distancia
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
                var o = r.gameObject.AddComponent<Recogible>(); o.tipo = p[1]; objetos.Add(o);
            }
            else if (inicio)
            {
                GameObjectUtility.SetStaticEditorFlags(r.gameObject, StaticEditorFlags.OccludeeStatic);
                var o = r.gameObject.AddComponent<Trampa>(); o.vuelta = inicio.position; o.nombre = p[1].ToUpper(); trampas++;
            }
        }
        int colgados = LibrarSaltos(mapa);
        int brillos = Brillos(mapa, objetos, rutaMallas);
        Debug.Log("GORILA laberinto: " + string.Join(", ", objetos.GroupBy(o => o.tipo).Select(g => g.Count() + " " + g.Key)) + "; " + trampas + " trampas; " + brillos + " brillos en el suelo; " + colgados + " piezas colgadas sobre trampas sin colisión");
    }

    /// Encima de algunas trampas cuelga una jaula: al saltar te dabas con la cabeza. Se sigue viendo, pero no choca.
    static int LibrarSaltos(GameObject mapa)
    {
        Physics.SyncTransforms();
        var trampas = mapa.GetComponentsInChildren<Trampa>().Select(t => t.GetComponent<Collider>().bounds).ToList();
        var r = MontarEscenaVR.BuscarHijo(mapa.transform, "Maze_Solid")?.GetComponent<MeshRenderer>();
        if (!r || trampas.Count == 0) return 0;
        float suelo = trampas.Min(b => b.min.y);
        var g = SepararRompibles.Piezas(r).Where(p => p.b.min.y > suelo + 1.3f && p.b.max.y < suelo + 4f && Mathf.Max(p.b.size.x, p.b.size.z) < 1.4f
            && trampas.Any(t => { var z = t; z.Expand(new Vector3(4f, 10f, 4f)); return z.Contains(p.b.center); })).ToList();
        if (g.Count == 0) return 0;
        var m = SepararRompibles.Juntar(g, Vector3.zero, out var mats); m.name = "Colgados";
        var go = new GameObject("Colgados_NoCollide"); go.transform.SetParent(mapa.transform, true);
        go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
        go.AddComponent<MeshFilter>().sharedMesh = m; go.AddComponent<MeshRenderer>().sharedMaterials = mats;
        SepararRompibles.Quitar(new Dictionary<MeshRenderer, HashSet<(int, int)>> { [r] = new HashSet<(int, int)>(g.SelectMany(p => p.tris)) });
        return g.Count;
    }

    /// El brillo del suelo viene pegado al mapa: cada objeto se queda con el suyo para que desaparezca al cogerlo.
    static int Brillos(GameObject mapa, List<Recogible> objetos, string ruta)
    {
        AssetDatabase.DeleteAsset(ruta);
        if (objetos.Count == 0) return 0;
        var almacen = ScriptableObject.CreateInstance<MallasRompibles>();
        AssetDatabase.CreateAsset(almacen, ruta);
        int n = 0;
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>().Where(x => x.name.EndsWith("_NoCollide")).ToList())
        {
            var mats = r.sharedMaterials;
            if (!mats.Any(m => m && m.name.EndsWith("_FloorGlow"))) continue;
            var mf = r.GetComponent<MeshFilter>(); var malla = Object.Instantiate(mf.sharedMesh); malla.name = mf.sharedMesh.name;
            var v = malla.vertices; var nn = malla.normals; var mundo = r.transform.localToWorldMatrix;
            for (int s = 0; s < malla.subMeshCount && s < mats.Length; s++)
            {
                if (!mats[s] || !mats[s].name.EndsWith("_FloorGlow")) continue;
                var t = malla.GetTriangles(s); var queda = new List<int>(); var por = new Dictionary<Recogible, List<int>>();
                for (int i = 0; i < t.Length; i += 3)
                {
                    Vector3 c = mundo.MultiplyPoint3x4((v[t[i]] + v[t[i + 1]] + v[t[i + 2]]) / 3f);
                    float D(Recogible o) => new Vector2(o.transform.position.x - c.x, o.transform.position.z - c.z).magnitude;
                    var cerca = objetos.OrderBy(D).First();
                    if (D(cerca) > 1f) { queda.Add(t[i]); queda.Add(t[i + 1]); queda.Add(t[i + 2]); continue; }
                    if (!por.TryGetValue(cerca, out var l)) por[cerca] = l = new List<int>();
                    l.Add(t[i]); l.Add(t[i + 1]); l.Add(t[i + 2]);
                }
                malla.SetTriangles(queda, s, false);
                foreach (var (o, l) in por.Select(k => (k.Key, k.Value)))
                {
                    var m = new Mesh { name = "Brillo_" + o.name };
                    m.SetVertices(l.Select(i => v[i]).ToList()); if (nn.Length > 0) m.SetNormals(l.Select(i => nn[i]).ToList());
                    m.SetTriangles(Enumerable.Range(0, l.Count).ToArray(), 0); MeshUtility.Optimize(m); m.RecalculateBounds();
                    AssetDatabase.AddObjectToAsset(m, almacen);
                    var padre = o.brillo;
                    var go = new GameObject(m.name); go.transform.SetParent(r.transform, false); go.transform.SetParent(padre ? padre.transform : mapa.transform, true);
                    go.AddComponent<MeshFilter>().sharedMesh = m;
                    var nr = go.AddComponent<MeshRenderer>(); nr.sharedMaterial = mats[s]; nr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    if (!padre) { o.brillo = go; n++; }
                }
            }
            mf.sharedMesh = malla;
        }
        AssetDatabase.SaveAssets();
        return n;
    }
}
