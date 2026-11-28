// Copyright (c) 2023 homuler
//
// Use of this source code is governed by an MIT-style
// license that can be found in the LICENSE file or at
// https://opensource.org/licenses/MIT.

using System.Collections;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Video;
using Stopwatch = System.Diagnostics.Stopwatch;

namespace Mediapipe.Unity.Sample.HandLandmarkDetection
{
    // These observations own copied arrays; no MediaPipe callback-owned list is retained.
    internal sealed class CopiedHandObservation
    {
        internal readonly Vector3[] Points;
        internal readonly string Handedness;
        internal readonly float Score;
        internal CopiedHandObservation(Vector3[] points, string handedness, float score)
        {
            Points = points;
            Handedness = handedness;
            Score = score;
        }
    }

    /// <summary>Associates the support hand across detector reordering and brief occlusion.</summary>
    internal sealed class PrimaryHandSelector
    {
        private CopiedHandObservation _previousPrimary;
        private CopiedHandObservation _previousSecondary;
        private string _identityLabel = "";
        private string _pendingLabel = "";
        private int _pendingLabelFrames;
        private long _pendingLabelSince;
        private long _stream = -1;
        private long _allMissingSince = -1;

        internal void Select(CopiedHandObservation first, CopiedHandObservation second,
            long timestamp, long stream, float aspect,
            out CopiedHandObservation primary, out CopiedHandObservation secondary)
        {
            primary = secondary = null;
            if (stream != _stream)
            {
                ResetIdentity();
                _stream = stream;
            }
            if (AreDuplicates(first, second, aspect))
            {
                // Lower detection thresholds can return the same palm twice. Keep
                // the observation closest to the existing support, not both copies.
                if (_previousPrimary != null && MatchCost(second, aspect) < MatchCost(first, aspect))
                    first = second;
                second = null;
            }
            if (first == null && second == null)
            {
                _pendingLabelFrames = 0;
                if (_allMissingSince < 0) _allMissingSince = timestamp;
                if (timestamp - _allMissingSince >= 1000) ResetIdentity();
                return;
            }
            if (_allMissingSince >= 0 && timestamp - _allMissingSince >= 1000)
                ResetIdentity();
            _allMissingSince = -1;

            if (_previousPrimary == null)
                primary = first ?? second;
            else
            {
                double firstCost = MatchCost(first, aspect);
                double secondCost = MatchCost(second, aspect);
                if (!double.IsPositiveInfinity(firstCost) || !double.IsPositiveInfinity(secondCost))
                    primary = firstCost <= secondCost ? first : second;
            }
            // When the support hand is occluded, do not promote a visible petting hand.
            // Reacquisition of another support hand needs a new stream or one second
            // with neither hand visible. The old support identity remains untouched.
            secondary = primary == null ? first ?? second : primary == first ? second : first;
            if (secondary != null) _previousSecondary = secondary;
            if (primary == null) return;
            _previousPrimary = primary;
            if (_identityLabel.Length == 0 && primary.Score >= .65f
                && (primary.Handedness == "Left" || primary.Handedness == "Right"))
            {
                if (_pendingLabelFrames == 0 || _pendingLabel != primary.Handedness)
                {
                    _pendingLabel = primary.Handedness;
                    _pendingLabelFrames = 1;
                    _pendingLabelSince = timestamp;
                }
                else _pendingLabelFrames++;
                // Entry frames can confidently misclassify handedness. Lock only
                // after consecutive evidence while spatial association remains stable.
                if (_pendingLabelFrames >= 3 && timestamp - _pendingLabelSince >= 100)
                    _identityLabel = _pendingLabel;
            }
        }

