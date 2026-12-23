// Compila el juego completo para Windows, para jugarlo sin gafas con teclado y ratón (ControlesPC.cs).
//   Menú "Gorila VR > Crear emulador para PC"
//   Unity.exe -batchmode -quit -buildTarget Win64 -projectPath <proyecto> -executeMethod CrearEmuladorPC.Crear
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEditor.XR.Management;
using UnityEngine;

public static class CrearEmuladorPC
{
    [MenuItem("Gorila VR/Crear emulador para PC")]
    public static void Crear()
    {
        // en esta versión no se busca ningún visor; al acabar se deja como estaba (Quest Link)
        var xr = XRGeneralSettingsPerBuildTarget.XRGeneralSettingsForBuildTarget(BuildTargetGroup.Standalone);
        bool antes = xr != null && xr.InitManagerOnStart;
        BuildResult resultado = BuildResult.Failed;
        try
        {
            MontarBunker.SoloImagen();
            PlayerSettings.bundleVersion = Partida.VERSION;
            PlayerSettings.SplashScreen.show = false; PlayerSettings.SplashScreen.showUnityLogo = false;   // sin la pantalla "Made with Unity" al abrir
            PonerXR(xr, false);
            var r = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = EditorBuildSettings.scenes.Where(s => s.enabled).Select(s => s.path).ToArray(),
                // GORILA_PC_DIR: otra carpeta, para poder compilar con el juego abierto
                locationPathName = (System.Environment.GetEnvironmentVariable("GORILA_PC_DIR") ?? "Builds/PC") + "/LostMonkeys.exe",
                target = BuildTarget.StandaloneWindows64,
                targetGroup = BuildTargetGroup.Standalone,
                extraScriptingDefines = new[] { "LOSTMONKEYS_PC" },
                options = BuildOptions.None
            });
            resultado = r.summary.result;
            Debug.Log("GORILA PC: " + resultado + " errores=" + r.summary.totalErrors);
        }
        finally { PonerXR(xr, antes); }
        if (Application.isBatchMode && resultado != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    static void PonerXR(UnityEngine.XR.Management.XRGeneralSettings xr, bool activo)
    {
        if (xr == null || xr.InitManagerOnStart == activo) return;
        xr.InitManagerOnStart = activo;
        EditorUtility.SetDirty(xr);
        AssetDatabase.SaveAssets();
    }
}
