#if UNITY_EDITOR
using System;
using System.IO;
using System.Security.Cryptography;
using UnityEditor;
using UnityEngine;

namespace Mediapipe.Unity.Sample
{
    /// <summary>Editor playback of measured MediaPipe landmarks, tied to an exact source file.</summary>
    [Serializable]
    public sealed class EditorHandRecording
    {
        [Serializable]
        public sealed class HandCategory
        {
            public string categoryName;
            public float score;
        }

        [Serializable]
        public sealed class RecordedHand
        {
            public Vector3[] points;
            public HandCategory[] handedness;
        }

        [Serializable]
        public sealed class Frame
        {
            public float time;
            public Vector3[] points;
            public HandCategory[] handedness;
            // A present array is authoritative, including an empty no-hand frame.
            // Null retains compatibility with the original single-hand recordings.
            public RecordedHand[] hands;
        }

        public string sourceName;
        public string sourceFile;
        public string sourceSha256;
        public int width;
        public int height;
        public float fps;
        public float duration;
        public Frame[] frames;

        private static AppSettings _settings;
        public static bool Enabled { get; private set; }
        public static float SourceAspectRatio { get; private set; } = 1f;

        public static void Configure(AppSettings settings)
        {
            _settings = settings;
            Enabled = settings != null && (settings.defaultImageSource == ImageSourceType.Video
                || settings.defaultImageSource == ImageSourceType.Image);
            SourceAspectRatio = 1f;
        }

        public static bool TryResolve(ImageSource source, out EditorHandRecording recording, out string error)
        {
            recording = null;
            error = null;
            try
            {
                if (!(source is VideoSource) && !(source is StaticImageSource))
                    throw new InvalidDataException("Sesja Nagranie nie uruchamia kamery. Zatrzymaj Play, wybierz kamerę i uruchom Play ponownie.");
                if (_settings == null || string.IsNullOrEmpty(source.sourceName))
                    throw new InvalidDataException("Nie wybrano filmu lub zdjęcia w AppSettings.");

                var assets = _settings.editorHandRecordings;
                if (assets != null)
                {
                    foreach (var asset in assets)
                    {
                        if (asset == null) continue;
                        var candidate = JsonUtility.FromJson<EditorHandRecording>(asset.text);
                        if (candidate == null || candidate.sourceName != source.sourceName) continue;
                        if (recording != null)
                            throw new InvalidDataException("Więcej niż jeden zapis punktów pasuje do źródła " + source.sourceName + ".");
                        recording = candidate;
                    }
                }
                if (recording == null)
                    throw new InvalidDataException("Brak zapisu punktów dla „" + source.sourceName + "”. Dodaj zgodny plik .landmarks.json do Editor Hand Recordings w AppSettings.");
                recording.Validate();

                // The source classes expose a name but not the original asset. Resolve it
                // from the configured list, then verify bytes rather than trusting a name.
                using (var serialized = new SerializedObject(_settings))
                {
                    var list = serialized.FindProperty(source is VideoSource ? "_availableVideoSources" : "_availableStaticImageSources");
                    UnityEngine.Object sourceAsset = null;
                    for (int i = 0; list != null && i < list.arraySize; i++)
                    {
                        var asset = list.GetArrayElementAtIndex(i).objectReferenceValue;
                        if (asset == null || asset.name != source.sourceName) continue;
                        if (sourceAsset != null)
                            throw new InvalidDataException("Niejednoznaczna nazwa źródła: " + source.sourceName + ".");
                        sourceAsset = asset;
                    }
                    string assetPath = AssetDatabase.GetAssetPath(sourceAsset);
                    if (string.IsNullOrEmpty(assetPath) || !File.Exists(assetPath)
                        || Path.GetFileName(assetPath) != recording.sourceFile)
                        throw new InvalidDataException("Nazwa pliku źródłowego nie odpowiada zapisowi punktów. Ponownie przygotuj zapis dla wybranego źródła.");
                    using (var file = File.OpenRead(assetPath))
                    using (var sha = SHA256.Create())
                    {
                        string actual = BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "");
                        if (!string.Equals(actual, recording.sourceSha256, StringComparison.OrdinalIgnoreCase))
                            throw new InvalidDataException("Film lub zdjęcie zostały zmienione (SHA256). Ponownie przygotuj punkty MediaPipe dla tego pliku.");
                    }
                }
                SourceAspectRatio = (float)recording.width / recording.height;
                return true;
            }
            catch (Exception exception)
            {
                recording = null;
                error = "Nagranie: " + exception.Message;
                return false;
            }
        }

        private void Validate()
        {
            if (width <= 0 || height <= 0 || !Finite(duration) || duration < 0
                || string.IsNullOrEmpty(sourceFile) || string.IsNullOrEmpty(sourceSha256)
                || sourceSha256.Length != 64 || frames == null || frames.Length == 0)
                throw new InvalidDataException("Niekompletny zapis punktów MediaPipe dla " + sourceName + ".");
            float previous = -1;
            foreach (var frame in frames)
            {
                if (frame == null || !Finite(frame.time) || frame.time < 0 || frame.time <= previous)
                    throw new InvalidDataException("Nieprawidłowa kolejność czasów w zapisie " + sourceName + ".");
                previous = frame.time;
                if (frame.hands == null)
                    ValidatePoints(frame.points, true);
                else
                {
                    if (frame.hands.Length > 2)
                        throw new InvalidDataException("Zapis obsługuje maksymalnie dwie dłonie w jednej klatce.");
                    foreach (var hand in frame.hands)
                    {
                        if (hand == null) throw new InvalidDataException("Nieprawidłowa dłoń w zapisie.");
                        ValidatePoints(hand.points, false);
                    }
                }
            }
        }

        private static void ValidatePoints(Vector3[] points, bool allowMissing)
        {
            if (allowMissing && (points == null || points.Length == 0)) return;
            if (points == null || points.Length != 21)
                throw new InvalidDataException("Zapis dłoni musi zawierać dokładnie 21 punktów.");
            foreach (var point in points)
                if (!Finite(point.x) || !Finite(point.y) || !Finite(point.z))
                    throw new InvalidDataException("Zapis dłoni zawiera nieprawidłową współrzędną.");
        }

        public int FrameAt(double time)
        {
            int low = 0, high = frames.Length - 1;
            while (low <= high)
            {
                int middle = low + (high - low) / 2;
                if (frames[middle].time <= time) low = middle + 1;
                else high = middle - 1;
            }
            return Math.Max(0, high);
        }

        private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
    }
}
#endif