        private double MatchCost(CopiedHandObservation candidate, float aspect)
        {
            if (candidate == null) return double.PositiveInfinity;
            bool reliableLabel = candidate.Score >= .65f && candidate.Handedness.Length > 0;
            // A foreshortened palm can briefly receive an uncertain opposite label.
            // In that case use spatial continuity and the secondary-hand guard below.
            if (_identityLabel.Length > 0 && reliableLabel && candidate.Handedness != _identityLabel)
                return double.PositiveInfinity;
            double width = Distance(_previousPrimary.Points[5], _previousPrimary.Points[17], aspect);
            double length = Distance(_previousPrimary.Points[0], _previousPrimary.Points[9], aspect);
            double scale = System.Math.Max(.025d, (width + length) * .5d);
            if (Distance(candidate.Points[0], _previousPrimary.Points[0], aspect)
                > System.Math.Min(.3d, System.Math.Max(.12d, scale * 1.35d)))
                return double.PositiveInfinity;
            double squaredDistance = 0;
            // Wrist and MCP positions distinguish overlapping palms better than a center alone.
            foreach (int i in PalmIndices)
            {
                double distance = Distance(candidate.Points[i], _previousPrimary.Points[i], aspect);
                squaredDistance += distance * distance;
            }
            double rms = System.Math.Sqrt(squaredDistance / PalmIndices.Length);
            if (!reliableLabel && _previousSecondary != null
                && PalmDistance(candidate, _previousSecondary, aspect) + scale * .15d < rms)
                return double.PositiveInfinity;
            double gate = System.Math.Min(.45d, System.Math.Max(.12d, scale * 1.5d));
            if (rms > gate) return double.PositiveInfinity;
            return rms / scale + (_identityLabel.Length > 0 && !reliableLabel ? .25d : 0d);
        }

        private static readonly int[] PalmIndices = { 0, 5, 9, 13, 17 };
        private static double PalmDistance(CopiedHandObservation a, CopiedHandObservation b, float aspect)
        {
            double sum = 0;
            foreach (int i in PalmIndices)
            {
                double distance = Distance(a.Points[i], b.Points[i], aspect);
                sum += distance * distance;
            }
            return System.Math.Sqrt(sum / PalmIndices.Length);
        }
        private static bool AreDuplicates(CopiedHandObservation a, CopiedHandObservation b, float aspect)
        {
            if (a == null || b == null) return false;
            double scale = System.Math.Max(.025d, (Distance(a.Points[0], a.Points[9], aspect)
                + Distance(b.Points[0], b.Points[9], aspect)) * .5d);
            if (Distance(a.Points[0], b.Points[0], aspect) >= scale * .25d) return false;
            if (a.Handedness.Length > 0 && a.Handedness == b.Handedness
                && PalmDistance(a, b, aspect) < scale * .25d) return true;
            double sum = 0;
            for (int i = 0; i < 21; i++)
            {
                double distance = Distance(a.Points[i], b.Points[i], aspect);
                sum += distance * distance;
            }
            return System.Math.Sqrt(sum / 21d) < scale * .15d;
        }
        private static double Distance(Vector3 a, Vector3 b, float aspect)
        {
            double x = ((double)a.x - b.x) * aspect;
            double y = (double)a.y - b.y;
            return System.Math.Sqrt(x * x + y * y);
        }
        private void ResetIdentity()
        {
            _previousPrimary = null;
            _previousSecondary = null;
            _identityLabel = "";
            _pendingLabel = "";
            _pendingLabelFrames = 0;
            _allMissingSince = -1;
        }
    }

    public class HandLandmarkerRunner : VisionTaskApiRunner<HandLandmarker>
    {
        [SerializeField] private HandLandmarkerResultAnnotationController _handLandmarkerResultAnnotationController;

        private Experimental.TextureFramePool _textureFramePool;

        public readonly HandLandmarkDetectionConfig config = new HandLandmarkDetectionConfig();



        /// <summary>
        /// Copied results for a stable support hand and an optional second hand.
        /// Coordinates match MediaPipe's input image:
        /// x points right, y points down, and z is relative normalized depth.
        /// A result with HasHand=false is a new frame in which no complete hand was found.
        /// </summary>
        public sealed class HandSnapshot
        {
            private readonly Vector3[] _landmarks;
            private readonly Vector3[] _secondLandmarks;
            private readonly long _receivedTicks;

