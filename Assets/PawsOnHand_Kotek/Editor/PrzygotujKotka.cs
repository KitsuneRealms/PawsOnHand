using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

public static class PrzygotujKotka
{
    private const string Folder = "Assets/PawsOnHand_Kotek";
    private const string Model = Folder + "/Kotek_Idle_Jump_SitMeow.glb";
    private static readonly string[] Sounds =
    {
        Folder + "/Meow_sound (1).mp3",
        Folder + "/Meow_sound (2).mp3",
        Folder + "/Meow_sound (3).mp3"
    };

    [MenuItem("PawsOnHand/Przygotuj kotka", true)]
    private static bool CanBuild() => !EditorApplication.isPlayingOrWillChangePlaymode;

    [MenuItem("PawsOnHand/Przygotuj kotka")]
    private static void Build()
    {
        const string defaultFolder = Folder + "/Gotowe";
        var sounds = Sounds.Select(path => AssetDatabase.LoadAssetAtPath<AudioClip>(path)).ToArray();
        if (sounds.Any(sound => sound == null))
        {
            EditorUtility.DisplayDialog("Przygotuj kotka",
                "Skopiuj trzy pliki Meow_sound (1).mp3, Meow_sound (2).mp3 i Meow_sound (3).mp3 do Assets/PawsOnHand_Kotek i poczekaj na import.", "OK");
            return;
        }
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(defaultFolder + "/Kotek.prefab");
        if (existing != null)
        {
            UpdateSounds(defaultFolder + "/Kotek.prefab", sounds);
            Selection.activeObject = existing;
            EditorGUIUtility.PingObject(existing);
            Debug.Log("Kotek: miauknięcia ustawione kolejno 1 → 2 → 3 → 1.");
            return;
        }

        var model = AssetDatabase.LoadAssetAtPath<GameObject>(Model);
        if (model == null)
        {
            EditorUtility.DisplayDialog("Przygotuj kotka",
                "Sprawdź, czy cały folder PawsOnHand_Kotek jest w Assets i czy Unity zaimportowało model GLB. Do importu GLB możesz użyć pakietu Unity glTFast.", "OK");
            return;
        }

        var preview = EditorSceneManager.NewPreviewScene();
        string output = null;
        try
        {
            var names = new[] { "Idle", "Jump", "SitMeow" };
            var clips = AssetDatabase.LoadAllAssetsAtPath(Model).OfType<AnimationClip>().ToArray();
            var sources = names.Select(name => clips.SingleOrDefault(clip => clip.name == name)).ToArray();
            if (sources.Any(clip => clip == null))
                throw new InvalidOperationException("Importer GLB powinien udostępnić trzy klipy: Idle, Jump i SitMeow. Zaznacz model, w Inspectorze ustaw Animation na Legacy i kliknij Apply.");

            // Work on a disposable instance to preserve the imported model and the open AR scene.
            var staged = (GameObject)PrefabUtility.InstantiatePrefab(model, preview);
            if (PrefabUtility.IsPartOfPrefabInstance(staged))
                PrefabUtility.UnpackPrefabInstance(staged, PrefabUnpackMode.Completely, InteractionMode.AutomatedAction);

            var players = staged.GetComponentsInChildren<Animation>(true);
            var animators = staged.GetComponentsInChildren<Animator>(true);
            if (players.Length + animators.Length != 1)
                throw new InvalidOperationException("Nie udało się rozpoznać obiektu sterującego modelem. W Inspectorze pliku GLB wybierz Animation → Legacy i kliknij Apply.");
            var host = players.Length == 1 ? players[0].gameObject : animators[0].gameObject;
            foreach (var animator in animators)
                Object.DestroyImmediate(animator);

            string unique = AssetDatabase.GenerateUniqueAssetPath(defaultFolder);
            var folderGuid = AssetDatabase.CreateFolder(Folder, Path.GetFileName(unique));
            output = AssetDatabase.GUIDToAssetPath(folderGuid);
            if (string.IsNullOrEmpty(output))
                throw new InvalidOperationException("Unity nie mogło utworzyć folderu z klipami.");

            var idle = SaveClip(sources[0], host, output, WrapMode.Loop);
            var jump = SaveClip(sources[1], host, output, WrapMode.Once);
            var sit = SaveClip(sources[2], host, output, WrapMode.ClampForever);

            var player = host.GetComponent<Animation>();
            if (player == null)
                player = host.AddComponent<Animation>();
            player.playAutomatically = false;
            foreach (var clip in new[] { idle, jump, sit })
            {
                if (player.GetClip(clip.name) != null)
                    player.RemoveClip(clip.name);
                player.AddClip(clip, clip.name);
            }
            player.clip = idle;
            var control = host.AddComponent<KotekAnimacje>();
            host.GetComponent<AudioSource>().playOnAwake = false;
            control.Configure(idle, jump, sit, sounds);
            var result = PrefabUtility.SaveAsPrefabAsset(staged, output + "/Kotek.prefab", out bool saved);
            if (!saved || result == null)
                throw new InvalidOperationException("Unity nie zapisało prefabu kotka.");
            AssetDatabase.SaveAssets();
            Selection.activeObject = result;
            EditorGUIUtility.PingObject(result);
            EditorUtility.DisplayDialog("Kotek jest gotowy",
                "W folderze " + output + " są trzy osobne animacje i Kotek.prefab. Do śledzonej dłoni dodaj prefab. Gest lub przycisk może teraz wywołać jedną z metod komponentu KotekAnimacje.", "OK");
        }
        catch (Exception error)
        {
            if (!string.IsNullOrEmpty(output))
                AssetDatabase.DeleteAsset(output);
            Debug.LogException(error);
            EditorUtility.DisplayDialog("Przygotuj kotka", error.Message, "OK");
        }
        finally
        {
            EditorSceneManager.ClosePreviewScene(preview);
        }
    }

