using UnityEditor;
using UnityEditor.SceneManagement;

public static class KotekProjektEditor
{
    private const string HandMenu = "PawsOnHand/Otworz scene dloni";

    [MenuItem(HandMenu, true)]
    private static bool CanOpen() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem(HandMenu)]
    public static void OpenHandScene()
    {
        OpenScene("Assets/MediaPipeUnity/Samples/Scenes/Hand Landmark Detection/Hand Landmark Detection.unity");
    }

    private static void OpenScene(string path)
    {
        if (!CanOpen()) return;
        if (EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
            EditorSceneManager.OpenScene(path);
    }
}
