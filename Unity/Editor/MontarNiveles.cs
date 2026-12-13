// Menú "Gorila VR > Montar juego con niveles": crea la escena EscenaNiveles, donde cada partida
// genera un laberinto nuevo (GeneradorNivel) con monstruos, luces que fallan, apagones y sonidos.
// Prepara también los materiales de cada zona y el prefab del monstruo.
using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering.Universal;

public static class MontarNiveles
{
    public class Recursos
    {
        public string carpeta, manosRuta;
        public TemaNivel[] temas;
        public Material techo, madera, metal, lampOn, lampOff, salida;
        public GameObject prefabMonstruo, xrPrefab;
    }

    [MenuItem("Gorila VR/Montar juego con niveles")]
    public static void Montar()
    {
        var r = Preparar();
        if (r == null) return;
        if (r.xrPrefab == null)
        {
            MontarEscenaVR.Aviso("No encuentro el prefab 'XR Origin (XR Rig)'. Pulsa antes 'Configurar todo para Meta Quest'.");
            return;
        }

        var escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        var rig = MontarEscenaVR.CrearJugador(r.xrPrefab, r.manosRuta, Vector3.zero, out _, out _);
        var cam = rig.GetComponentInChildren<Camera>(true);
        if (cam) { cam.clearFlags = CameraClearFlags.SolidColor; cam.backgroundColor = Color.black; cam.farClipPlane = 60f; }

        var gen = CrearGenerador(r);
        gen.jugador = rig.transform;

        string ruta = r.carpeta + "/EscenaNiveles.unity";
        EditorSceneManager.SaveScene(escena, ruta);
        MontarEscenaVR.AgregarEscena(ruta, true);
        AssetDatabase.SaveAssets();
        Debug.Log("GORILA niveles: escena creada " + ruta);
        if (!Application.isBatchMode) MontarEscenaVR.Aviso("Escena creada: " + ruta + "\n\nCada vez que juegas se genera un laberinto nuevo. Pulsa Play o crea el APK.");
    }

    public static GeneradorNivel CrearGenerador(Recursos r)
    {
        var gen = new GameObject("Generador de niveles").AddComponent<GeneradorNivel>();
        gen.temas = r.temas;
        gen.techo = r.techo; gen.madera = r.madera; gen.metal = r.metal;
        gen.lamparaEncendida = r.lampOn; gen.lamparaApagada = r.lampOff; gen.salida = r.salida;
        gen.prefabMonstruo = r.prefabMonstruo;
        return gen;
    }