            public bool HasHand => _landmarks != null && _landmarks.Length == 21;
            public int LandmarkCount => _landmarks == null ? 0 : _landmarks.Length;
            public long Sequence { get; }
            public long StreamId { get; }
            public long TimestampMilliseconds { get; }
            public Vector2 PalmCenter { get; }
            // Raw model labels in the same image coordinate system as the landmarks.
            // Do not swap labels here: mirrored input changes both the label and palm axes.
            public string Handedness { get; }
            public float HandednessScore { get; }
            public bool HasSecondHand => _secondLandmarks != null && _secondLandmarks.Length == 21;
            public int SecondLandmarkCount => _secondLandmarks == null ? 0 : _secondLandmarks.Length;
            public string SecondHandedness { get; }
            public float SecondHandednessScore { get; }
            public Vector2 SecondPalmCenter { get; }
            public Vector3 GetSecondLandmark(int index) => _secondLandmarks[index];
            public Vector3 this[int index] => _landmarks[index];
            public double AgeSeconds => (Stopwatch.GetTimestamp() - _receivedTicks) / (double)Stopwatch.Frequency;

            internal HandSnapshot(Vector3[] landmarks, long sequence, long streamId, long timestamp,
                string handedness = "", float handednessScore = 0f,
                Vector3[] secondLandmarks = null, string secondHandedness = "", float secondHandednessScore = 0f)
            {
                _landmarks = landmarks;
                _secondLandmarks = secondLandmarks;
                Sequence = sequence;
                StreamId = streamId;
                TimestampMilliseconds = timestamp;
                _receivedTicks = Stopwatch.GetTimestamp();
                Handedness = HasHand && (handedness == "Left" || handedness == "Right") ? handedness : "";
                HandednessScore = Handedness.Length > 0 && IsFinite(handednessScore)
                    ? System.Math.Max(0f, System.Math.Min(1f, handednessScore)) : 0f;
                SecondHandedness = HasSecondHand && (secondHandedness == "Left" || secondHandedness == "Right") ? secondHandedness : "";
                SecondHandednessScore = SecondHandedness.Length > 0 && IsFinite(secondHandednessScore)
                    ? System.Math.Max(0f, System.Math.Min(1f, secondHandednessScore)) : 0f;
                if (HasHand)
                {
                    Vector3 palm = (landmarks[0] + landmarks[5] + landmarks[9] + landmarks[13] + landmarks[17]) / 5f;
                    PalmCenter = new Vector2(palm.x, palm.y);
                }
                if (HasSecondHand)
                {
                    Vector3 palm = (secondLandmarks[0] + secondLandmarks[5] + secondLandmarks[9] + secondLandmarks[13] + secondLandmarks[17]) / 5f;
                    SecondPalmCenter = new Vector2(palm.x, palm.y);
                }
            }
        }

        private readonly object _handPositionLock = new object();
        private readonly Stopwatch _frameClock = new Stopwatch();
        private HandSnapshot _latestHandSnapshot;
        private long _snapshotSequence;
        private long _streamId;
        private long _minimumResultTimestamp;
        private long _lastFrameTimestamp = -1;
        private int _runGeneration;
        private bool _acceptHandResults;
        private VideoPlayer _sourceVideo;
        private bool _videoLookupAttempted;
        private long _lastVideoFrame = -1;
        private readonly PrimaryHandSelector _primarySelector = new PrimaryHandSelector();
        private float _handImageAspect = 1f;
#if UNITY_EDITOR
        private RenderTexture _recordedUprightTexture;
        private Material _recordedRotationMaterial;
#endif

