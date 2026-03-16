using UnityEngine;

[RequireComponent(typeof(Collider))]
public class TrafficLightViolationZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TrafficLightJunctionController junction;
    [SerializeField] private int groupIndex = 0;

    [Header("Detection")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("Minimum vehicle speed before we consider it crossing.")]
    [SerializeField] private float minSpeedKmh = 5f;

    [Tooltip("Only detect vehicles moving roughly in this direction.")]
    [Range(0f, 1f)]
    [SerializeField] private float directionThreshold = 0.6f;

    [Header("Debug")]
    [SerializeField] private bool logDebug = true;

    [SerializeField] private float cooldown = 1f;
    private float lastTrigger;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        if (Time.time - lastTrigger < cooldown)
            return;

        if (!junction)
        {
            Debug.LogWarning("[TrafficLightZone] Junction not assigned.", this);
            return;
        }

        Rigidbody rb = other.attachedRigidbody;
        if (!rb) rb = other.GetComponentInParent<Rigidbody>();
        if (!rb) return;

        float speedKmh = rb.linearVelocity.magnitude * 3.6f;
        if (speedKmh < minSpeedKmh)
            return;

        Vector3 vehicleDir = rb.linearVelocity.normalized;
        Vector3 triggerDir = transform.forward; // blue Z axis points into intersection

        float alignment = Vector3.Dot(vehicleDir, triggerDir);
        if (alignment < directionThreshold)
            return;

        lastTrigger = Time.time;

        bool green = junction.CanGroupGo(groupIndex);

        if (!green)
        {
            if (TrafficViolationManager.Instance != null)
                TrafficViolationManager.Instance.AddRedLightViolation();
            else
                Debug.LogWarning("[TrafficLightZone] TrafficViolationManager.Instance is null (no manager in scene).");

            if (logDebug)
                Debug.Log("[TrafficLight] VIOLATION: Ran red/yellow.");
        }
        else if (logDebug)
        {
            Debug.Log("[TrafficLight] Passed correctly.");
        }
    }
}