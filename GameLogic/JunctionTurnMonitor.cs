using UnityEngine;

[RequireComponent(typeof(Collider))]
public class JunctionTurnMonitor : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TruckController truck;

    [Header("Detection")]
    [SerializeField] private string playerTag = "Player";

    [Tooltip("Minimum yaw change to consider a real turn")]
    public float turnThresholdDeg = 18f;

    [Header("Debug")]
    public bool logDebug = true;

    private bool inside;
    private float enterYaw;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        if (!truck)
            truck = other.GetComponentInParent<TruckController>();

        if (!truck) return;

        inside = true;
        enterYaw = truck.transform.eulerAngles.y;

        if (logDebug)
            Debug.Log("[JunctionTurn] Entered junction.");
    }

    void OnTriggerExit(Collider other)
    {
        if (!inside) return;
        if (!other.CompareTag(playerTag)) return;

        inside = false;

        float exitYaw = truck.transform.eulerAngles.y;
        float yawDelta = Mathf.DeltaAngle(enterYaw, exitYaw);

        EvaluateTurn(yawDelta);
    }

    void EvaluateTurn(float yawDelta)
    {
        if (Mathf.Abs(yawDelta) < turnThresholdDeg)
        {
            if (logDebug)
                Debug.Log("[JunctionTurn] Straight — no signal required.");
            return;
        }

        bool leftTurn = yawDelta < 0f;
        bool rightTurn = yawDelta > 0f;

        // Requires TruckController to expose:
        // public bool IsLeftSignalOn => LeftSignalOn;
        // public bool IsRightSignalOn => RightSignalOn;
        bool correctSignal =
            (leftTurn && truck.LeftSignalOn && !truck.RightSignalOn) ||
            (rightTurn && truck.RightSignalOn && !truck.LeftSignalOn);

        if (!correctSignal)
        {
            string dir = leftTurn ? "LEFT" : "RIGHT";

            if (TrafficViolationManager.Instance != null)
                TrafficViolationManager.Instance.AddTurnSignalViolation();
            else
                Debug.LogWarning("[JunctionTurn] TrafficViolationManager.Instance is null (no manager in scene).");

            if (logDebug)
                Debug.Log($"[JunctionTurn] VIOLATION: Missing {dir} turn signal.");
        }
        else if (logDebug)
        {
            Debug.Log("[JunctionTurn] Correct signal used.");
        }
    }
}