using UnityEngine;
using TMPro;
using UnityEngine.UI;

public class RouteHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DrivingRouteManager route;
    [SerializeField] private Camera cam;

    [Header("UI")]
    [SerializeField] private TMP_Text checkpointText;
    [SerializeField] private RectTransform arrowRect;   // UI arrow (Image or TMP)
    [SerializeField] private Canvas canvas;

    [Header("Arrow Behaviour")]
    [Tooltip("If the checkpoint is behind camera, arrow will still point toward it.")]
    [SerializeField] private bool showWhenBehind = true;

    [Tooltip("Padding from the screen edge when clamping arrow position.")]
    [SerializeField] private float edgePadding = 60f;

    [Tooltip("Rotate arrow so it points to the checkpoint.")]
    [SerializeField] private bool rotateArrow = true;

    void Awake()
    {
        if (!cam) cam = Camera.main;
        if (!canvas) canvas = GetComponentInParent<Canvas>();
    }

    void Update()
    {
        if (!route || !cam)
            return;

        UpdateCheckpointText();
        UpdateArrow();
    }

    void UpdateCheckpointText()
    {
        if (!checkpointText) return;

        int total = route.TotalCheckpoints;
        int currentHuman = Mathf.Clamp(route.CurrentIndex + 1, 0, total);

        if (route.Finished)
            checkpointText.text = $"Finished ({total}/{total})";
        else
            checkpointText.text = $"Checkpoint {currentHuman}/{total}";
    }

    void UpdateArrow()
    {
        if (!arrowRect) return;

        var cp = route.CurrentCheckpoint;
        if (cp == null)
        {
            arrowRect.gameObject.SetActive(false);
            return;
        }

        arrowRect.gameObject.SetActive(true);

        Vector3 worldPos = cp.transform.position;
        Vector3 screenPos = cam.WorldToScreenPoint(worldPos);

        bool behind = screenPos.z < 0.05f;

        Vector2 screenCenter = new Vector2(Screen.width * 0.5f, Screen.height * 0.5f);

        bool onScreen =
            !behind &&
            screenPos.x >= 0f && screenPos.x <= Screen.width &&
            screenPos.y >= 0f && screenPos.y <= Screen.height;

        Vector2 finalScreenPos;
        Vector2 dir = ((Vector2)screenPos - screenCenter).normalized;

        if (behind)
            dir = -dir;

        if (onScreen)
        {
            // Position arrow slightly above checkpoint
            finalScreenPos = new Vector2(screenPos.x, screenPos.y + 40f);

            // Always point DOWN when checkpoint visible
            arrowRect.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }
        else
        {
            // Off-screen: clamp to edge
            finalScreenPos = ClampToScreenEdge(screenCenter, dir);

            // Rotate to face target direction
            if (rotateArrow)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                arrowRect.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        // Convert to canvas space
        RectTransform canvasRect = canvas.GetComponent<RectTransform>();
        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            finalScreenPos,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam,
            out Vector2 localPoint
        );

        arrowRect.anchoredPosition = localPoint;
    }

    Vector2 ClampToScreenEdge(Vector2 center, Vector2 dir)
    {
        float left = edgePadding;
        float right = Screen.width - edgePadding;
        float bottom = edgePadding;
        float top = Screen.height - edgePadding;

        // Find intersection with padded screen bounds
        float tMax = float.PositiveInfinity;

        if (dir.x > 0.001f) tMax = Mathf.Min(tMax, (right - center.x) / dir.x);
        else if (dir.x < -0.001f) tMax = Mathf.Min(tMax, (left - center.x) / dir.x);

        if (dir.y > 0.001f) tMax = Mathf.Min(tMax, (top - center.y) / dir.y);
        else if (dir.y < -0.001f) tMax = Mathf.Min(tMax, (bottom - center.y) / dir.y);

        if (float.IsInfinity(tMax)) tMax = 0f;

        Vector2 p = center + dir * tMax;

        p.x = Mathf.Clamp(p.x, left, right);
        p.y = Mathf.Clamp(p.y, bottom, top);

        return p;
    }

    void TryPick(Vector2 center, Vector2 dir, float t, float bound, bool vertical, ref float bestT)
    {
        if (t <= 0f) return;

        Vector2 p = center + dir * t;

        float left = edgePadding;
        float right = Screen.width - edgePadding;
        float bottom = edgePadding;
        float top = Screen.height - edgePadding;

        bool inside = p.x >= left && p.x <= right && p.y >= bottom && p.y <= top;
        if (!inside) return;

        if (t < bestT)
            bestT = t;
    }
}