using UnityEngine;
using Mediapipe.Unity.Sample.HandLandmarkDetection;

public class BunnyHandTracking : MonoBehaviour
{
    [SerializeField] private HandLandmarkerRunner handLandmarkerRunner; //info o wykrytej dloni z media pipe
    [SerializeField] private Camera targetCamera; //kamera do pobrania info o pozycji modelu 
    [SerializeField] private RectTransform cameraImageRect; // obszar wyswietlnay = obraz z kamery
    [SerializeField] private Canvas canvas;                
    [SerializeField] private GameObject bunnyVisual;

    [SerializeField] private float distanceFromCamera = 1f;
    [SerializeField] private float smoothing = 20f;

    private readonly Vector3[] corners = new Vector3[4]; // potrzbne do przeliczenia pozycji dloni na pozycje w interf unity


    // uwstawia pozycje lokalna kolika na zero - inaczej wylatuje poza ekran interfejsu mediapipe
    // krolik pojawia sie dopiero po wkryciu dloni
    private void Start()
    {
        bunnyVisual.SetActive(false);
        bunnyVisual.transform.localPosition = Vector3.zero;
    }

    private void Update()
    {
        // ukrywa model kiedy nie wykrywa dloni

        if (!handLandmarkerRunner.TryGetLastestPalmCenter(out Vector2 palm)) //vector do zapisywania wspolrzednych dloni x i y
        {

            bunnyVisual.SetActive(false);
            return;
         }

        // pozycjonowanie wzgledem osi Y bo jest odwrocona w tej bibliotece wzgkedem interfejsu unity

        float u = palm.x;

        float v = 1f - palm.y;



        // pobreanie naroznikow obrazu kamery .. przeliczanie pozycji dloni
        cameraImageRect.GetWorldCorners(corners); // 0 = bottom-left, 1 = top-left, 2 = top-right, 3 = bottom-right
        Vector3 bottom = Vector3.Lerp(corners[0], corners[3], u);
        Vector3 top = Vector3.Lerp(corners[1], corners[2], u);
        Vector3 uiPoint = Vector3.Lerp(bottom, top, v);

        // UI point -> screen point -> 3D world point / przeliczanie pozycji UI na wspolrzednie ekranu

        Camera uiCamera = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;

        Vector2 screenPoint = RectTransformUtility.WorldToScreenPoint(uiCamera, uiPoint);
        Vector3 target = targetCamera.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, distanceFromCamera));

        // pojawiajacy sie model i jego smooth przesuwanie sie po interpolacji
        if (!bunnyVisual.activeSelf)
        {
            transform.position = target;
            bunnyVisual.SetActive(true);
        } else
            {
                transform.position = Vector3.Lerp(
                    transform.position, target, 1f - Mathf.Exp(-smoothing * Time.deltaTime));
            }
    }
}