    public static Recursos Preparar()
    {
        string mapaRuta = MontarEscenaVR.Buscar("Mapa_Bunker", ".fbx");
        string monstruoRuta = MontarEscenaVR.Buscar("Monstruo", ".fbx");
        string manosRuta = MontarEscenaVR.Buscar("Manos_VR", ".fbx");
        if (mapaRuta == null || monstruoRuta == null || manosRuta == null)
        {
            MontarEscenaVR.Aviso("No encuentro Mapa_Bunker.fbx, Monstruo.fbx o Manos_VR.fbx dentro de Assets.");
            return null;
        }
        var r = new Recursos { carpeta = System.IO.Path.GetDirectoryName(mapaRuta).Replace('\\', '/'), manosRuta = manosRuta };
        string tex = r.carpeta + "/Texturas/", mat = r.carpeta + "/Materiales";
        if (!AssetDatabase.IsValidFolder(mat)) AssetDatabase.CreateFolder(r.carpeta, "Materiales");
        mat += "/";

        // ---------- materiales por zona
        r.temas = new[]
        {
            Tema("Pasillos grises", "Panel_gris", "Suelo_gris", new Color(1f, 0.93f, 0.8f), new Color(0.02f, 0.02f, 0.02f)),
            Tema("Laboratorio", "Azulejo_lab", "Suelo_lab", new Color(0.75f, 0.92f, 1f), new Color(0.01f, 0.02f, 0.03f)),
            Tema("Ruinas", "Ladrillo_ruinas", "Suelo_ruinas", new Color(1f, 0.7f, 0.45f), new Color(0.03f, 0.02f, 0.01f)),
            Tema("Cloacas", "Ladrillo_cloaca", "Suelo_gris", new Color(0.6f, 1f, 0.55f), new Color(0.01f, 0.03f, 0.015f)),
            Tema("Zona roja", "Panel_rojo", "Suelo_rojo", new Color(1f, 0.32f, 0.28f), new Color(0.03f, 0.005f, 0.005f)),
        };
        TemaNivel Tema(string nombre, string pared, string suelo, Color luz, Color niebla) => new TemaNivel
        {
            nombre = nombre, luz = luz, niebla = niebla,
            pared = Mat(mat + "Pared_" + pared + ".mat", tex + pared + ".png", Color.white, 0.15f),
            suelo = Mat(mat + "Suelo_" + suelo + ".mat", tex + suelo + ".png", Color.white, 0.25f),
        };
        r.techo = Mat(mat + "Techo.mat", tex + "Techo.png", new Color(0.8f, 0.8f, 0.8f), 0.1f);
        r.madera = Mat(mat + "Cajas_madera.mat", tex + "Madera.png", new Color(0.95f, 0.85f, 0.7f), 0.1f);
        r.metal = Mat(mat + "Metal_oxidado.mat", tex + "Panel_gris.png", new Color(0.55f, 0.45f, 0.38f), 0.45f);
        r.salida = Mat(mat + "Escotilla_salida.mat", tex + "Rayas_peligro.png", Color.white, 0.3f);
        r.lampOn = Mat(mat + "Lampara_encendida.mat", null, Color.white, 0.5f, new Color(4f, 3.9f, 3.6f));
        r.lampOff = Mat(mat + "Lampara_apagada.mat", null, new Color(0.15f, 0.15f, 0.15f), 0.5f);

        // ---------- prefab del monstruo
        var ctrl = AssetDatabase.LoadAssetAtPath<AnimatorController>(r.carpeta + "/Monstruo.controller");
        if (ctrl == null)
        {
            MontarEscenaVR.AjustarModelo(monstruoRuta, colisiones: false, animado: true);
            ctrl = MontarEscenaVR.CrearAnimator(monstruoRuta, r.carpeta);
        }
        var raiz = new GameObject("Monstruo");
        var modelo = (GameObject)PrefabUtility.InstantiatePrefab(AssetDatabase.LoadAssetAtPath<GameObject>(monstruoRuta));
        modelo.transform.SetParent(raiz.transform, false);
        var animator = modelo.GetComponent<Animator>();
        if (animator == null) animator = modelo.AddComponent<Animator>();
        animator.runtimeAnimatorController = ctrl; animator.applyRootMotion = false;
        animator.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
        var agente = raiz.AddComponent<NavMeshAgent>();
        agente.radius = 0.45f; agente.height = 2.2f; agente.angularSpeed = 420f; agente.acceleration = 16f; agente.stoppingDistance = 0.4f;
        raiz.AddComponent<MonstruoIA>().animator = animator;
        r.prefabMonstruo = PrefabUtility.SaveAsPrefabAsset(raiz, r.carpeta + "/Monstruo.prefab");
        Object.DestroyImmediate(raiz);

        r.xrPrefab = MontarEscenaVR.BuscarXROrigin();

        // ---------- más luces por objeto (pasillos con varias lámparas)
        foreach (var g in AssetDatabase.FindAssets("t:UniversalRenderPipelineAsset").Select(AssetDatabase.GUIDToAssetPath))
        {
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(g);
            if (urp == null) continue;
            urp.maxAdditionalLightsCount = Mathf.Max(urp.maxAdditionalLightsCount, 8);
            EditorUtility.SetDirty(urp);
        }
        AssetDatabase.SaveAssets();
        return r;
    }

    static Material Mat(string ruta, string textura, Color color, float brillo, Color? emision = null)
    {
        var m = AssetDatabase.LoadAssetAtPath<Material>(ruta);
        bool nuevo = m == null;
        if (nuevo) m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        if (textura != null) m.SetTexture("_BaseMap", AssetDatabase.LoadAssetAtPath<Texture2D>(textura));
        m.SetColor("_BaseColor", color);
        m.SetFloat("_Smoothness", brillo);
        if (emision.HasValue)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emision.Value);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        if (nuevo) AssetDatabase.CreateAsset(m, ruta); else EditorUtility.SetDirty(m);
        return m;
    }
}