        /// <summary>
        /// Returns the latest immutable result, including no-hand results. Use Sequence
        /// to process each result once and reset motion history when StreamId changes.
        /// AgeSeconds can be used to reject stalled input. No MediaPipe list escapes its callback.
        /// </summary>
        public bool TryGetLatestHandSnapshot(out HandSnapshot snapshot)
        {
            lock (_handPositionLock)
            {
                snapshot = _latestHandSnapshot;
                return snapshot != null;
            }
        }

        // Keep the original API for existing palm-following components.
        public bool TryGetLastestPalmCenter(out Vector2 position)
        {
            lock (_handPositionLock)
            {
                position = _latestHandSnapshot == null ? Vector2.zero : _latestHandSnapshot.PalmCenter;
                return _latestHandSnapshot != null && _latestHandSnapshot.HasHand && _latestHandSnapshot.AgeSeconds <= 0.3d;
            }
        }

        private bool PublishHandResult(HandLandmarkerResult result, long timestamp, int generation)
        {
            lock (_handPositionLock)
            {
                if (!_acceptHandResults || generation != _runGeneration || timestamp < _minimumResultTimestamp
                    || (_latestHandSnapshot != null && timestamp <= _latestHandSnapshot.TimestampMilliseconds))
                    return false;

                PublishAssociatedHands(CopyNativeHand(result, 0), CopyNativeHand(result, 1), timestamp);
                return true;
            }
        }

        private static CopiedHandObservation CopyNativeHand(HandLandmarkerResult result, int index)
        {
            if (result.handLandmarks == null || result.handLandmarks.Count <= index) return null;
            var landmarks = result.handLandmarks[index].landmarks;
            if (landmarks == null || landmarks.Count != 21) return null;
            var points = new Vector3[21];
            for (int i = 0; i < points.Length; i++)
            {
                var landmark = landmarks[i];
                if (!IsFinite(landmark.x) || !IsFinite(landmark.y) || !IsFinite(landmark.z)) return null;
                points[i] = new Vector3(landmark.x, landmark.y, landmark.z);
            }
            string handedness = "";
            float score = 0f;
            if (result.handedness != null && result.handedness.Count > index)
            {
                var categories = result.handedness[index].categories;
                if (categories != null)
                    foreach (var category in categories)
                        if ((category.categoryName == "Left" || category.categoryName == "Right")
                            && IsFinite(category.score) && category.score > score)
                        {
                            handedness = category.categoryName;
                            score = category.score;
                        }
            }
            return new CopiedHandObservation(points, handedness, score);
        }

        // Called only while holding _handPositionLock, by native callbacks or replay.
        private void PublishAssociatedHands(CopiedHandObservation first, CopiedHandObservation second, long timestamp)
        {
            _primarySelector.Select(first, second, timestamp, _streamId, _handImageAspect, out var primary, out var secondary);
            _latestHandSnapshot = new HandSnapshot(primary?.Points, ++_snapshotSequence, _streamId, timestamp,
                primary?.Handedness ?? "", primary?.Score ?? 0f,
                secondary?.Points, secondary?.Handedness ?? "", secondary?.Score ?? 0f);
        }

        private static bool IsFinite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);

        private long NextFrameTimestamp()
        {
            // Stopwatch.ElapsedMilliseconds is independent of the platform's timer frequency.
            // MediaPipe requires strictly increasing timestamps even when frames share a millisecond.
            long timestamp = System.Math.Max(_frameClock.ElapsedMilliseconds, _lastFrameTimestamp + 1);
            _lastFrameTimestamp = timestamp;
            return timestamp;
        }

