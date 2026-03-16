using UnityEngine;

public class DriverHeadInertia : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody truckRB;
    [SerializeField] private Transform truckTransform;
    [SerializeField] private Transform lookAtTarget;

    [Header("Lean (Forward/Back Only)")]
    [Tooltip("How much the head shifts for 1 m/s^2 of longitudinal accel.")]
    [SerializeField] private float leanStrength = 0.015f;

    [Tooltip("Ignore tiny accel noise below this (m/s^2).")]
    [SerializeField] private float accelDeadzone = 0.6f;

    [Tooltip("Clamp accel used for lean (m/s^2).")]
    [SerializeField] private float maxLeanAccel = 8f;

    [Tooltip("How fast the camera lean interpolates.")]
    [SerializeField] private float positionSmoothSpeed = 6f;

    [Tooltip("Filtering for accel (higher = smoother).")]
    [SerializeField] private float accelFilter = 12f;

    [Header("Look Into Turn")]
    [SerializeField] private float maxLookSideOffset = 0.35f;
    [SerializeField] private float lookForwardOffset = 0f;
    [SerializeField] private float lookSmoothSpeed = 8f;

    [Header("Look Reset")]
    [SerializeField] private float resetDelay = 0.25f;
    [SerializeField] private float resetSmoothSpeed = 6f;

    [Header("Turn Detection")]
    [SerializeField] private float yawToLookScale = 0.06f;
    [SerializeField] private float maxYawRate = 120f;
    [SerializeField] private float yawRateFilter = 10f;
    [SerializeField] private float minTurn01ToHold = 0.10f;

    [Header("Player Head Look (Mouse)")]
    [Tooltip("Enable mouse look for interior camera head movement.")]
    [SerializeField] private bool enableHeadLook = true;

    [Tooltip("Mouse sensitivity for yaw (left/right).")]
    [SerializeField] private float mouseYawSensitivity = 1.5f;

    [Tooltip("Mouse sensitivity for pitch (up/down).")]
    [SerializeField] private float mousePitchSensitivity = 1.2f;

    [Tooltip("Max left/right head-look offset in LOCAL X.")]
    [SerializeField] private float maxHeadYawOffset = 0.45f;

    [Tooltip("Max up/down head-look offset in LOCAL Y (keep smaller than yaw).")]
    [SerializeField] private float maxHeadPitchOffset = 0.18f;

    [Tooltip("How quickly head-look recenters after no input.")]
    [SerializeField] private float headResetSpeed = 8f;

    [Tooltip("Wait time after last mouse input before head recenters.")]
    [SerializeField] private float headResetDelay = 0.35f;

    [Tooltip("Invert mouse Y.")]
    [SerializeField] private bool invertMouseY = false;

    [Tooltip("Input axis names (old Input Manager).")]
    [SerializeField] private string mouseXAxis = "Mouse X";
    [SerializeField] private string mouseYAxis = "Mouse Y";

    [Header("Debug")]
    [SerializeField] private bool logState = false;

    private Vector3 headOriginalLocalPos;
    private Vector3 lookTargetOriginalLocalPos;

    private Vector3 lastVelocity;
    private float filteredForwardAccel;   // m/s^2

    private float lastYawDeg;
    private float lastTurnTime;
    private float filteredYawRate;

    // Player head look state (local offsets)
    private float headYaw;    // local X offset
    private float headPitch;  // local Y offset
    private float lastHeadInputTime;

    void Awake()
    {
        if (!truckTransform && truckRB) truckTransform = truckRB.transform;
    }

    void Start()
    {
        headOriginalLocalPos = transform.localPosition;

        if (truckRB)
            lastVelocity = truckRB.linearVelocity;

        if (lookAtTarget)
            lookTargetOriginalLocalPos = lookAtTarget.localPosition;

        if (truckTransform)
            lastYawDeg = truckTransform.eulerAngles.y;

        lastTurnTime = -999f;
        lastHeadInputTime = -999f;
    }

    // Sample physics at physics rate (stable)
    void FixedUpdate()
    {
        if (!truckRB || !truckTransform) return;

        float dt = Time.fixedDeltaTime;

        Vector3 v = truckRB.linearVelocity;
        Vector3 accel = (v - lastVelocity) / Mathf.Max(dt, 0.0001f);
        lastVelocity = v;

        float forwardAccel = Vector3.Dot(accel, truckTransform.forward);

        if (Mathf.Abs(forwardAccel) < accelDeadzone)
            forwardAccel = 0f;

        forwardAccel = Mathf.Clamp(forwardAccel, -maxLeanAccel, maxLeanAccel);

        float a = 1f - Mathf.Exp(-accelFilter * dt);
        filteredForwardAccel = Mathf.Lerp(filteredForwardAccel, forwardAccel, a);
    }

    void LateUpdate()
    {
        if (!truckRB || !truckTransform) return;

        ApplyForwardBackLean();
        ApplyLook();
    }

    void ApplyForwardBackLean()
    {
        float leanOffset = -filteredForwardAccel * leanStrength;
        Vector3 targetLocal = headOriginalLocalPos + Vector3.forward * leanOffset;

        transform.localPosition = Vector3.Lerp(
            transform.localPosition,
            targetLocal,
            1f - Mathf.Exp(-positionSmoothSpeed * Time.deltaTime)
        );
    }

    void ApplyLook()
    {
        if (!lookAtTarget) return;

        float dt = Mathf.Max(Time.deltaTime, 0.0001f);

        // ---------------- Turn-look (your existing logic) ----------------
        float currentYaw = truckTransform.eulerAngles.y;
        float deltaYaw = Mathf.DeltaAngle(lastYawDeg, currentYaw);
        lastYawDeg = currentYaw;

        float yawRate = deltaYaw / dt;
        yawRate = Mathf.Clamp(yawRate, -maxYawRate, maxYawRate);

        float ay = 1f - Mathf.Exp(-yawRateFilter * dt);
        filteredYawRate = Mathf.Lerp(filteredYawRate, yawRate, ay);

        float turn01 = Mathf.Clamp(filteredYawRate * yawToLookScale, -1f, 1f);
        if (Mathf.Abs(turn01) < minTurn01ToHold)
            turn01 = 0f;

        if (turn01 != 0f)
            lastTurnTime = Time.time;

        bool turnShouldReturnToCenter = (turn01 == 0f) && (Time.time - lastTurnTime) > resetDelay;

        Vector3 turnDesiredLocal = Vector3.zero;
        if (!turnShouldReturnToCenter)
        {
            turnDesiredLocal += Vector3.right * (turn01 * maxLookSideOffset);
            turnDesiredLocal += Vector3.forward * lookForwardOffset;
        }

        // ---------------- Player head-look (mouse) ----------------
        Vector3 headDesiredLocal = Vector3.zero;

        if (enableHeadLook)
        {
            float mx = Input.GetAxisRaw(mouseXAxis);
            float my = Input.GetAxisRaw(mouseYAxis) * (invertMouseY ? 1f : -1f);

            bool hasInput = Mathf.Abs(mx) > 0.0001f || Mathf.Abs(my) > 0.0001f;

            if (hasInput)
            {
                lastHeadInputTime = Time.time;

                headYaw += mx * mouseYawSensitivity * dt;
                headPitch += my * mousePitchSensitivity * dt;

                headYaw = Mathf.Clamp(headYaw, -maxHeadYawOffset, maxHeadYawOffset);
                headPitch = Mathf.Clamp(headPitch, -maxHeadPitchOffset, maxHeadPitchOffset);
            }

            bool headShouldReturn = (Time.time - lastHeadInputTime) > headResetDelay;
            if (headShouldReturn)
            {
                float r = 1f - Mathf.Exp(-headResetSpeed * dt);
                headYaw = Mathf.Lerp(headYaw, 0f, r);
                headPitch = Mathf.Lerp(headPitch, 0f, r);
            }

            headDesiredLocal += Vector3.right * headYaw; // left/right
            headDesiredLocal += Vector3.up * headPitch;  // up/down (more limited)
        }

        // ---------------- Combine and apply ----------------
        // Base is original position; add turn offset + head offset
        Vector3 desiredLocal = lookTargetOriginalLocalPos + turnDesiredLocal + headDesiredLocal;

        // Smooth speed selection:
        // - If turning is active, use lookSmoothSpeed; if turning is returning, use resetSmoothSpeed
        // - Head reset is already handled above; here we just smooth final target movement
        float smooth = turnShouldReturnToCenter ? resetSmoothSpeed : lookSmoothSpeed;

        lookAtTarget.localPosition = Vector3.Lerp(
            lookAtTarget.localPosition,
            desiredLocal,
            1f - Mathf.Exp(-smooth * dt)
        );

        if (logState)
        {
            Debug.Log($"turn01={turn01:F2} headYaw={headYaw:F3} headPitch={headPitch:F3} fAcc={filteredForwardAccel:F2}");
        }
    }
}