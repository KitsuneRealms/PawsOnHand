// Copyright (c) 2023 homuler
//
// Use of this source code is governed by an MIT-style
// license that can be found in the LICENSE file or at
// https://opensource.org/licenses/MIT.

using Mediapipe.Tasks.Vision.HandLandmarker;

namespace Mediapipe.Unity.Sample.HandLandmarkDetection
{
  public class HandLandmarkDetectionConfig
  {
    public Tasks.Core.BaseOptions.Delegate Delegate { get; set; } =
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN || UNITY_EDITOR_OSX || UNITY_STANDALONE_OSX
      Tasks.Core.BaseOptions.Delegate.CPU;
#else
    Tasks.Core.BaseOptions.Delegate.GPU;
#endif

    public ImageReadMode ImageReadMode { get; set; } = ImageReadMode.CPUAsync;

    public Tasks.Vision.Core.RunningMode RunningMode { get; set; } = Tasks.Vision.Core.RunningMode.LIVE_STREAM;

    public int NumHands { get; set; } = 2;
    public float MinHandDetectionConfidence { get; set; } = 0.25f;
    public float MinHandPresenceConfidence { get; set; } = 0.3f;
    public float MinTrackingConfidence { get; set; } = 0.5f;
    public string ModelPath => "hand_landmarker.bytes";

    public HandLandmarkerOptions GetHandLandmarkerOptions(HandLandmarkerOptions.ResultCallback resultCallback = null)
    {
      Tasks.Core.BaseOptions baseOptions;
#if UNITY_EDITOR_WIN || UNITY_STANDALONE_WIN
      // Use the path registered by PrepareAssetAsync, including its cache location.
      // .NET handles Unicode paths; the native Windows model reader may not.
      if (!ResourceUtil.TryGetFilePath(ModelPath, out var modelFile))
        throw new System.InvalidOperationException("Najpierw przygotuj model rozpoznawania dloni: " + ModelPath);
      var modelBytes = System.IO.File.ReadAllBytes(modelFile);
      if (modelBytes.Length == 0)
        throw new System.IO.InvalidDataException("Model rozpoznawania dloni jest pusty: " + modelFile);
      baseOptions = new Tasks.Core.BaseOptions(Delegate, modelAssetBuffer: modelBytes);
#else
      baseOptions = new Tasks.Core.BaseOptions(Delegate, modelAssetPath: ModelPath);
#endif
      return new HandLandmarkerOptions(
        baseOptions,
        runningMode: RunningMode,
        numHands: NumHands,
        minHandDetectionConfidence: MinHandDetectionConfidence,
        minHandPresenceConfidence: MinHandPresenceConfidence,
        minTrackingConfidence: MinTrackingConfidence,
        resultCallback: resultCallback
      );
    }
  }
}
