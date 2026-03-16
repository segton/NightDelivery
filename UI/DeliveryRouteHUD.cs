using UnityEngine;
using TMPro;
using Barmetler.RoadSystem;

public class DeliveryRouteHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private DeliveryDayRouteManager routeManager;
    [SerializeField] private TruckRoadSystemNavigator navigator;
    [SerializeField] private Camera cam;
    [SerializeField] private Transform truck;

    [Header("UI")]
    [SerializeField] private TMP_Text checkpointText;

    [SerializeField] private RectTransform arrowContainer;
    [SerializeField] private RectTransform arrowImage;
    [SerializeField] private TMP_Text distanceText;       // optional: straight-line distance under arrow
    [SerializeField] private TMP_Text routeDistanceText;  // road distance under checkpoint text

    [SerializeField] private Canvas canvas;

    [Header("Arrow Behaviour")]
    [SerializeField] private bool showWhenBehind = true;
    [SerializeField] private float edgePadding = 60f;
    [SerializeField] private bool rotateArrow = true;
    [SerializeField] private float visibleYOffset = 40f;

    private void Awake()
    {
        if (!cam)
            cam = Camera.main;

        if (!canvas)
            canvas = GetComponentInParent<Canvas>();
    }

    private void Update()
    {
        if (!routeManager || !cam)
            return;

        UpdateCheckpointText();
        UpdateArrow();
        UpdateDistance();
        UpdateRouteDistance();
    }

    void UpdateCheckpointText()
    {
        if (!checkpointText)
            return;

        var current = routeManager.CurrentTarget;

        if (routeManager.RouteFinished)
        {
            checkpointText.text = $"Day {routeManager.CurrentDay} Complete";
            return;
        }

        if (current == null)
        {
            checkpointText.text = "No Destination";
            return;
        }

        int currentStop = routeManager.DeliveriesCompletedThisNight + 1;
        int totalStops = routeManager.DeliveriesRequiredThisNight + 1;

        if (current.IsGarageReturnPoint)
            checkpointText.text = $"Return to Garage ({totalStops}/{totalStops})";
        else
            checkpointText.text = $"Stop {currentStop}/{totalStops}";
    }

    void UpdateArrow()
    {
        if (!arrowContainer || !arrowImage)
            return;

        var current = routeManager.CurrentTarget;

        if (current == null)
        {
            arrowContainer.gameObject.SetActive(false);
            return;
        }

        arrowContainer.gameObject.SetActive(true);

        Vector3 worldPos = current.transform.position;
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
            finalScreenPos = new Vector2(screenPos.x, screenPos.y + visibleYOffset);
            arrowImage.localRotation = Quaternion.Euler(0f, 0f, 180f);
        }
        else
        {
            if (!showWhenBehind && behind)
            {
                arrowContainer.gameObject.SetActive(false);
                return;
            }

            finalScreenPos = ClampToScreenEdge(screenCenter, dir);

            if (rotateArrow)
            {
                float angle = Mathf.Atan2(dir.y, dir.x) * Mathf.Rad2Deg - 90f;
                arrowImage.localRotation = Quaternion.Euler(0f, 0f, angle);
            }
        }

        RectTransform canvasRect = canvas.GetComponent<RectTransform>();

        RectTransformUtility.ScreenPointToLocalPointInRectangle(
            canvasRect,
            finalScreenPos,
            canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : cam,
            out Vector2 localPoint
        );

        arrowContainer.anchoredPosition = localPoint;
    }

    void UpdateDistance()
    {
        if (!distanceText || !truck)
            return;

        var target = routeManager.CurrentTarget;

        if (target == null)
        {
            distanceText.text = "";
            return;
        }

        float dist = Vector3.Distance(truck.position, target.transform.position);

        if (dist >= 1000f)
            distanceText.text = $"{dist / 1000f:0.0} km";
        else
            distanceText.text = $"{dist:0} m";
    }

    void UpdateRouteDistance()
    {
        if (!routeDistanceText || !truck || !navigator)
            return;

        var target = routeManager.CurrentTarget;

        if (target == null || navigator.CurrentPoints == null || navigator.CurrentPoints.Count == 0)
        {
            routeDistanceText.text = "";
            return;
        }

        float total = 0f;
        Vector3 prev = truck.position;

        for (int i = 0; i < navigator.CurrentPoints.Count; i++)
        {
            Vector3 p = navigator.CurrentPoints[i].position;
            total += Vector3.Distance(prev, p);
            prev = p;
        }

        // Safety: if path points don't end exactly at target, include final short segment
        total += Vector3.Distance(prev, target.transform.position);

        if (total >= 1000f)
            routeDistanceText.text = $"{total / 1000f:0.0} km";
        else
            routeDistanceText.text = $"{total:0} m";
    }

    Vector2 ClampToScreenEdge(Vector2 center, Vector2 dir)
    {
        float left = edgePadding;
        float right = Screen.width - edgePadding;
        float bottom = edgePadding;
        float top = Screen.height - edgePadding;

        float tMax = float.PositiveInfinity;

        if (dir.x > 0.001f) tMax = Mathf.Min(tMax, (right - center.x) / dir.x);
        else if (dir.x < -0.001f) tMax = Mathf.Min(tMax, (left - center.x) / dir.x);

        if (dir.y > 0.001f) tMax = Mathf.Min(tMax, (top - center.y) / dir.y);
        else if (dir.y < -0.001f) tMax = Mathf.Min(tMax, (bottom - center.y) / dir.y);

        if (float.IsInfinity(tMax))
            tMax = 0f;

        Vector2 p = center + dir * tMax;
        p.x = Mathf.Clamp(p.x, left, right);
        p.y = Mathf.Clamp(p.y, bottom, top);

        return p;
    }
}