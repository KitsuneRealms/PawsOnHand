using UnityEngine;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

// The anchor is a small coordinate system on the palm: Y is its normal,
// Z runs from the wrist toward the fingers. The cat keeps its authored rotation.
public class BunnyHandTracking : MonoBehaviour
{
    [SerializeField] private HandLandmarkerRunner handLandmarkerRunner;
    [SerializeField] private Camera targetCamera;
    [SerializeField] private RectTransform cameraImageRect;
    [SerializeField] private Canvas canvas;
    [SerializeField] private GameObject bunnyVisual;
    [SerializeField] private float distanceFromCamera = 1f;
    [SerializeField] private float smoothing = 20f;
    [SerializeField] private float rotationSmoothing = 14f;
    [SerializeField] private float scaleSmoothing = 12f;
    [SerializeField] private float maximumTurnSpeed = 540f;
    [SerializeField, Range(.2f, .8f)] private float pawWidthToPalmWidth = .45f;
    // Four-paw footprint in the imported prefab at its authored scene scale.
    [SerializeField] private float referencePawWidth = .08651f;

    private readonly Vector3[] corners = new Vector3[4];
    private bool hiddenByGesture, wasTracked, hasHandedness, rightHand;
    private int pendingHandFrames;
    private long lastSequence = -1, streamId = -1;
    private Vector3 targetPosition, baseVisualScale;
    private Quaternion targetRotation;
    private float targetScale = 1f, currentScale = 1f;
    private float lastValidPoseTime = -100f;
    private bool latestPoseValid;
    private Camera uiCamera;
    private float worldImageWidth;

    public HandLandmarkerRunner Runner => handLandmarkerRunner;
    public GameObject Visual => bunnyVisual;
    public Camera TargetCamera => targetCamera;
    public RectTransform ImageRect => cameraImageRect;
    public Canvas ImageCanvas => canvas;
    public bool HasPalmPose => wasTracked;
    public float PalmScale => currentScale;
    public Vector3 PalmNormal => transform.up;
    public void SetHiddenByGesture(bool hidden) => hiddenByGesture = hidden;

    private void Start()
    {
        baseVisualScale = bunnyVisual.transform.localScale;
        bunnyVisual.SetActive(false);
    }