        private bool ObserveVideoFrame(ImageSource imageSource, long timestamp)
        {
            if (!(imageSource is VideoSource))
                return true;
            if (_sourceVideo == null && !_videoLookupAttempted)
            {
                // Resolve once by the actual source texture; do not search the scene every frame.
                Texture texture = imageSource.GetCurrentTexture();
                if (texture == null)
                    return false;
                _videoLookupAttempted = true;
                foreach (var candidate in UnityEngine.Object.FindObjectsByType<VideoPlayer>(FindObjectsSortMode.None))
                {
                    if (candidate.texture == texture)
                    {
                        _sourceVideo = candidate;
                        break;
                    }
                }
            }
            if (_sourceVideo == null)
                return true;

            long frame = _sourceVideo.frame;
            if (frame < 0 || frame == _lastVideoFrame)
                return false;
            if (_lastVideoFrame >= 0 && frame < _lastVideoFrame)
            {
                // VideoSource loops. Its last-to-first-frame cut must not become an upward impulse.
                lock (_handPositionLock)
                {
                    _streamId++;
                    _minimumResultTimestamp = timestamp;
                    _latestHandSnapshot = null;
                }
            }
            _lastVideoFrame = frame;
            return true;
        }

        public override void Pause()
        {
            lock (_handPositionLock)
            {
                _acceptHandResults = false;
                _latestHandSnapshot = null;
            }
            base.Pause();
        }

        public override void Resume()
        {
            lock (_handPositionLock)
            {
                _streamId++;
                _minimumResultTimestamp = _lastFrameTimestamp + 1;
                _latestHandSnapshot = null;
                _acceptHandResults = true;
            }
            base.Resume();
        }

        public override void Stop()
        {
            lock (_handPositionLock)
            {
                _acceptHandResults = false;
                _runGeneration++;
                _latestHandSnapshot = null;
            }
            base.Stop();
#if UNITY_EDITOR
            ReleaseRecordedDisplay();
#endif
            _textureFramePool?.Dispose();
            _textureFramePool = null;
            _sourceVideo = null;
            _videoLookupAttempted = false;
            _lastVideoFrame = -1;
            _frameClock.Stop();
        }

