// El mapa viene en bloques enormes (las minas son una sola pieza de medio millón de triángulos). Aquí se parte en
// trozos de 12 m: solo se dibuja lo que se ve y cada trozo recibe sus propias luces (en las Quest, 8 por objeto).
// La colisión se queda en una sola malla por zona, solo con posiciones.
// Las mallas se guardan en varios archivos de unos 15 MB (GitHub no admite archivos de más de 100 MB).
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

public static class TrocearMapa
{
    const float LADO = 12f;

    public static void Trocear(GameObject mapa, string ruta)
    {
        string carpeta = ruta.Substring(0, ruta.Length - ".asset".Length);
        AssetDatabase.DeleteAsset(ruta); AssetDatabase.DeleteAsset(carpeta);
        int barra = carpeta.LastIndexOf('/'); AssetDatabase.CreateFolder(carpeta.Substring(0, barra), carpeta.Substring(barra + 1));
        MallasRompibles almacen = null; int archivos = 0; long enArchivo = 0;
        void Guardar(Mesh x)
        {
            if (!almacen || enArchivo > 150000)
            {
                almacen = ScriptableObject.CreateInstance<MallasRompibles>();
                AssetDatabase.CreateAsset(almacen, carpeta + "/Trozos_" + (archivos++).ToString("D2") + ".asset"); enArchivo = 0;
            }
            AssetDatabase.AddObjectToAsset(x, almacen); enArchivo += x.vertexCount;
        }
        int trozos = 0, zonas = 0; long tris = 0;
        foreach (var r in mapa.GetComponentsInChildren<MeshRenderer>())
        {
            if (!r.name.EndsWith("_Solid") && !r.name.EndsWith("_NoCollide")) continue;
            var mf = r.GetComponent<MeshFilter>(); var m = mf.sharedMesh; var mats = r.sharedMaterials;
            var v = m.vertices; var nn = m.normals; var tt = m.tangents; var uu = m.uv;
            bool tangentes = tt.Length > 0 && mats.Any(x => x && x.HasProperty("_BumpMap") && x.GetTexture("_BumpMap"));
            var mundo = r.transform.localToWorldMatrix;
            var subs = Enumerable.Range(0, m.subMeshCount).Select(s => m.GetTriangles(s)).ToArray();

            // celda -> material -> vértices
            var celdas = new Dictionary<Vector2Int, Dictionary<int, List<int>>>();
            for (int s = 0; s < subs.Length; s++)
                for (int i = 0; i < subs[s].Length; i += 3)
                {
                    Vector3 c = mundo.MultiplyPoint3x4((v[subs[s][i]] + v[subs[s][i + 1]] + v[subs[s][i + 2]]) / 3f);
                    var k = new Vector2Int(Mathf.FloorToInt(c.x / LADO), Mathf.FloorToInt(c.z / LADO));
                    if (!celdas.TryGetValue(k, out var porMat)) celdas[k] = porMat = new Dictionary<int, List<int>>();
                    int q = Mathf.Min(s, mats.Length - 1);
                    if (!porMat.TryGetValue(q, out var l)) porMat[q] = l = new List<int>();
                    l.Add(subs[s][i]); l.Add(subs[s][i + 1]); l.Add(subs[s][i + 2]); tris++;
                }
            foreach (var par in celdas)
            {
                var id = new Dictionary<int, int>(); var orden = new List<int>(); var listas = new List<int[]>();
                foreach (var l in par.Value.Values)
                    listas.Add(l.Select(i => { if (!id.TryGetValue(i, out int x)) { id[i] = x = orden.Count; orden.Add(i); } return x; }).ToArray());
                var t = new Mesh { name = r.name + "_" + par.Key.x + "_" + par.Key.y };
                if (orden.Count > 65000) t.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
                t.SetVertices(orden.Select(i => v[i]).ToList());
                if (nn.Length > 0) t.SetNormals(orden.Select(i => nn[i]).ToList());
                if (tangentes) t.SetTangents(orden.Select(i => tt[i]).ToList());
                if (uu.Length > 0) t.SetUVs(0, orden.Select(i => uu[i]).ToList());
                t.subMeshCount = listas.Count;
                for (int s = 0; s < listas.Count; s++) t.SetTriangles(listas[s], s);
                MeshUtility.Optimize(t); t.RecalculateBounds();
                Guardar(t);
                var go = new GameObject(t.name); go.transform.SetParent(r.transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = t;
                var nr = go.AddComponent<MeshRenderer>(); nr.sharedMaterials = par.Value.Keys.Select(q => mats[q]).ToArray();
                // las lámparas y los carteles no tapan lo que hay detrás; las paredes sí
                var f = StaticEditorFlags.OccludeeStatic; if (r.name.EndsWith("_Solid")) f |= StaticEditorFlags.OccluderStatic;
                GameObjectUtility.SetStaticEditorFlags(go, f);
                trozos++;
            }

            var mc = r.GetComponent<MeshCollider>();
            if (mc)
            {
                var id = new Dictionary<Vector3, int>(); var pos = new List<Vector3>(); var ind = new List<int>();
                foreach (var s in subs) foreach (int i in s)
                { if (!id.TryGetValue(v[i], out int x)) { id[v[i]] = x = pos.Count; pos.Add(v[i]); } ind.Add(x); }
                var col = new Mesh { name = r.name + "_Colision", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                col.SetVertices(pos); col.SetTriangles(ind, 0); col.RecalculateBounds();
                Guardar(col);
                mc.sharedMesh = col;
            }
            GameObjectUtility.SetStaticEditorFlags(r.gameObject, 0);
            Object.DestroyImmediate(r); Object.DestroyImmediate(mf);
            if (!AssetDatabase.Contains(m)) Object.DestroyImmediate(m);     // si no, se guarda entera dentro de la escena
            zonas++;
        }
        AssetDatabase.SaveAssets();
        Physics.SyncTransforms();
        Debug.Log("GORILA trozos: " + trozos + " de " + zonas + " zonas, " + tris + " triángulos, en " + archivos + " archivos");
    }
}
