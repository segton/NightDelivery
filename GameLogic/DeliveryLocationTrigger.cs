using UnityEngine;

[RequireComponent(typeof(Collider))]
public class DeliveryLocationTrigger : MonoBehaviour
{
    [Header("Setup")]
    [SerializeField] private string locationId = "Location";
    [SerializeField] private bool isGarageReturnPoint = false;
    [SerializeField] private string truckTag = "Player";

    [Header("Visuals")]
    [Tooltip("World-space checkpoint indicator, e.g. a cube or marker mesh.")]
    [SerializeField] private GameObject checkpointVisual;

    [Tooltip("Optional extra visual root to toggle together with the checkpoint visual.")]
    [SerializeField] private GameObject activeVisual;

    [Header("Collider")]
    [SerializeField] private Collider triggerCollider;

    [Header("Debug")]
    [SerializeField] private bool logTriggerEvents = true;

    private DeliveryDayRouteManager routeManager;
    private bool isArmed;

    public string LocationId => locationId;
    public bool IsGarageReturnPoint => isGarageReturnPoint;
    public bool IsArmed => isArmed;

    private void Reset()
    {
        triggerCollider = GetComponent<Collider>();
        if (triggerCollider != null)
            triggerCollider.isTrigger = true;
    }

    private void Awake()
    {
        if (triggerCollider == null)
            triggerCollider = GetComponent<Collider>();

        if (triggerCollider == null)
            Debug.LogError($"[DeliveryLocationTrigger] {name} has no Collider on the same GameObject.");

        if (triggerCollider != null)
            triggerCollider.isTrigger = true;

        SetVisualState(false);
    }

    public void Initialize(DeliveryDayRouteManager manager)
    {
        routeManager = manager;

        if (logTriggerEvents)
            Debug.Log($"[DeliveryLocationTrigger] {name} initialized with route manager: {(manager != null ? manager.name : "NULL")}");
    }

    public void SetActiveVisual(bool active)
    {
        SetVisualState(active);
    }

    public void SetArmed(bool armed)
    {
        isArmed = armed;
        SetVisualState(armed);

        if (logTriggerEvents)
            Debug.Log($"[DeliveryLocationTrigger] {name} armed = {armed}");
    }

    private void SetVisualState(bool active)
    {
        if (checkpointVisual != null)
            checkpointVisual.SetActive(active);

        if (activeVisual != null)
            activeVisual.SetActive(active);
    }

    private void OnEnable()
    {
        if (logTriggerEvents)
            Debug.Log($"[DeliveryLocationTrigger] Enabled: {name}");
    }

    private void OnTriggerEnter(Collider other)
    {
        if (logTriggerEvents)
        {
            Debug.Log(
                $"[DeliveryLocationTrigger] ENTER {name} by {other.name} " +
                $"(tag={other.tag}) root={other.transform.root.name} rootTag={other.transform.root.tag} armed={isArmed}"
            );
        }

        // More reliable for multi-collider trucks
        if (!other.transform.root.CompareTag(truckTag))
            return;

        if (!isArmed)
            return;

        if (routeManager == null)
        {
            Debug.LogWarning($"[DeliveryLocationTrigger] RouteManager not assigned on {name}");
            return;
        }

        // Immediately disarm this one so it stops showing as current
        isArmed = false;
        SetVisualState(false);

        if (logTriggerEvents)
            Debug.Log($"[DeliveryLocationTrigger] {name} forwarding to DeliveryDayRouteManager");

        routeManager.OnLocationTriggered(this);
    }

#if UNITY_EDITOR
    private void OnDrawGizmosSelected()
    {
        Collider col = triggerCollider != null ? triggerCollider : GetComponent<Collider>();
        if (col is BoxCollider box)
        {
            Gizmos.color = isArmed ? Color.green : Color.yellow;
            Matrix4x4 old = Gizmos.matrix;
            Gizmos.matrix = transform.localToWorldMatrix;
            Gizmos.DrawWireCube(box.center, box.size);
            Gizmos.matrix = old;
        }
    }
#endif
}