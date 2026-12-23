// Menú "Gorila VR > Jugar": abre la escena del juego y le da a Play (con teclado y ratón si no hay gafas).
using UnityEditor;
using UnityEditor.SceneManagement;

public static class JugarEnUnity
{
    [MenuItem("Gorila VR/Jugar")]
    public static void Jugar()
    {
        if (EditorApplication.isPlaying) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene("Assets/Gorila/EscenaBunker.unity");
        EditorApplication.delayCall += EditorApplication.EnterPlaymode;
    }
}