        protected override IEnumerator Run()
        {
            int generation;
            lock (_handPositionLock)
            {
                generation = ++_runGeneration;
                _streamId++;
                _minimumResultTimestamp = 0;
                _latestHandSnapshot = null;
                _acceptHandResults = true;
            }
            _frameClock.Restart();
            _lastFrameTimestamp = -1;
            _sourceVideo = null;
            _videoLookupAttempted = false;
            _lastVideoFrame = -1;

#if UNITY_EDITOR
            if (EditorHandRecording.Enabled)
            {
                yield return RunRecordedInput(generation);
                yield break;
            }
#endif

            Debug.Log($"Delegate = {config.Delegate}");
            Debug.Log($"Image Read Mode = {config.ImageReadMode}");
            Debug.Log($"Running Mode = {config.RunningMode}");
            Debug.Log($"NumHands = {config.NumHands}");
            Debug.Log($"MinHandDetectionConfidence = {config.MinHandDetectionConfidence}");
            Debug.Log($"MinHandPresenceConfidence = {config.MinHandPresenceConfidence}");
            Debug.Log($"MinTrackingConfidence = {config.MinTrackingConfidence}");

            yield return AssetLoader.PrepareAssetAsync(config.ModelPath);

            var options = config.GetHandLandmarkerOptions(config.RunningMode == Tasks.Vision.Core.RunningMode.LIVE_STREAM
                ? (outputResult, outputImage, outputTimestamp) => OnHandLandmarkDetectionOutput(outputResult, outputImage, outputTimestamp, generation)
                : null);
            taskApi = HandLandmarker.CreateFromOptions(options, GpuManager.GpuResources);
            var imageSource = ImageSourceProvider.ImageSource;

            yield return imageSource.Play();

            if (!imageSource.isPrepared)
            {
                Debug.LogError("Failed to start ImageSource, exiting...");
                yield break;
            }
            lock (_handPositionLock)
                _handImageAspect = imageSource.textureHeight > 0 ? (float)imageSource.textureWidth / imageSource.textureHeight : 1f;

            // Use RGBA32 as the input format.
            // TODO: When using GpuBuffer, MediaPipe assumes that the input format is BGRA, so maybe the following code needs to be fixed.
            _textureFramePool = new Experimental.TextureFramePool(imageSource.textureWidth, imageSource.textureHeight, TextureFormat.RGBA32, 10);

            // NOTE: The screen will be resized later, keeping the aspect ratio.
            screen.Initialize(imageSource);

            SetupAnnotationController(_handLandmarkerResultAnnotationController, imageSource);

            var transformationOptions = imageSource.GetTransformationOptions();
            var flipHorizontally = transformationOptions.flipHorizontally;
            var flipVertically = transformationOptions.flipVertically;
            var imageProcessingOptions = new Tasks.Vision.Core.ImageProcessingOptions(rotationDegrees: (int)transformationOptions.rotationAngle);

            AsyncGPUReadbackRequest req = default;
            var waitUntilReqDone = new WaitUntil(() => req.done);
            var waitForEndOfFrame = new WaitForEndOfFrame();
            var result = HandLandmarkerResult.Alloc(options.numHands);

            // NOTE: we can share the GL context of the render thread with MediaPipe (for now, only on Android)
            var canUseGpuImage = SystemInfo.graphicsDeviceType == GraphicsDeviceType.OpenGLES3 && GpuManager.GpuResources != null;
            using var glContext = canUseGpuImage ? GpuManager.GetGlContext() : null;

            while (true)
            {
                if (isPaused)
                {
                    yield return new WaitWhile(() => isPaused);
                }

                if (!_textureFramePool.TryGetTextureFrame(out var textureFrame))
                {
                    yield return new WaitForEndOfFrame();
                    continue;
                }

                long timestamp = NextFrameTimestamp();
                if (!ObserveVideoFrame(imageSource, timestamp))
                {
                    // Do not assign fresh timestamps to duplicate video images. That would
                    // exaggerate velocity when the next decoded frame finally arrives.
                    textureFrame.Release();
                    yield return null;
                    continue;
                }

                // Build the input Image
                Image image;
                switch (config.ImageReadMode)
                {
                    case ImageReadMode.GPU:
                        if (!canUseGpuImage)
                        {
                            throw new System.Exception("ImageReadMode.GPU is not supported");
                        }
                        textureFrame.ReadTextureOnGPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
                        image = textureFrame.BuildGPUImage(glContext);
                        // TODO: Currently we wait here for one frame to make sure the texture is fully copied to the TextureFrame before sending it to MediaPipe.
                        // This usually works but is not guaranteed. Find a proper way to do this. See: https://github.com/homuler/MediaPipeUnityPlugin/pull/1311
                        yield return waitForEndOfFrame;
                        break;
                    case ImageReadMode.CPU:
                        yield return waitForEndOfFrame;
                        textureFrame.ReadTextureOnCPU(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
                        image = textureFrame.BuildCPUImage();
                        textureFrame.Release();
                        break;
                    case ImageReadMode.CPUAsync:
                    default:
                        req = textureFrame.ReadTextureAsync(imageSource.GetCurrentTexture(), flipHorizontally, flipVertically);
                        yield return waitUntilReqDone;

                        if (req.hasError)
                        {
                            Debug.LogWarning($"Failed to read texture from the image source");
                            textureFrame.Release();
                            PublishHandResult(default, timestamp, generation);
                            continue;
                        }
                        image = textureFrame.BuildCPUImage();
                        textureFrame.Release();
                        break;
                }

                if (_sourceVideo != null && _lastVideoFrame >= 0 && _sourceVideo.frame >= 0
                    && _sourceVideo.frame < _lastVideoFrame)
                {
                    // A readback can span the loop boundary. Discard that ambiguous frame.
                    ObserveVideoFrame(imageSource, NextFrameTimestamp());
                    image.Dispose();
                    continue;
                }

                switch (taskApi.runningMode)
                {
                    case Tasks.Vision.Core.RunningMode.IMAGE:
                        if (taskApi.TryDetect(image, imageProcessingOptions, ref result))
                        {
                            PublishHandResult(result, timestamp, generation);
                            _handLandmarkerResultAnnotationController.DrawNow(result);
                        }
                        else
                        {
                            PublishHandResult(default, timestamp, generation);
                            _handLandmarkerResultAnnotationController.DrawNow(default);
                        }
                        break;
                    case Tasks.Vision.Core.RunningMode.VIDEO:
                        if (taskApi.TryDetectForVideo(image, timestamp, imageProcessingOptions, ref result))
                        {
                            PublishHandResult(result, timestamp, generation);
                            _handLandmarkerResultAnnotationController.DrawNow(result);
                        }
                        else
                        {
                            PublishHandResult(default, timestamp, generation);
                            _handLandmarkerResultAnnotationController.DrawNow(default);
                        }
                        break;
                    case Tasks.Vision.Core.RunningMode.LIVE_STREAM:
                        taskApi.DetectAsync(image, timestamp, imageProcessingOptions);
                        break;
                }
            }
        }

#if UNITY_EDITOR
        private IEnumerator RunRecordedInput(int generation)
        {
            var source = ImageSourceProvider.ImageSource;
            if (!EditorHandRecording.TryResolve(source, out var recording, out var error))
            {
                Debug.LogError(error);
                yield break;
            }
            yield return source.Play();
            if (!source.isPrepared)
            {
                Debug.LogError("Nagranie: nie udało się otworzyć wybranego filmu lub zdjęcia.");
                yield break;
            }
            lock (_handPositionLock) _handImageAspect = (float)recording.width / recording.height;
            bool isVideo = source is VideoSource;
            if (isVideo)
                yield return new WaitUntil(() => source.GetCurrentTexture() != null);
            try
            {
                screen.Initialize(source);
                if (source is StaticImageSource)
                    screen.Resize(recording.width, recording.height);
                if (isVideo)
                {
                    Texture raw = source.GetCurrentTexture();
                    bool upright = raw.width == recording.width && raw.height == recording.height;
                    bool swapped = raw.width == recording.height && raw.height == recording.width;
                    if (!upright && !swapped)
                    {
                        Debug.LogError($"Nagranie: nieznana orientacja filmu ({raw.width}×{raw.height}, oczekiwano {recording.width}×{recording.height}). Sprawdź import filmu i ponownie przygotuj zapis punktów.");
                        yield break;
                    }
                    if (!upright && swapped)
                    {
                        var shader = Shader.Find("Hidden/PawsOnHand/ObrotNagrania");
                        if (shader == null)
                            shader = UnityEditor.AssetDatabase.LoadAssetAtPath<Shader>("Assets/PawsOnHand_Kotek/Gesty/KotekObrotNagrania.shader");
                        if (shader == null || !shader.isSupported)
                        {
                            Debug.LogError("Nagranie: brak shadera KotekObrotNagrania do poprawnego wyświetlenia pionowego filmu.");
                            yield break;
                        }
                        _recordedRotationMaterial = new Material(shader) { hideFlags = HideFlags.HideAndDontSave };
                        _recordedUprightTexture = new RenderTexture(recording.width, recording.height, 0)
                        {
                            name = "Nagranie pionowo",
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        _recordedUprightTexture.Create();
                        Graphics.Blit(raw, _recordedUprightTexture, _recordedRotationMaterial);
                        screen.texture = _recordedUprightTexture;
                        screen.Resize(recording.width, recording.height);
                        Debug.Log("Nagranie: obrócono obraz filmu o 90° zgodnie z pionowymi pomiarami dłoni.");
                    }
                }
                Debug.Log($"Nagranie: {recording.sourceFile}, {recording.frames.Length} pomiarów dłoni zsynchronizowanych z obrazem.");

                int lastIndex = -1;
                long lastStream = -1;
                double lastPhotoUpdate = -1;
                while (true)
                {
                    if (isPaused)
                        yield return new WaitWhile(() => isPaused);

                    long clockTimestamp = NextFrameTimestamp();
                    if (isVideo && !ObserveVideoFrame(source, clockTimestamp))
                    {
                        yield return null;
                        continue;
                    }
                    if (isVideo && _sourceVideo == null)
                    {
                        Debug.LogError("Nagranie: nie znaleziono odtwarzacza wybranego filmu. Zatrzymaj i ponownie uruchom Play.");
                        yield break;
                    }
                    if (_recordedUprightTexture != null)
                        Graphics.Blit(source.GetCurrentTexture(), _recordedUprightTexture, _recordedRotationMaterial);
                    int index = isVideo ? recording.FrameAt(_sourceVideo.time) : 0;
                    long stream;
                    lock (_handPositionLock) stream = _streamId;
                    // Repeating the photo keeps the same measured pose fresh, as live IMAGE
                    // inference would. Video samples are emitted once at their measured time.
                    bool photoDue = !isVideo && clockTimestamp - lastPhotoUpdate >= 50;
                    if (index != lastIndex || stream != lastStream || photoDue)
                    {
                        var frame = recording.frames[index];
                        long timestamp = isVideo ? (long)System.Math.Round(frame.time * 1000d) : clockTimestamp;
                        PublishRecordedFrame(frame, timestamp, generation);
                        lastIndex = index;
                        lastStream = stream;
                        lastPhotoUpdate = clockTimestamp;
                    }
                    yield return null;
                }
            }
            finally
            {
                ReleaseRecordedDisplay();
            }
        }

        private void ReleaseRecordedDisplay()
        {
            if (_recordedUprightTexture != null)
            {
                if (screen != null && screen.texture == _recordedUprightTexture)
                    screen.texture = null;
                _recordedUprightTexture.Release();
                Destroy(_recordedUprightTexture);
                _recordedUprightTexture = null;
            }
            if (_recordedRotationMaterial != null)
            {
                Destroy(_recordedRotationMaterial);
                _recordedRotationMaterial = null;
            }
        }

        private void PublishRecordedFrame(EditorHandRecording.Frame frame, long timestamp, int generation)
        {
            lock (_handPositionLock)
            {
                if (!_acceptHandResults || generation != _runGeneration) return;
                CopiedHandObservation first, second = null;
                if (frame.hands == null)
                    first = CopyRecordedHand(frame.points, frame.handedness);
                else
                {
                    first = frame.hands.Length > 0 && frame.hands[0] != null
                        ? CopyRecordedHand(frame.hands[0].points, frame.hands[0].handedness) : null;
                    if (frame.hands.Length > 1 && frame.hands[1] != null)
                        second = CopyRecordedHand(frame.hands[1].points, frame.hands[1].handedness);
                }
                PublishAssociatedHands(first, second, timestamp);
            }
        }

        private static CopiedHandObservation CopyRecordedHand(Vector3[] points, EditorHandRecording.HandCategory[] categories)
        {
            if (points == null || points.Length != 21) return null;
            foreach (var point in points)
                if (!IsFinite(point.x) || !IsFinite(point.y) || !IsFinite(point.z)) return null;
            string handedness = "";
            float score = 0f;
            if (categories != null)
                foreach (var category in categories)
                    if (category != null && (category.categoryName == "Left" || category.categoryName == "Right")
                        && IsFinite(category.score) && category.score > score)
                    {
                        handedness = category.categoryName;
                        score = category.score;
                    }
            return new CopiedHandObservation((Vector3[])points.Clone(), handedness, score);
        }
#endif

        private void OnHandLandmarkDetectionOutput(HandLandmarkerResult result, Image image, long timestamp, int generation)
        {
            if (PublishHandResult(result, timestamp, generation))
                _handLandmarkerResultAnnotationController.DrawLater(result);
        }
    }
}
