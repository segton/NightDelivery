using System.Collections;
using UnityEngine;
using Barmetler.RoadSystem;

[RequireComponent(typeof(Rigidbody))]
public class TruckFlipRecovery : MonoBehaviour
{
    [Header("Input")]
    [SerializeField] private KeyCode recoverKey = KeyCode.U;

    [Header("References")]
    [SerializeField] private TruckRoadSystemNavigator navigator;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private TruckController truckController;

    [Header("Recovery Conditions")]
    [SerializeField] private bool allowWhenFlipped = true;
    [SerializeField] private bool allowWhenStuck = true;

    [Range(-1f, 1f)]
    [SerializeField] private float flippedDotThreshold = 0.25f;

    [SerializeField] private float stuckSpeedThreshold = 0.75f;
    [SerializeField] private float stuckTimeRequired = 2f;
    [SerializeField] private float inputThreshold = 0.1f;
    [SerializeField] private float maxSpeedToRecover = 3f;

    [Header("Cooldown")]
    [SerializeField] private float recoveryCooldown = 4f;

    [Header("Placement")]
    [SerializeField] private float roadLiftOffset = 1.4f;
    [SerializeField] private float forwardNudge = 0.5f;
    [SerializeField] private float extraUpwardClearance = 0.25f;

    [Header("Ground Snap")]
    [Tooltip("ONLY include terrain / road / static world here. Exclude zombies, truck, triggers, props if possible.")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float rayStartHeight = 6f;
    [SerializeField] private float rayDistance = 30f;

    [Header("Recovery Stabilization")]
    [SerializeField] private int freezePhysicsFrames = 2;
    [SerializeField] private float postRecoverFreezeSeconds = 0.08f;

    [Header("Debug")]
    [SerializeField] private bool logRecovery = true;
    [SerializeField] private bool drawDebug = false;

    private float stuckTimer;
    private float lastRecoverTime = -999f;
    private bool isRecovering;

    private void Reset()
    {
        rb = GetComponent<Rigidbody>();
        navigator = GetComponent<TruckRoadSystemNavigator>();
        truckController = GetComponent<TruckController>();
    }

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (navigator == null) navigator = GetComponent<TruckRoadSystemNavigator>();
        if (truckController == null) truckController = GetComponent<TruckController>();
    }

    private void Update()
    {
        UpdateStuckTimer();

        if (Input.GetKeyDown(recoverKey))
            TryRecover();
    }

    private void UpdateStuckTimer()
    {
        if (!allowWhenStuck || rb == null || isRecovering)
        {
            stuckTimer = 0f;
            return;
        }

        float throttleInput = Mathf.Abs(Input.GetAxisRaw("Vertical"));
        float steerInput = Mathf.Abs(Input.GetAxisRaw("Horizontal"));

        bool playerTryingToMove = throttleInput > inputThreshold || steerInput > inputThreshold;
        bool movingSlowly = rb.linearVelocity.magnitude < stuckSpeedThreshold;

        if (playerTryingToMove && movingSlowly)
            stuckTimer += Time.deltaTime;
        else
            stuckTimer = 0f;
    }

    public bool TryRecover()
    {
        if (navigator == null || rb == null || isRecovering)
            return false;

        if (Time.time < lastRecoverTime + recoveryCooldown)
            return false;

        bool flipped = allowWhenFlipped && IsFlippedEnough();
        bool stuck = allowWhenStuck && IsStuckEnough();

        if (!flipped && !stuck)
            return false;

        float speed = rb.linearVelocity.magnitude;
        if (maxSpeedToRecover > 0f && speed > maxSpeedToRecover)
            return false;

        Road nearestRoad;
        Vector3 closestRoadPoint;
        float distanceAlongRoad;

        float minDistance = navigator.GetMinDistance(out nearestRoad, out closestRoadPoint, out distanceAlongRoad);

        if (nearestRoad == null || float.IsInfinity(minDistance))
        {
            if (logRecovery)
                Debug.LogWarning("[TruckFlipRecovery] No nearby road found.", this);
            return false;
        }

        Vector3 flatForward = Vector3.ProjectOnPlane(transform.forward, Vector3.up).normalized;
        if (flatForward.sqrMagnitude < 0.0001f)
            flatForward = Vector3.forward;

        Vector3 recoverPosition = closestRoadPoint
                                + Vector3.up * (roadLiftOffset + extraUpwardClearance)
                                + flatForward * forwardNudge;

        Vector3 rayOrigin = recoverPosition + Vector3.up * rayStartHeight;

        if (drawDebug)
            Debug.DrawLine(rayOrigin, rayOrigin + Vector3.down * rayDistance, Color.green, 2f);

        if (Physics.Raycast(rayOrigin, Vector3.down, out RaycastHit hit, rayDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            recoverPosition.y = hit.point.y + roadLiftOffset;

            if (drawDebug)
                Debug.DrawRay(hit.point, Vector3.up * 2f, Color.yellow, 2f);
        }
        else
        {
            if (logRecovery)
                Debug.LogWarning("[TruckFlipRecovery] Ground snap raycast missed. Using closest road point height.", this);

            recoverPosition.y = closestRoadPoint.y + roadLiftOffset + extraUpwardClearance;
        }

        Quaternion recoverRotation = Quaternion.LookRotation(flatForward, Vector3.up);

        StartCoroutine(RecoverRoutine(recoverPosition, recoverRotation, flipped, stuck, nearestRoad));
        return true;
    }

    private IEnumerator RecoverRoutine(Vector3 recoverPosition, Quaternion recoverRotation, bool flipped, bool stuck, Road road)
    {
        isRecovering = true;

        // Optional: stop player input briefly if your TruckController supports it.
        bool hadController = truckController != null;
        bool oldAllowInput = true;

        if (hadController)
        {
            oldAllowInput = truckController.allowInput;
            truckController.allowInput = false;
        }

        // Freeze physics before moving.
        RigidbodyConstraints oldConstraints = rb.constraints;
        rb.constraints = RigidbodyConstraints.FreezeAll;

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.Sleep();

        // Teleport using Rigidbody state first.
        rb.position = recoverPosition;
        rb.rotation = recoverRotation;
        transform.SetPositionAndRotation(recoverPosition, recoverRotation);
        Physics.SyncTransforms();

        // Wait a small number of fixed frames so wheel physics settles.
        for (int i = 0; i < freezePhysicsFrames; i++)
            yield return new WaitForFixedUpdate();

        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
        rb.constraints = oldConstraints;
        rb.WakeUp();

        // Give a tiny extra delay before re-enabling input.
        if (postRecoverFreezeSeconds > 0f)
            yield return new WaitForSeconds(postRecoverFreezeSeconds);

        if (hadController)
            truckController.allowInput = oldAllowInput;

        stuckTimer = 0f;
        lastRecoverTime = Time.time;
        isRecovering = false;

        if (logRecovery)
        {
            Debug.Log($"[TruckFlipRecovery] Recovery success. Flipped={flipped}, Stuck={stuck}, Road={road.name}, Pos={recoverPosition}", this);
        }
    }

    private bool IsFlippedEnough()
    {
        return Vector3.Dot(transform.up, Vector3.up) < flippedDotThreshold;
    }

    private bool IsStuckEnough()
    {
        return stuckTimer >= stuckTimeRequired;
    }
}