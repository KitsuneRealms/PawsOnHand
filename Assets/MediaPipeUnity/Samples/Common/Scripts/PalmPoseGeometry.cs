using UnityEngine;

/// <summary>Builds a palm pose from landmarks already reconstructed in world space.</summary>
public static class PalmPoseGeometry
{
    public static bool TryCalculate(Vector3 wrist, Vector3 index, Vector3 middle, Vector3 pinky,
        bool rightHand, out Quaternion rotation, out float palmWidth)
    {
        rotation = Quaternion.identity;
        palmWidth = 0f;
        if (!Finite(wrist) || !Finite(index) || !Finite(middle) || !Finite(pinky))
            return false;

        Vector3 across = index - pinky;
        Vector3 forward = middle - wrist;
        float width = across.magnitude;
        float length = forward.magnitude;
        if (!Finite(width) || !Finite(length) || width <= 1e-5f || length <= 1e-5f)
            return false;

        // Unit inputs make the degeneracy threshold independent of hand size.
        Vector3 normal = Vector3.Cross(across / width, forward / length);
        float normalLength = normal.magnitude;
        if (!Finite(normalLength) || normalLength <= 1e-3f)
            return false;
        normal /= normalLength;
        // rightHand refers to the raw MediaPipe category, before mirror-name correction.
        if (rightHand) normal = -normal;

        forward = Vector3.ProjectOnPlane(forward / length, normal).normalized;
        if (!Finite(forward) || forward.sqrMagnitude < 0.99f)
            return false;
        Quaternion candidate = Quaternion.LookRotation(forward, normal);
        if (!Finite(candidate.x) || !Finite(candidate.y) || !Finite(candidate.z) || !Finite(candidate.w))
            return false;

        rotation = candidate;
        palmWidth = width;
        return true;
    }

    private static bool Finite(Vector3 value) => Finite(value.x) && Finite(value.y) && Finite(value.z);
    private static bool Finite(float value) => !float.IsNaN(value) && !float.IsInfinity(value);
}
