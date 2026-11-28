using UnityEngine;
using UnityEngine.Rendering;

// A fixed contact patch on the palm plane. The animated cat is a sibling,
// so jumping does not drag the shadow upwards or change the cat's pivot.
[DisallowMultipleComponent]
[RequireComponent(typeof(BunnyHandTracking))]
public sealed class KotekCienDloni : MonoBehaviour
{
    [SerializeField] private Material materialCienia;
    [SerializeField, Min(.001f)] private float szerokoscLap = .0865f;
    [SerializeField, Min(.001f)] private float dlugoscLap = .123f;
    [SerializeField, Range(1f, 2f)] private float miekkiMargines = 1.2f;
    [SerializeField, Min(0f)] private float wysokoscNadDlonia = .0005f;

    private GameObject obiektCienia;
    private Mesh siatkaCienia;
    private MeshRenderer rendererCienia;

    // Lets effects that measure the animal's bounds exclude its ground shadow.
    public Renderer ShadowRenderer => rendererCienia;

    private void Awake()
    {
        var sledzenie = GetComponent<BunnyHandTracking>();
        if (sledzenie.Visual == null || materialCienia == null)
        {
            Debug.LogWarning("KotekCienDloni: przypisz obiekt kotka i material cienia.", this);
            return;
        }

        float polSzerokosci = Mathf.Max(.001f, szerokoscLap) * Mathf.Max(1f, miekkiMargines) * .5f;
        float polDlugosci = Mathf.Max(.001f, dlugoscLap) * Mathf.Max(1f, miekkiMargines) * .5f;
        siatkaCienia = new Mesh { name = "KotekCienDloni_RuntimeMesh", hideFlags = HideFlags.DontSave };
        siatkaCienia.vertices = new[]
        {
            new Vector3(-polSzerokosci, 0, -polDlugosci),
            new Vector3(-polSzerokosci, 0, polDlugosci),
            new Vector3(polSzerokosci, 0, polDlugosci),
            new Vector3(polSzerokosci, 0, -polDlugosci)
        };
        siatkaCienia.uv = new[] { Vector2.zero, Vector2.up, Vector2.one, Vector2.right };
        siatkaCienia.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
        siatkaCienia.triangles = new[] { 0, 1, 2, 0, 2, 3 };
        siatkaCienia.RecalculateBounds();

        obiektCienia = new GameObject("Cien kontaktowy kotka") { hideFlags = HideFlags.DontSave };
        obiektCienia.transform.SetParent(sledzenie.Visual.transform, false);
        obiektCienia.transform.localPosition = new Vector3(0, Mathf.Max(0, wysokoscNadDlonia), 0);
        obiektCienia.AddComponent<MeshFilter>().sharedMesh = siatkaCienia;
        rendererCienia = obiektCienia.AddComponent<MeshRenderer>();
        rendererCienia.sharedMaterial = materialCienia;
        rendererCienia.shadowCastingMode = ShadowCastingMode.Off;
        rendererCienia.receiveShadows = false;
        rendererCienia.lightProbeUsage = LightProbeUsage.Off;
        rendererCienia.reflectionProbeUsage = ReflectionProbeUsage.Off;
        rendererCienia.motionVectorGenerationMode = MotionVectorGenerationMode.ForceNoMotion;
    }

    private void OnEnable()
    {
        if (rendererCienia != null) rendererCienia.enabled = true;
    }

    private void OnDisable()
    {
        if (rendererCienia != null) rendererCienia.enabled = false;
    }

    private void OnDestroy()
    {
        Release(obiektCienia);
        Release(siatkaCienia);
        obiektCienia = null;
        siatkaCienia = null;
        rendererCienia = null;
    }

    private static void Release(Object value)
    {
        if (value == null) return;
        if (Application.isPlaying) Destroy(value);
        else DestroyImmediate(value);
    }
}
