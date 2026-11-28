using UnityEngine;

public static class KotekWspolrzedneObrazu
{
    private static Camera KameraUI(BunnyHandTracking tracking) => tracking.ImageCanvas.renderMode == RenderMode.ScreenSpaceOverlay
        ? null : tracking.ImageCanvas.worldCamera;

    public static Vector2 NaEkran(BunnyHandTracking tracking, Vector2 point)
    {
        Rect r = tracking.ImageRect.rect;
        Vector3 world = tracking.ImageRect.TransformPoint(new Vector3(r.xMin + point.x * r.width, r.yMax - point.y * r.height, 0));
        return RectTransformUtility.WorldToScreenPoint(KameraUI(tracking), world);
    }

    public static Vector2 DoObrazu(BunnyHandTracking tracking, Vector2 screen)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(tracking.ImageRect, screen, KameraUI(tracking), out var local);
        Rect r = tracking.ImageRect.rect;
        return new Vector2((local.x - r.xMin) / r.width, (r.yMax - local.y) / r.height);
    }

    public static Rect ObszarKotka(BunnyHandTracking tracking, KotekAnimacje cat)
    {
        Vector2 min = new Vector2(float.PositiveInfinity, float.PositiveInfinity);
        Vector2 max = new Vector2(float.NegativeInfinity, float.NegativeInfinity);
        foreach (var renderer in cat.GetComponentsInChildren<Renderer>())
        {
            Bounds b = renderer.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 point = b.center + Vector3.Scale(b.extents,
                    new Vector3((i & 1) == 0 ? -1 : 1, (i & 2) == 0 ? -1 : 1, (i & 4) == 0 ? -1 : 1));
                Vector2 image = DoObrazu(tracking, tracking.TargetCamera.WorldToScreenPoint(point));
                min = Vector2.Min(min, image); max = Vector2.Max(max, image);
            }
        }
        return Rect.MinMaxRect(min.x, min.y, max.x, max.y);
    }
}
