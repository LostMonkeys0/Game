// Configura el proyecto para Meta Quest y monta la escena, sin tocar menus.
//   Menu "Gorila VR > Configurar todo para Meta Quest"
//   o en modo batch:  -executeMethod ConfigurarQuest.Paso1   (sample + XR + Android)
//                     -executeMethod ConfigurarQuest.Paso2   (montar la escena)
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.PackageManager.UI;
using UnityEditor.XR.Management;
using UnityEditor.XR.Management.Metadata;
using UnityEditor.XR.OpenXR.Features;
using UnityEngine;
using UnityEngine.XR.Management;
using UnityEngine.XR.OpenXR;
using UnityEngine.XR.OpenXR.Features;

public static class ConfigurarQuest
{
    static readonly string[] PERFILES =
    {
        "OculusTouchControllerProfile", "MetaQuestTouchPlusControllerProfile", "MetaQuestTouchProControllerProfile"
    };

    [MenuItem("Gorila VR/Configurar todo para Meta Quest")]
    public static void Todo()
    {
        Paso1();
        // los scripts del sample se compilan despues; la escena se monta en la siguiente recarga
        SessionState.SetBool("Gorila_Paso2", true);
    }

    [InitializeOnLoadMethod]
    static void AlRecargar()
    {
        if (!SessionState.GetBool("Gorila_Paso2", false)) return;
        SessionState.SetBool("Gorila_Paso2", false);
        EditorApplication.delayCall += Paso2;
    }

    public static void Paso1()
    {
        ImportarStarterAssets();
        ConfigurarXR(BuildTargetGroup.Standalone);   // para probar con Quest Link (Play)
        ConfigurarXR(BuildTargetGroup.Android);      // para instalar en las gafas
        ConfigurarAndroid();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("GORILA Paso1 listo");
    }

    public static void Paso2()
    {
        MontarBunker.Montar();      // el juego es el búnker
        Debug.Log("GORILA Paso2 listo");
    }

    // Crea el APK para las Quest en Builds/LostMonkeys.apk (LostMonkeys_prototipo.apk mientras sea un prototipo)
    [MenuItem("Gorila VR/Crear APK para Quest")]
    public static void CrearAPK()
    {
        PlayerSettings.bundleVersion = Partida.VERSION;
        PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;   // sin la pantalla "Made with Unity" al abrir
        var escenas = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray();
        var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = escenas,
            locationPathName = Partida.ETIQUETA != "" ? "Builds/LostMonkeys_prototipo.apk" : "Builds/LostMonkeys.apk",
            target = BuildTarget.Android,
            targetGroup = BuildTargetGroup.Android,
            options = BuildOptions.None
        });
        Debug.Log("GORILA APK: " + r.summary.result + " errores=" + r.summary.totalErrors +
                  " tamano=" + (r.summary.totalSize / (1024 * 1024)) + " MB");
        if (Application.isBatchMode && r.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            EditorApplication.Exit(1);
    }

    static void ImportarStarterAssets()
    {
        var muestra = Sample.FindByPackage("com.unity.xr.interaction.toolkit", null)
            .FirstOrDefault(s => s.displayName == "Starter Assets");
        if (string.IsNullOrEmpty(muestra.displayName)) { Debug.LogError("GORILA: no encuentro el sample Starter Assets"); return; }
        if (!muestra.isImported)
            muestra.Import(Sample.ImportOptions.HideImportWindow | Sample.ImportOptions.OverridePreviousImports);
        Debug.Log("GORILA Starter Assets en " + muestra.importPath);
    }

    static void ConfigurarXR(BuildTargetGroup grupo)
    {
        EditorBuildSettings.TryGetConfigObject(XRGeneralSettings.settingsKey, out XRGeneralSettingsPerBuildTarget porPlataforma);
        if (porPlataforma == null)
        {
            Directory.CreateDirectory("Assets/XR");
            porPlataforma = ScriptableObject.CreateInstance<XRGeneralSettingsPerBuildTarget>();
            AssetDatabase.CreateAsset(porPlataforma, "Assets/XR/XRGeneralSettingsPerBuildTarget.asset");
            EditorBuildSettings.AddConfigObject(XRGeneralSettings.settingsKey, porPlataforma, true);
        }
        if (!porPlataforma.HasSettingsForBuildTarget(grupo)) porPlataforma.CreateDefaultSettingsForBuildTarget(grupo);
        if (!porPlataforma.HasManagerSettingsForBuildTarget(grupo)) porPlataforma.CreateDefaultManagerSettingsForBuildTarget(grupo);
        var general = porPlataforma.SettingsForBuildTarget(grupo);
        general.InitManagerOnStart = true;
        XRPackageMetadataStore.AssignLoader(general.Manager, "UnityEngine.XR.OpenXR.OpenXRLoader", grupo);

        FeatureHelpers.RefreshFeatures(grupo);
        if (grupo == BuildTargetGroup.Android)          // grupo "Meta Quest Support"
        {
            foreach (var set in OpenXRFeatureSetManager.FeatureSetsForBuildTarget(grupo))
                if (set.name != null && set.name.Contains("Meta")) set.isEnabled = true;
            OpenXRFeatureSetManager.SetFeaturesFromEnabledFeatureSets(grupo);
        }
        var openxr = OpenXRSettings.GetSettingsForBuildTargetGroup(grupo);
        if (openxr == null) { Debug.LogError("GORILA: sin ajustes OpenXR para " + grupo); return; }
        foreach (var f in openxr.GetFeatures<OpenXRFeature>())
        {
            string n = f.GetType().Name;
            if (PERFILES.Contains(n) || (grupo == BuildTargetGroup.Android && n == "MetaQuestFeature"))
                f.enabled = true;
        }
        EditorUtility.SetDirty(openxr);
        Debug.Log("GORILA XR configurado para " + grupo + ": " +
                  string.Join(", ", openxr.GetFeatures<OpenXRFeature>().Where(f => f.enabled).Select(f => f.GetType().Name)));
    }

    static void ConfigurarAndroid()
    {
        var android = NamedBuildTarget.Android;
        PlayerSettings.productName = "LostMonkeys";
        PlayerSettings.companyName = "LostMonkeys";
        PlayerSettings.SetApplicationIdentifier(android, "com.lostmonkeys.lostmonkeys");
        PlayerSettings.SetScriptingBackend(android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel32;
        EditorUserBuildSettings.androidBuildSubtarget = MobileTextureSubtarget.ASTC;
    }
}
