using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

public static class KotekPerspektywaEditor
{
    private const string Scene = "Assets/MediaPipeUnity/Samples/Scenes/Hand Landmark Detection/Hand Landmark Detection.unity";

    [MenuItem("PawsOnHand/Dopasuj kotka do dloni")]
    public static void Przygotuj()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(Scene);
        var tracking = Object.FindFirstObjectByType<BunnyHandTracking>();
        if (tracking == null) throw new System.InvalidOperationException("Brak śledzenia dłoni.");
        Dopasuj(tracking);
        EditorSceneManager.MarkSceneDirty(tracking.gameObject.scene);
        EditorSceneManager.SaveScene(tracking.gameObject.scene);
        AssetDatabase.SaveAssets();
        Debug.Log("Kotek dopasowany: obrót i przechylenie z dłoni, skala z rozstawu łap, stały punkt podparcia i miękki cień.");
    }

    [MenuItem("PawsOnHand/Dopasuj kotka do dloni", true)]
    private static bool Mozna() => !EditorApplication.isPlayingOrWillChangePlaymode;

    public static void Dopasuj(BunnyHandTracking tracking)
    {
        var visual = tracking.Visual.transform;
        var cat = visual.GetComponentInChildren<KotekAnimacje>(true);
        if (cat == null) throw new System.InvalidOperationException("Brak kotka w obiekcie dłoni.");
        Undo.RecordObjects(new Object[] { tracking, visual, cat.transform }, "Dopasuj kotka do dłoni");
        var serialized = new SerializedObject(tracking);
        serialized.FindProperty("rotationSmoothing").floatValue = 14f;
        serialized.FindProperty("scaleSmoothing").floatValue = 12f;
        serialized.FindProperty("maximumTurnSpeed").floatValue = 540f;
        serialized.FindProperty("pawWidthToPalmWidth").floatValue = .45f;
        serialized.FindProperty("referencePawWidth").floatValue = .08651f;
        serialized.ApplyModifiedProperties();
        visual.localPosition = Vector3.zero;
        visual.localRotation = Quaternion.Euler(0, 180, 0);
        visual.localScale = Vector3.one;
        // Constant idle support point; recomputing bounds during Jump would cancel it.
        var support = new Vector3(.00138387f, -.01688735f, -.11694461f);
        cat.transform.localPosition = -(cat.transform.localRotation * Vector3.Scale(cat.transform.localScale, support));
        PrefabUtility.RecordPrefabInstancePropertyModifications(cat.transform);

        var shadow = tracking.GetComponent<KotekCienDloni>();
        if (shadow == null) shadow = Undo.AddComponent<KotekCienDloni>(tracking.gameObject);
        const string materialPath = "Assets/PawsOnHand_Kotek/Gesty/KotekCienDloni.mat";
        var material = AssetDatabase.LoadAssetAtPath<Material>(materialPath);
        if (material == null)
        {
            var shader = AssetDatabase.LoadAssetAtPath<Shader>("Assets/PawsOnHand_Kotek/Gesty/KotekCienDloni.shader");
            if (shader == null) throw new System.InvalidOperationException("Brak shadera cienia.");
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, materialPath);
        }
        var shadowFields = new SerializedObject(shadow);
        shadowFields.FindProperty("materialCienia").objectReferenceValue = material;
        shadowFields.ApplyModifiedProperties();
    }
}
