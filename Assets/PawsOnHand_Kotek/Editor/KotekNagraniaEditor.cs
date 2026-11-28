using Mediapipe.Unity.Sample;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Video;

public static class KotekNagraniaEditor
{
    private const string Root = "Assets/PawsOnHand_Kotek";
    private const string Scene = "Assets/MediaPipeUnity/Samples/Scenes/Hand Landmark Detection/Hand Landmark Detection.unity";
    private const string Settings = "Assets/MediaPipeUnity/Samples/Scenes/AppSettings.asset";

    [MenuItem("PawsOnHand/Przygotuj gesty i nagrania")]
    public static void Przygotuj()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(Scene);
        var sledzenie = Object.FindFirstObjectByType<BunnyHandTracking>();
        if (sledzenie == null) throw new System.InvalidOperationException("Brak śledzenia dłoni w scenie.");
        KotekPerspektywaEditor.Dopasuj(sledzenie);
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(.68f, .70f, .74f);
        RenderSettings.ambientIntensity = 1f;
        var gesty = sledzenie.GetComponent<KotekGestyDloni>();
        if (gesty == null) gesty = Undo.AddComponent<KotekGestyDloni>(sledzenie.gameObject);
        string materialPath = Root + "/Gesty/KotekDymek.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>(Root + "/Gesty/KotekDymek.shader");
            if (shader == null) throw new System.InvalidOperationException("Brak shadera dymku.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var komponent = new SerializedObject(gesty);
        komponent.FindProperty("materialDymku").objectReferenceValue = material;
        komponent.FindProperty("predkoscSkoku").floatValue = 1.8f;
        komponent.FindProperty("drogaSkoku").floatValue = .35f;
        komponent.ApplyModifiedProperties();

        var ustawienia = new SerializedObject(AssetDatabase.LoadAssetAtPath<AppSettings>(Settings));
        var videos = ustawienia.FindProperty("_availableVideoSources");
        videos.arraySize = 3;
        videos.GetArrayElementAtIndex(0).objectReferenceValue = Wczytaj<VideoClip>(Root + "/Nagrania/Podrzucanie.mp4");
        videos.GetArrayElementAtIndex(1).objectReferenceValue = Wczytaj<VideoClip>(Root + "/Nagrania/IMG_5165.mp4");
        videos.GetArrayElementAtIndex(2).objectReferenceValue = Wczytaj<VideoClip>(Root + "/Nagrania/Głaskanie.mp4");
        string[] photoPaths = {
            Root + "/Nagrania/signal-2026-11-24-203958.jpeg"
        };
        var photos = ustawienia.FindProperty("_availableStaticImageSources");
        photos.arraySize = photoPaths.Length;
        for (int i = 0; i < photoPaths.Length; i++)
        {
            var importer = (TextureImporter)AssetImporter.GetAtPath(photoPaths[i]);
            importer.textureType = TextureImporterType.Default;
            importer.maxTextureSize = 1024;
            importer.npotScale = TextureImporterNPOTScale.None;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
            photos.GetArrayElementAtIndex(i).objectReferenceValue = Wczytaj<Texture2D>(photoPaths[i]);
        }
        var recordings = ustawienia.FindProperty("_editorHandRecordings");
        recordings.arraySize = 4;
        recordings.GetArrayElementAtIndex(0).objectReferenceValue = Wczytaj<TextAsset>(Root + "/Nagrania/Podrzucanie.landmarks.json");
        recordings.GetArrayElementAtIndex(1).objectReferenceValue = Wczytaj<TextAsset>(Root + "/Nagrania/IMG_5165.landmarks.json");
        recordings.GetArrayElementAtIndex(2).objectReferenceValue = Wczytaj<TextAsset>(Root + "/Nagrania/signal-2026-11-24-203958.landmarks.json");
        recordings.GetArrayElementAtIndex(3).objectReferenceValue = Wczytaj<TextAsset>(Root + "/Nagrania/Głaskanie.landmarks.json");
        // Preserve the phone photo's 3:4 aspect ratio in MediaPipe's input.
        var resolutions = ustawienia.FindProperty("_defaultAvailableStaticImageResolutions");
        resolutions.arraySize = 1;
        var resolution = resolutions.GetArrayElementAtIndex(0);
        resolution.FindPropertyRelative("width").intValue = 768;
        resolution.FindPropertyRelative("height").intValue = 1024;
        resolution.FindPropertyRelative("frameRate").doubleValue = 0;
        ustawienia.FindProperty("_editorImageSource").enumValueIndex = (int)ImageSourceType.WebCamera;
        ustawienia.FindProperty("_editorVideoIndex").intValue = 0;
        ustawienia.FindProperty("_editorImageIndex").intValue = 0;
        ustawienia.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(sledzenie.gameObject.scene);
        EditorSceneManager.SaveScene(sledzenie.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Gesty gotowe: szybki ruch w górę = skok; pięść = dymek i zniknięcie; otwarcie = powrót. Wybierz nagranie w menu PawsOnHand/Nagrania.");
    }

    private static T Wczytaj<T>(string path) where T : Object
    {
        return AssetDatabase.LoadAssetAtPath<T>(path) ?? throw new System.InvalidOperationException("Nie można wczytać: " + path);
    }

    [MenuItem("PawsOnHand/Nagrania/1 - Podrzucanie (nowy film)")]
    public static void FilmSkok() => Uruchom(ImageSourceType.Video, 0);
    [MenuItem("PawsOnHand/Nagrania/2 - Zaciskanie dloni (dymek)")]
    public static void FilmPiesc() => Uruchom(ImageSourceType.Video, 1);
    [MenuItem("PawsOnHand/Nagrania/3 - Zdjecie otwartej dloni")]
    public static void Zdjecie() => Uruchom(ImageSourceType.Image, 0);
    [MenuItem("PawsOnHand/Nagrania/4 - Glaskanie (siad i miauczenie)")]
    public static void FilmGlaskanie() => Uruchom(ImageSourceType.Video, 2);
    [MenuItem("PawsOnHand/Nagrania/Kamera na zywo")]
    public static void Kamera() => Uruchom(ImageSourceType.WebCamera, 0);

    [MenuItem("PawsOnHand/Nagrania/1 - Podrzucanie (nowy film)", true)]
    [MenuItem("PawsOnHand/Nagrania/2 - Zaciskanie dloni (dymek)", true)]
    [MenuItem("PawsOnHand/Nagrania/3 - Zdjecie otwartej dloni", true)]
    [MenuItem("PawsOnHand/Nagrania/4 - Glaskanie (siad i miauczenie)", true)]
    [MenuItem("PawsOnHand/Nagrania/Kamera na zywo", true)]
    [MenuItem("PawsOnHand/Przygotuj gesty i nagrania", true)]
    private static bool MoznaUruchomic() => !EditorApplication.isPlayingOrWillChangePlaymode;

    private static void Uruchom(ImageSourceType source, int index)
    {
        if (!MoznaUruchomic()) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        var ustawienia = new SerializedObject(Wczytaj<AppSettings>(Settings));
        ustawienia.FindProperty("_editorImageSource").enumValueIndex = (int)source;
        if (source == ImageSourceType.Video)
            ustawienia.FindProperty("_editorVideoIndex").intValue = index;
        else if (source == ImageSourceType.Image)
            ustawienia.FindProperty("_editorImageIndex").intValue = index;
        ustawienia.ApplyModifiedProperties();
        AssetDatabase.SaveAssets();
        EditorSceneManager.OpenScene(Scene);
        EditorApplication.isPaused = false;
        EditorApplication.isPlaying = true;
    }
}