    private static void UpdateSounds(string prefabPath, AudioClip[] sounds)
    {
        var root = PrefabUtility.LoadPrefabContents(prefabPath);
        try
        {
            var control = root.GetComponentInChildren<KotekAnimacje>(true);
            if (control == null)
                throw new InvalidOperationException("W prefabie brakuje komponentu KotekAnimacje.");
            var data = new SerializedObject(control);
            var clips = data.FindProperty("meows");
            clips.arraySize = sounds.Length;
            for (int i = 0; i < sounds.Length; i++)
                clips.GetArrayElementAtIndex(i).objectReferenceValue = sounds[i];
            data.ApplyModifiedPropertiesWithoutUndo();
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath, out bool saved);
            if (!saved) throw new InvalidOperationException("Nie udało się zapisać miauknięć w prefabie.");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static AnimationClip SaveClip(AnimationClip source, GameObject root, string folder, WrapMode wrap)
    {
        var bindings = AnimationUtility.GetCurveBindings(source);
        if (bindings.Length == 0 || !bindings.Any(b => b.type == typeof(SkinnedMeshRenderer)
                                                     && b.propertyName.StartsWith("blendShape.", StringComparison.Ordinal)))
            throw new InvalidOperationException("W klipie " + source.name + " brakuje krzywych kształtu. Sprawdź ustawienia importu animacji modelu.");

        // These particular kitten clips consist entirely of float curves (transforms and blend shapes).
        foreach (var binding in bindings)
        {
            if (AnimationUtility.GetAnimatedObject(root, binding) == null)
                throw new InvalidOperationException("Unity nie powiązało klipu " + source.name + " z obiektem " + binding.path + ". Ustaw Animation → Legacy w importerze i ponów próbę.");
        }
        var result = new AnimationClip { name = source.name, frameRate = source.frameRate, legacy = true, wrapMode = wrap };
        AnimationUtility.SetEditorCurves(result, bindings, bindings.Select(b => AnimationUtility.GetEditorCurve(source, b)).ToArray());
        AssetDatabase.CreateAsset(result, folder + "/" + source.name + ".anim");
        return result;
    }
}
