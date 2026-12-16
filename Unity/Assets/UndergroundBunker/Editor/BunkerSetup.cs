// Underground Bunker - one-click scene setup.
// Menu: Tools > Underground Bunker > Build Scene
// Creates the materials (Built-in, URP or HDRP), places the map, adds colliders,
// lights, ladder triggers and a first-person player at the spawn point.
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

public static class BunkerSetup
{
    const string Root = "Assets/UndergroundBunker";

    [System.Serializable] class MatInfo { public float[] color; public float metal, smooth, alpha = 1, tile, cutout, uvmapped; public float[] emission; public string tex, nrm; }

    [MenuItem("Tools/Underground Bunker/Build Scene")]
    public static void Build()
    {
        FixTextureImports();
        var mats = BuildMaterials();
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Root + "/Models/UndergroundBunker.fbx");
        if (model == null) { EditorUtility.DisplayDialog("Underground Bunker", "UndergroundBunker.fbx not found in " + Root + "/Models", "OK"); return; }

        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var map = (GameObject)PrefabUtility.InstantiatePrefab(model);
        map.name = "UndergroundBunker";
        Transform spawn = null, mazeRespawn = null;
        var traps = new List<Trap>();

        foreach (var t in map.GetComponentsInChildren<Transform>(true))
        {
            var r = t.GetComponent<MeshRenderer>();
            if (r != null)
            {
                var shared = r.sharedMaterials;
                for (int i = 0; i < shared.Length; i++)
                    if (shared[i] != null && mats.TryGetValue(Clean(shared[i].name), out var m)) shared[i] = m;
                r.sharedMaterials = shared;
                if (t.name.StartsWith("LADDERZONE"))
                {
                    var b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var bc = t.gameObject.AddComponent<BoxCollider>(); bc.center = b.center; bc.size = b.size; bc.isTrigger = true;
                    t.gameObject.AddComponent<LadderZone>();
                    Object.DestroyImmediate(r);
                }
                else if (t.name.StartsWith("PICKUP_"))
                {
                    var b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var sc = t.gameObject.AddComponent<SphereCollider>(); sc.center = b.center; sc.isTrigger = true;
                    sc.radius = Mathf.Max(b.extents.x, Mathf.Max(b.extents.y, b.extents.z)) + 0.25f;
                    t.gameObject.AddComponent<Pickup>();
                    continue;                                   // moves, so not static
                }
                else if (t.name.StartsWith("TRAP_"))
                {
                    var b = t.GetComponent<MeshFilter>().sharedMesh.bounds;
                    var bc = t.gameObject.AddComponent<BoxCollider>(); bc.center = b.center; bc.isTrigger = true;
                    bc.size = Vector3.Max(b.size, new Vector3(0.25f, 0.25f, 0.25f));
                    traps.Add(t.gameObject.AddComponent<Trap>());
                }
                else if (!t.name.EndsWith("_NoCollide"))
                    t.gameObject.AddComponent<MeshCollider>();
                t.gameObject.isStatic = true;
            }
            if (t.name.StartsWith("LIGHT_")) AddLight(t);
            if (t.name == "SPAWN_POINT") spawn = t;
            if (t.name == "MAZE_RESPAWN") mazeRespawn = t;
        }
        foreach (var tr in traps) tr.respawn = mazeRespawn != null ? mazeRespawn.position : (spawn != null ? spawn.position : Vector3.zero);

