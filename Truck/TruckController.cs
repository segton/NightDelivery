using System.Collections;
using UnityEngine;

public class TruckController : MonoBehaviour
{
    [Header("Stability")]
    [SerializeField] private Vector3 centerOfMass = new Vector3(0f, 0.3f, 0f);
    [Header("Brake Lights")]
    [SerializeField] private GameObject[] brakeLightObjects;
    [SerializeField, Range(0f, 1f)] private float brakeLightThreshold = 0.05f;

    [Header("Steering Wheel Visual")]
    [SerializeField] private Transform steeringWheel;     // assign the wheel mesh/transform
    [SerializeField] private Vector3 steeringWheelAxis = Vector3.forward; // local axis to rotate around (usually Z)
    [SerializeField] private float steeringWheelMaxDegrees = 450f;        // 360�720 typical
    [SerializeField] private float steeringWheelLerpSpeed = 12f;          // smoothing

    [Header("Wheels")]
    [SerializeField] private WheelColliders wheelColliders;
    [SerializeField] private WheelMeshes wheelMeshes;
    [SerializeField] private WheelParticles wheelParticles;

    [Header("Driving")]
    public float motorTorque = 1800f;
    public float brakeTorque = 4000f;
    public float maxSpeedKmh = 45f;

    [Header("Steering")]
    public float maxSteerAngle = 25f;
    public float steerCurveMaxSpeedKmh = 60f;
    public AnimationCurve steeringCurve =
        new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));

    [Header("Side Slip Assist")]
    public float slipAssistAngleThreshold = 120f;
    [Range(0f, 1f)] public float slipAssistStrength = 0.6f;
    public float maxSteerClamp = 45f;

    [Header("Signals (optional visuals)")]
    public GameObject leftSignalObject;
    public GameObject rightSignalObject;
    public float signalBlinkInterval = 0.45f;

    [Header("Signal Auto-Cancel")]
    [Tooltip("Steer input must exceed this to count as a 'real' turn.")]
    [Range(0f, 1f)] public float signalTurnInputThreshold = 0.35f;

    [Tooltip("How close to straight before we consider the wheel 'straightened'.")]
    [Range(0f, 1f)] public float signalStraightenThreshold = 0.15f;

    [Tooltip("Minimum time signal must have been ON before auto-cancel can occur.")]
    public float signalMinOnTime = 0.6f;

    [Tooltip("If turn is smaller than this (degrees), do NOT auto-cancel.")]
    public float minYawForAutoCancelDeg = 18f;

    [Tooltip("How long steering must stay near-straight before cancelling.")]
    public float straightenHoldTime = 0.2f;

    [Header("Braking")]
    [Tooltip("Dedicated brake key. Applies brake torque regardless of throttle direction.")]
    public KeyCode brakeKey = KeyCode.Space;

    [Header("Smoke (Slip FX)")]
    public GameObject smokePrefab;
    public float slipAllowance = 0.5f;

    [Header("Slip While Braking Only")]
    [Range(0f, 1f)] public float brakeSmokeThreshold = 0.05f;
    public float minSpeedForBrakeSmoke = 0.5f;

    [Header("Debug Logs")]
    public bool logSmokeEvents = true;

    [Header("Input Control")]
    public bool allowInput = true;

    [Header("Debug (read-only in play)")]
    public float gasInput;
    public float steeringInput;
    public float speedKmh;
    public float slipAngle;
    public float brakeInput;     // 0..1
    public bool isBrakingKey;

    public bool LeftSignalOn { get; private set; }
    public bool RightSignalOn { get; private set; }

    private Rigidbody rb;
    private Coroutine leftBlinkRoutine;
    private Coroutine rightBlinkRoutine;

    private Quaternion steeringWheelStartLocalRot;
    private float currentSteerAngleDeg; // what we apply to wheel colliders

    // --- Signal auto-cancel state ---
    private float leftSignalOnTime;
    private float rightSignalOnTime;

    private bool leftTurnCommitted;
    private bool rightTurnCommitted;

    private float leftYawAtCommit;
    private float rightYawAtCommit;

    private float leftStraightenTimer;
    private float rightStraightenTimer;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        rb.centerOfMass = centerOfMass;

        if (steeringCurve == null || steeringCurve.length == 0)
            steeringCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.35f));
    }

    void Start()
    {
        InstantiateSmoke();
        
        if (steeringWheel)
            steeringWheelStartLocalRot = steeringWheel.localRotation;
    }

    void Update()
    {
        speedKmh = rb.linearVelocity.magnitude * 3.6f;

        if (rb.linearVelocity.sqrMagnitude < 0.01f)
            slipAngle = 0f;
        else
            slipAngle = Vector3.Angle(transform.forward, rb.linearVelocity);

        HandleSignals();                 // Q/E toggle + auto-cancel logic
        UpdateWheelVisuals();
        CheckInput();
        UpdateBrakeLights();
        CheckParticles();                // smoke on braking + slip
        UpdateSteeringWheelVisual();

        /*
        if (Input.GetKeyDown(KeyCode.Escape))
        {
            bool locked = Cursor.lockState == CursorLockMode.Locked;

            Cursor.lockState = locked ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = locked;
        }
        */
    }

    void FixedUpdate()
    {
        HandleDrive();
        ApplyBrake();
        ApplySteering();
    }

    void CheckInput()
    {
        if (!allowInput)
        {
            gasInput = 0f;
            steeringInput = 0f;

            // Hold brake so truck stays still in garage
            brakeInput = 1f;
            isBrakingKey = false;

            return;
        }

        gasInput = Input.GetAxis("Vertical");
        steeringInput = Input.GetAxis("Horizontal");

        isBrakingKey = Input.GetKey(brakeKey);

        // Brake only from brake key
        brakeInput = isBrakingKey ? 1f : 0f;
    }

    void UpdateBrakeLights()
    {
        bool on = brakeInput > brakeLightThreshold;

        if (brakeLightObjects == null) return;

        for (int i = 0; i < brakeLightObjects.Length; i++)
        {
            if (brakeLightObjects[i] && brakeLightObjects[i].activeSelf != on)
                brakeLightObjects[i].SetActive(on);
        }
    }
    void ApplyBrake()
    {
        if (!wheelColliders.IsValid())
            return;

        float applied = brakeInput * brakeTorque;

        // Slight front bias like your sample
        wheelColliders.frontLeft.brakeTorque = applied * 0.7f;
        wheelColliders.frontRight.brakeTorque = applied * 0.7f;
        wheelColliders.rearLeft.brakeTorque = applied * 0.3f;
        wheelColliders.rearRight.brakeTorque = applied * 0.3f;

        // Prevent motor fighting brakes
        if (brakeInput > 0.01f)
        {
            wheelColliders.rearLeft.motorTorque = 0f;
            wheelColliders.rearRight.motorTorque = 0f;
        }
    }

    void ApplySteering()
    {
        if (!wheelColliders.IsValid())
            return;

        float t = steerCurveMaxSpeedKmh > 0.01f ? Mathf.Clamp01(speedKmh / steerCurveMaxSpeedKmh) : 0f;
        float steerMultiplier = Mathf.Clamp01(steeringCurve.Evaluate(t));

        float steeringAngle = steeringInput * maxSteerAngle * steerMultiplier;

        if (slipAngle < slipAssistAngleThreshold && rb.linearVelocity.sqrMagnitude > 0.25f)
        {
            float correction = Vector3.SignedAngle(transform.forward, rb.linearVelocity, Vector3.up);
            steeringAngle += correction * slipAssistStrength;
        }

        steeringAngle = Mathf.Clamp(steeringAngle, -maxSteerClamp, maxSteerClamp);

        // Store the final applied steer angle (degrees at the wheels)
        currentSteerAngleDeg = steeringAngle;

        wheelColliders.frontLeft.steerAngle = steeringAngle;
        wheelColliders.frontRight.steerAngle = steeringAngle;
    }
    void UpdateSteeringWheelVisual()
    {
        if (!steeringWheel) return;

        // Convert wheel steer angle -> normalized [-1..1] using your maxSteerClamp
        float steer01 = (maxSteerClamp > 0.001f) ? (currentSteerAngleDeg / maxSteerClamp) : 0f;
        steer01 = Mathf.Clamp(steer01, -1f, 1f);

        // Steering wheel can rotate much more than the wheels
        float wheelDegrees = steer01 * steeringWheelMaxDegrees;

        Quaternion target =
            steeringWheelStartLocalRot * Quaternion.AngleAxis(wheelDegrees, steeringWheelAxis.normalized);

        steeringWheel.localRotation = Quaternion.Slerp(
            steeringWheel.localRotation,
            target,
            1f - Mathf.Exp(-steeringWheelLerpSpeed * Time.deltaTime)
        );
    }
    void HandleDrive()
    {
        if (!wheelColliders.IsValid())
            return;

        // Prevent movement when input disabled
        if (!allowInput)
        {
            wheelColliders.rearLeft.motorTorque = 0f;
            wheelColliders.rearRight.motorTorque = 0f;
            return;
        }

        if (brakeInput > 0.01f)
        {
            wheelColliders.rearLeft.motorTorque = 0f;
            wheelColliders.rearRight.motorTorque = 0f;
            return;
        }

        float throttle = gasInput;

        if (speedKmh > maxSpeedKmh && throttle > 0f)
            throttle = 0f;

        float torque = throttle * motorTorque;

        wheelColliders.rearLeft.motorTorque = torque;
        wheelColliders.rearRight.motorTorque = torque;
    }

    // ---------------- Signals ----------------

    void HandleSignals()
    {
        // manual toggle
        if (Input.GetKeyDown(KeyCode.Q))
        {
            SetLeftSignal(!LeftSignalOn);
        }
        if (Input.GetKeyDown(KeyCode.E))
        {
            SetRightSignal(!RightSignalOn);
        }

        // auto-cancel
        AutoCancelSignals();
    }

    void SetLeftSignal(bool on)
    {
        LeftSignalOn = on;
        if (on)
        {
            RightSignalOn = false;
            leftSignalOnTime = Time.time;
            leftTurnCommitted = false;
            leftStraightenTimer = 0f;
        }
        else
        {
            leftTurnCommitted = false;
            leftStraightenTimer = 0f;
        }

        RefreshBlinkCoroutines();
    }

    void SetRightSignal(bool on)
    {
        RightSignalOn = on;
        if (on)
        {
            LeftSignalOn = false;
            rightSignalOnTime = Time.time;
            rightTurnCommitted = false;
            rightStraightenTimer = 0f;
        }
        else
        {
            rightTurnCommitted = false;
            rightStraightenTimer = 0f;
        }

        RefreshBlinkCoroutines();
    }

    void AutoCancelSignals()
    {
        // Left signal auto-cancel
        if (LeftSignalOn)
        {
            // Commit a turn when steering input is clearly left
            if (!leftTurnCommitted && steeringInput <= -signalTurnInputThreshold)
            {
                leftTurnCommitted = true;
                leftYawAtCommit = transform.eulerAngles.y;
            }

            bool minOnTimePassed = (Time.time - leftSignalOnTime) >= signalMinOnTime;

            // Consider "straightened" when steering returns near center
            bool isStraight = Mathf.Abs(steeringInput) <= signalStraightenThreshold;

            if (minOnTimePassed && leftTurnCommitted && isStraight)
                leftStraightenTimer += Time.deltaTime;
            else
                leftStraightenTimer = 0f;

            if (leftStraightenTimer >= straightenHoldTime)
            {
                float yawDelta = Mathf.Abs(Mathf.DeltaAngle(leftYawAtCommit, transform.eulerAngles.y));

                // Only auto-cancel if turn magnitude was large enough
                if (yawDelta >= minYawForAutoCancelDeg)
                    SetLeftSignal(false);
            }
        }

        // Right signal auto-cancel
        if (RightSignalOn)
        {
            if (!rightTurnCommitted && steeringInput >= signalTurnInputThreshold)
            {
                rightTurnCommitted = true;
                rightYawAtCommit = transform.eulerAngles.y;
            }

            bool minOnTimePassed = (Time.time - rightSignalOnTime) >= signalMinOnTime;
            bool isStraight = Mathf.Abs(steeringInput) <= signalStraightenThreshold;

            if (minOnTimePassed && rightTurnCommitted && isStraight)
                rightStraightenTimer += Time.deltaTime;
            else
                rightStraightenTimer = 0f;

            if (rightStraightenTimer >= straightenHoldTime)
            {
                float yawDelta = Mathf.Abs(Mathf.DeltaAngle(rightYawAtCommit, transform.eulerAngles.y));
                if (yawDelta >= minYawForAutoCancelDeg)
                    SetRightSignal(false);
            }
        }
    }

    void RefreshBlinkCoroutines()
    {
        if (leftBlinkRoutine != null) StopCoroutine(leftBlinkRoutine);
        if (rightBlinkRoutine != null) StopCoroutine(rightBlinkRoutine);

        if (leftSignalObject) leftSignalObject.SetActive(false);
        if (rightSignalObject) rightSignalObject.SetActive(false);

        if (LeftSignalOn) leftBlinkRoutine = StartCoroutine(Blink(leftSignalObject));
        if (RightSignalOn) rightBlinkRoutine = StartCoroutine(Blink(rightSignalObject));
    }

    IEnumerator Blink(GameObject obj)
    {
        if (!obj) yield break;

        while (true)
        {
            obj.SetActive(!obj.activeSelf);
            yield return new WaitForSeconds(signalBlinkInterval);
        }
    }

    // ---------------- Smoke ----------------

    void InstantiateSmoke()
    {
        if (!smokePrefab)
        {
            Debug.LogWarning("[TruckController] smokePrefab not assigned.");
            return;
        }
        if (!wheelColliders.IsValid())
        {
            Debug.LogWarning("[TruckController] WheelColliders not assigned.");
            return;
        }

        float r = wheelColliders.frontRight.radius;

        wheelParticles.frontRight = Instantiate(smokePrefab,
                wheelColliders.frontRight.transform.position - Vector3.up * r,
                Quaternion.identity,
                wheelColliders.frontRight.transform)
            .GetComponent<ParticleSystem>();

        wheelParticles.frontLeft = Instantiate(smokePrefab,
                wheelColliders.frontLeft.transform.position - Vector3.up * r,
                Quaternion.identity,
                wheelColliders.frontLeft.transform)
            .GetComponent<ParticleSystem>();

        wheelParticles.rearRight = Instantiate(smokePrefab,
                wheelColliders.rearRight.transform.position - Vector3.up * r,
                Quaternion.identity,
                wheelColliders.rearRight.transform)
            .GetComponent<ParticleSystem>();

        wheelParticles.rearLeft = Instantiate(smokePrefab,
                wheelColliders.rearLeft.transform.position - Vector3.up * r,
                Quaternion.identity,
                wheelColliders.rearLeft.transform)
            .GetComponent<ParticleSystem>();

        StopAllSmoke(true);
    }

    void CheckParticles()
    {
        if (!wheelColliders.IsValid() || !wheelParticles.HasAny())
            return;

        bool brakingNow = brakeInput > brakeSmokeThreshold;
        bool hasMomentum = rb.linearVelocity.magnitude > minSpeedForBrakeSmoke;

        if (!brakingNow || !hasMomentum)
        {
            StopAllSmoke(false);
            return;
        }

        WheelHit[] wheelHits = new WheelHit[4];
        wheelColliders.frontRight.GetGroundHit(out wheelHits[0]);
        wheelColliders.frontLeft.GetGroundHit(out wheelHits[1]);
        wheelColliders.rearRight.GetGroundHit(out wheelHits[2]);
        wheelColliders.rearLeft.GetGroundHit(out wheelHits[3]);

        HandleSlipSmoke(wheelParticles.frontRight, "FR", wheelHits[0]);
        HandleSlipSmoke(wheelParticles.frontLeft, "FL", wheelHits[1]);
        HandleSlipSmoke(wheelParticles.rearRight, "RR", wheelHits[2]);
        HandleSlipSmoke(wheelParticles.rearLeft, "RL", wheelHits[3]);
    }

    void HandleSlipSmoke(ParticleSystem ps, string label, WheelHit hit)
    {
        if (!ps) return;

        float slip = Mathf.Abs(hit.sidewaysSlip) + Mathf.Abs(hit.forwardSlip);

        if (slip > slipAllowance)
        {
            if (!ps.isPlaying)
            {
                ps.Play();
                if (logSmokeEvents)
                    Debug.Log($"[TruckController] Smoke PLAY ({label}) slip={slip:F2} brakeInput={brakeInput:F2}");
            }
        }
        else
        {
            if (ps.isPlaying)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
                if (logSmokeEvents)
                    Debug.Log($"[TruckController] Smoke STOP ({label}) slip={slip:F2}");
            }
        }
    }

    void StopAllSmoke(bool clear)
    {
        StopSmoke(wheelParticles.frontRight, clear);
        StopSmoke(wheelParticles.frontLeft, clear);
        StopSmoke(wheelParticles.rearRight, clear);
        StopSmoke(wheelParticles.rearLeft, clear);
    }

    void StopSmoke(ParticleSystem ps, bool clear)
    {
        if (!ps) return;
        ps.Stop(true, clear ? ParticleSystemStopBehavior.StopEmittingAndClear
                            : ParticleSystemStopBehavior.StopEmitting);
    }

    // ---------------- Wheel visuals ----------------

    void UpdateWheelVisuals()
    {
        if (!wheelMeshes.IsValid() || !wheelColliders.IsValid())
            return;

        UpdateWheel(wheelColliders.frontLeft, wheelMeshes.frontLeft);
        UpdateWheel(wheelColliders.frontRight, wheelMeshes.frontRight);
        UpdateWheel(wheelColliders.rearLeft, wheelMeshes.rearLeft);
        UpdateWheel(wheelColliders.rearRight, wheelMeshes.rearRight);
    }

    void UpdateWheel(WheelCollider wc, Transform mesh)
    {
        if (!wc || !mesh) return;

        wc.GetWorldPose(out Vector3 pos, out Quaternion rot);
        mesh.position = pos;
        mesh.rotation = rot;
    }

    // ---------------- Serializable classes ----------------

    [System.Serializable]
    public class WheelColliders
    {
        public WheelCollider frontLeft;
        public WheelCollider frontRight;
        public WheelCollider rearLeft;
        public WheelCollider rearRight;

        public bool IsValid() => frontLeft && frontRight && rearLeft && rearRight;
    }

    [System.Serializable]
    public class WheelMeshes
    {
        public Transform frontLeft;
        public Transform frontRight;
        public Transform rearLeft;
        public Transform rearRight;

        public bool IsValid() => frontLeft && frontRight && rearLeft && rearRight;
    }

    [System.Serializable]
    public class WheelParticles
    {
        public ParticleSystem frontLeft;
        public ParticleSystem frontRight;
        public ParticleSystem rearLeft;
        public ParticleSystem rearRight;

        public bool HasAny() => frontLeft || frontRight || rearLeft || rearRight;
    }
}