    private void Update()
    {
        if (!handLandmarkerRunner.TryGetLatestHandSnapshot(out var hand) || hand.AgeSeconds > .3d)
        {
            LoseHand();
            return;
        }

        if (streamId != hand.StreamId)
        {
            LoseHand();
            streamId = hand.StreamId;
        }

        if (!hand.HasHand)
        {
            // A foreground stroking hand can briefly hide the support palm.
            // Keep the last pose for a short gap without transferring the cat,
            // disabling its animation, or accepting a stale camera stream.
            HoldLastPoseOrLose();
            return;
        }

        if (hand.Sequence != lastSequence)
        {
            lastSequence = hand.Sequence;
            UpdateHandedness(hand);
            cameraImageRect.GetWorldCorners(corners);
            uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
            worldImageWidth = Vector3.Distance(ImagePoint(0f, .5f), ImagePoint(1f, .5f));

            Vector3 wrist = LandmarkPoint(hand[0], hand[0].z);
            Vector3 index = LandmarkPoint(hand[5], hand[0].z);
            Vector3 middle = LandmarkPoint(hand[9], hand[0].z);
            Vector3 pinky = LandmarkPoint(hand[17], hand[0].z);
            latestPoseValid = PalmPoseGeometry.TryCalculate(wrist, index, middle, pinky,
                rightHand, out var candidateRotation, out float palmWidth);
            if (!latestPoseValid)
            {
                HoldLastPoseOrLose();
                return;
            }

            // An uncertain Left/Right label must not hide an otherwise valid
            // palm. Only on first acquisition, choose its visible side. After
            // that, preserve normal continuity even when the label changes;
            // a continuously turning palm can still face away from the camera.
            if (wasTracked || !hasHandedness)
            {
                Vector3 referenceNormal = wasTracked
                    ? targetRotation * Vector3.up : -targetCamera.transform.forward;
                if (Vector3.Dot(candidateRotation * Vector3.up, referenceNormal) < 0f)
                    candidateRotation = Quaternion.LookRotation(candidateRotation * Vector3.forward,
                        -(candidateRotation * Vector3.up));
            }
            targetRotation = candidateRotation;

            // Use the same screen-space center as the gesture detector. Relative
            // depth shapes the palm plane, without inventing absolute AR depth.
            targetPosition = ImagePoint(hand.PalmCenter.x, hand.PalmCenter.y);
            lastValidPoseTime = Time.unscaledTime;
            targetScale = Mathf.Clamp(palmWidth * pawWidthToPalmWidth / Mathf.Max(.001f, referencePawWidth), .15f, 4f);
            if (!wasTracked)
            {
                transform.SetPositionAndRotation(targetPosition, targetRotation);
                currentScale = targetScale;
                wasTracked = true;
            }
        }

        if (!latestPoseValid)
        {
            HoldLastPoseOrLose();
            return;
        }
        if (!wasTracked) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, .1f);
        transform.position = Vector3.Lerp(transform.position, targetPosition, 1f - Mathf.Exp(-smoothing * dt));
        Quaternion smoothed = Quaternion.Slerp(transform.rotation, targetRotation, 1f - Mathf.Exp(-rotationSmoothing * dt));
        transform.rotation = Quaternion.RotateTowards(transform.rotation, smoothed, maximumTurnSpeed * dt);
        currentScale = Mathf.Lerp(currentScale, targetScale, 1f - Mathf.Exp(-scaleSmoothing * dt));
        bunnyVisual.transform.localScale = baseVisualScale * currentScale;
        bunnyVisual.SetActive(!hiddenByGesture);
    }

    private Vector3 ImagePoint(float x, float y)
    {
        Vector3 bottom = Vector3.LerpUnclamped(corners[0], corners[3], x);
        Vector3 top = Vector3.LerpUnclamped(corners[1], corners[2], x);
        Vector3 uiPoint = Vector3.LerpUnclamped(bottom, top, 1f - y);
        Vector2 screen = RectTransformUtility.WorldToScreenPoint(uiCamera, uiPoint);
        return targetCamera.ScreenToWorldPoint(new Vector3(screen.x, screen.y, distanceFromCamera));
    }

    private Vector3 LandmarkPoint(Vector3 point, float wristDepth)
    {
        // MediaPipe z has the scale of normalized x and points away from camera.
        return ImagePoint(point.x, point.y) + targetCamera.transform.forward * ((point.z - wristDepth) * worldImageWidth);
    }

    private void UpdateHandedness(HandLandmarkerRunner.HandSnapshot hand)
    {
        if (hand.HandednessScore < .75f || string.IsNullOrEmpty(hand.Handedness))
        {
            pendingHandFrames = 0;
            return;
        }
        bool observedRight = hand.Handedness == "Right";
        if (!hasHandedness)
        {
            rightHand = observedRight;
            hasHandedness = true;
        }
        if (observedRight == rightHand) pendingHandFrames = 0;
        else if (++pendingHandFrames >= 3)
        {
            rightHand = observedRight;
            pendingHandFrames = 0;
        }
    }

    private void LoseHand()
    {
        bunnyVisual.SetActive(false);
        wasTracked = false;
        latestPoseValid = false;
        hasHandedness = false;
        pendingHandFrames = 0;
        lastSequence = -1;
    }

    private void HoldLastPoseOrLose()
    {
        if (wasTracked && Time.unscaledTime - lastValidPoseTime <= .25f)
            bunnyVisual.SetActive(!hiddenByGesture);
        else LoseHand();
    }
}