        // ambient + player
        RenderSettings.ambientMode = AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.16f, 0.16f, 0.18f);
        var player = new GameObject("Player");
        var cc = player.AddComponent<CharacterController>(); cc.height = 1.8f; cc.radius = 0.3f; cc.center = new Vector3(0, 0.9f, 0); cc.stepOffset = 0.4f;
        player.AddComponent<BunkerFPS>();
        player.AddComponent<MazeHUD>();
        var camGo = new GameObject("PlayerCamera"); camGo.transform.SetParent(player.transform, false);
        camGo.transform.localPosition = new Vector3(0, 1.65f, 0);
        var cam = camGo.AddComponent<Camera>(); cam.nearClipPlane = 0.05f; cam.fieldOfView = 70; camGo.tag = "MainCamera";
        camGo.AddComponent<AudioListener>();
        player.transform.position = spawn != null ? spawn.position + Vector3.up * 0.1f : new Vector3(0, 0.1f, 0);

        Directory.CreateDirectory(Root + "/Scenes");
        EditorSceneManager.SaveScene(scene, Root + "/Scenes/UndergroundBunker.unity");
        Debug.Log("Underground Bunker scene built. Press Play: WASD move, mouse look, Shift run, Space jump, W on ladders to climb.");
    }

    static string Clean(string n) { n = n.Replace(" (Instance)", ""); int i = n.IndexOf('.'); return i > 0 && n.Length - i == 4 && char.IsDigit(n[i + 1]) ? n.Substring(0, i) : n; }

    static void FixTextureImports()
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { Root + "/Textures" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var ti = AssetImporter.GetAtPath(path) as TextureImporter;
            if (ti == null) continue;
            bool normal = path.EndsWith("_N.jpg");
            bool png = path.EndsWith(".png");           // pictures with transparency (decals, props)
            var want = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
            var wrap = png ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
            if (path.Contains("spr_barrel")) wrap = TextureWrapMode.Repeat;
            if (ti.textureType != want || ti.wrapMode != wrap || (png && !ti.alphaIsTransparency))
            { ti.textureType = want; ti.wrapMode = wrap; ti.anisoLevel = 4; ti.alphaIsTransparency = png; ti.SaveAndReimport(); }
        }
    }

    static Dictionary<string, Material> BuildMaterials()
    {
        var json = File.ReadAllText(Root + "/Data/materials.json");
        var dict = ParseMaterials(json);
        var rp = GraphicsSettings.currentRenderPipeline;
        bool urp = rp != null && rp.GetType().Name.Contains("Universal");
        bool hdrp = rp != null && rp.GetType().Name.Contains("HD");
        var shader = Shader.Find(urp ? "Universal Render Pipeline/Lit" : hdrp ? "HDRP/Lit" : "Standard");
        Directory.CreateDirectory(Root + "/Materials");
        var result = new Dictionary<string, Material>();
        foreach (var kv in dict)
        {
            var info = kv.Value; var path = Root + "/Materials/" + kv.Key + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, path); }
            m.shader = shader;
            Color baseCol = new Color(Mathf.LinearToGammaSpace(info.color[0]), Mathf.LinearToGammaSpace(info.color[1]), Mathf.LinearToGammaSpace(info.color[2]), info.alpha);
            Texture2D tex = info.tex != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + info.tex) : null;
            Texture2D nrm = info.nrm != null ? AssetDatabase.LoadAssetAtPath<Texture2D>(Root + "/Textures/" + info.nrm) : null;
            if (tex != null) baseCol = new Color(1, 1, 1, info.alpha);
            Set(m, urp || hdrp ? "_BaseColor" : "_Color", baseCol);
            SetTex(m, urp || hdrp ? "_BaseMap" : "_MainTex", tex);
            if (hdrp) SetTex(m, "_BaseColorMap", tex);
            if (nrm != null) { SetTex(m, hdrp ? "_NormalMap" : "_BumpMap", nrm); m.EnableKeyword(hdrp ? "_NORMALMAP" : "_NORMALMAP"); }
            m.SetFloat("_Metallic", info.metal);
            m.SetFloat(urp || hdrp ? "_Smoothness" : "_Glossiness", Mathf.Clamp01(info.smooth * 0.85f));
            if (info.emission != null)
            {
                var e = new Color(info.emission[0], info.emission[1], info.emission[2]);
                float k = Mathf.Min(1f, 4f / Mathf.Max(0.01f, e.maxColorComponent));
                m.EnableKeyword("_EMISSION"); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
                Set(m, hdrp ? "_EmissiveColor" : "_EmissionColor", e * k * 0.6f);
            }
            if (info.alpha < 0.99f) MakeTransparent(m, urp, hdrp);
            else if (info.cutout > 0) MakeCutout(m, urp, hdrp);
            EditorUtility.SetDirty(m);
            result[kv.Key] = m;
        }
        AssetDatabase.SaveAssets();
        return result;
    }

    static void Set(Material m, string p, Color c) { if (m.HasProperty(p)) m.SetColor(p, c); }
    static void SetTex(Material m, string p, Texture t) { if (t != null && m.HasProperty(p)) m.SetTexture(p, t); }

    static void MakeCutout(Material m, bool urp, bool hdrp)
    {
        // decals, cobwebs, posters: alpha-tested and visible from both sides
        if (m.HasProperty("_Cutoff")) m.SetFloat("_Cutoff", 0.4f);
        if (urp) { m.SetFloat("_AlphaClip", 1); m.SetFloat("_Cull", 0); }
        else if (hdrp) { m.SetFloat("_AlphaCutoffEnable", 1); m.SetFloat("_AlphaCutoff", 0.4f); m.SetFloat("_DoubleSidedEnable", 1); m.SetFloat("_CullMode", 0); }
        else { m.SetFloat("_Mode", 1); m.SetOverrideTag("RenderType", "TransparentCutout"); m.SetInt("_ZWrite", 1); }
        m.EnableKeyword("_ALPHATEST_ON");
        m.renderQueue = (int)RenderQueue.AlphaTest;
    }

    static void MakeTransparent(Material m, bool urp, bool hdrp)
    {
        if (urp)
        {
            m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
            m.SetOverrideTag("RenderType", "Transparent"); m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetInt("_SrcBlend", (int)BlendMode.SrcAlpha); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        else if (!hdrp)
        {
            m.SetFloat("_Mode", 3); m.SetOverrideTag("RenderType", "Transparent");
            m.SetInt("_SrcBlend", (int)BlendMode.One); m.SetInt("_DstBlend", (int)BlendMode.OneMinusSrcAlpha); m.SetInt("_ZWrite", 0);
            m.EnableKeyword("_ALPHAPREMULTIPLY_ON"); m.renderQueue = (int)RenderQueue.Transparent;
        }
        else { m.SetFloat("_SurfaceType", 1); m.renderQueue = (int)RenderQueue.Transparent; }
    }

    static void AddLight(Transform t)
    {
        // name: LIGHT_<i>_<r>_<g>_<b>_<watts>
        var p = t.name.Split('_');
        if (p.Length < 6) return;
        float F(string s) { float.TryParse(s, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var v); return v; }
        var l = t.gameObject.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = new Color(F(p[2]), F(p[3]), F(p[4]));
        float w = F(p[5]);
        l.range = Mathf.Clamp(2.5f + Mathf.Sqrt(w) * 0.75f, 4f, 16f);
        l.intensity = Mathf.Clamp(w / 70f, 0.4f, 3f);
        l.shadows = w >= 150 ? LightShadows.Soft : LightShadows.None;
        if (p.Length > 6 && p[6] == "F") t.gameObject.AddComponent<Flicker>();
    }

    // tiny JSON reader for {"name": {...}, ...} (JsonUtility cannot read dictionaries)
    static Dictionary<string, MatInfo> ParseMaterials(string json)
    {
        var res = new Dictionary<string, MatInfo>();
        int i = json.IndexOf('{') + 1;
        while (true)
        {
            int k0 = json.IndexOf('"', i); if (k0 < 0) break;
            int k1 = json.IndexOf('"', k0 + 1); string key = json.Substring(k0 + 1, k1 - k0 - 1);
            int b0 = json.IndexOf('{', k1); int depth = 0, b1 = b0;
            for (; b1 < json.Length; b1++) { if (json[b1] == '{') depth++; else if (json[b1] == '}' && --depth == 0) break; }
            var obj = json.Substring(b0, b1 - b0 + 1).Replace("null", "[]");
            var info = JsonUtility.FromJson<MatInfo>(obj);
            if (info.emission != null && info.emission.Length == 0) info.emission = null;
            if (string.IsNullOrEmpty(info.tex)) info.tex = null;
            if (string.IsNullOrEmpty(info.nrm)) info.nrm = null;
            res[key] = info; i = b1 + 1;
        }
        return res;
    }
}
