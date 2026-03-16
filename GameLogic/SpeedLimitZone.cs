using System;
using UnityEngine;

[RequireComponent(typeof(Collider))]
public class SpeedLimitZone : MonoBehaviour
{
    [Header("Limit")]
    public float speedLimitKmh = 35f;

    [Header("Detection")]
    [SerializeField] private string playerTag = "Player";
    [SerializeField] private float toleranceKmh = 1.0f;

    [Header("Violation Mode")]
    [Tooltip("If true, only one violation per zone entry.")]
    public bool oneViolationPerEntry = true;

    [Tooltip("If not one-per-entry, how often to add violations while speeding (seconds).")]
    public float repeatInterval = 2.0f;

    [Header("Debug")]
    public bool logDebug = false;

    private Rigidbody truckRB;
    private bool inside;
    private bool violatedThisEntry;
    private float lastRepeatTime;
    private bool wasSpeeding;
    void Reset()
    {
        var c = GetComponent<Collider>();
        if (c) c.isTrigger = true;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        truckRB = other.attachedRigidbody
            ? other.attachedRigidbody
            : other.GetComponentInParent<Rigidbody>();

        if (!truckRB) return;

        inside = true;
        violatedThisEntry = false;
        lastRepeatTime = -999f;

        SpeedLimitRuntime.SetZone(true, speedLimitKmh);
        wasSpeeding = false;
        if (logDebug)
            Debug.Log($"[SpeedZone] Entered. Limit = {speedLimitKmh} km/h");
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag(playerTag)) return;

        inside = false;
        truckRB = null;

        SpeedLimitRuntime.SetZone(false, 0f);
        wasSpeeding = false;

        if (logDebug)
            Debug.Log("[SpeedZone] Exited.");
    }

    void Update()
    {
        if (!inside || !truckRB) return;

        float kmh = truckRB.linearVelocity.magnitude * 3.6f;
        bool speeding = kmh > (speedLimitKmh + toleranceKmh);

        if (!speeding) return;

        if (oneViolationPerEntry)
        {
            if (violatedThisEntry) return;
            violatedThisEntry = true;

            RegisterViolation(kmh);
        }
        else
        {
            if (Time.time - lastRepeatTime < repeatInterval) return;
            lastRepeatTime = Time.time;

            RegisterViolation(kmh);
        }
        if (speeding != wasSpeeding)
        {
            wasSpeeding = speeding;
            SpeedLimitRuntime.SetSpeeding(speeding);
        }
    }

    void RegisterViolation(float speed)
    {
        if (TrafficViolationManager.Instance != null)
        {
            TrafficViolationManager.Instance.AddSpeedViolation();
        }
        else
        {
            Debug.LogWarning("[SpeedZone] TrafficViolationManager not found in scene.");
        }

        if (logDebug)
        {
            Debug.Log($"[SpeedZone] VIOLATION: {speed:F1} km/h > {speedLimitKmh:F0} km/h");
        }
    }
    public static class SpeedLimitRuntime
    {
        // True if player is inside any speed zone
        public static bool InZone { get; private set; }

        // Current active limit (km/h) if InZone is true
        public static float CurrentLimitKmh { get; private set; }

        // True if player is currently speeding (only meaningful when InZone == true)
        public static bool IsSpeeding { get; private set; }

        public static event Action<bool, float> OnZoneChanged;   // (inZone, limitKmh)
        public static event Action<bool> OnSpeedingChanged;      // (isSpeeding)

        public static void SetZone(bool inZone, float limitKmh)
        {
            InZone = inZone;
            CurrentLimitKmh = limitKmh;

            OnZoneChanged?.Invoke(InZone, CurrentLimitKmh);

            // When leaving zone, also reset speeding state
            if (!InZone)
                SetSpeeding(false);
        }

        public static void SetSpeeding(bool speeding)
        {
            if (IsSpeeding == speeding) return;
            IsSpeeding = speeding;
            OnSpeedingChanged?.Invoke(IsSpeeding);
        }
    }
}