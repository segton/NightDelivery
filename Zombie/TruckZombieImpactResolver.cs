using UnityEngine;

public class TruckZombieImpactResolver : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody truckRb;

    [Header("Speed Thresholds (km/h)")]
    [SerializeField] private float pushThresholdKmh = 5f;
    [SerializeField] private float killThresholdKmh = 20f;

    [Header("Knockback Force Scaling")]
    [SerializeField] private float minKnockbackSpeedKmh = 5f;
    [SerializeField] private float maxKnockbackSpeedKmh = 20f;
    [SerializeField] private float minHorizontalImpulse = 4f;
    [SerializeField] private float maxHorizontalImpulse = 18f;
    [SerializeField] private float minVerticalImpulse = 2f;
    [SerializeField] private float maxVerticalImpulse = 12f;

    [Header("Knockback Duration Scaling")]
    [SerializeField] private float minKnockbackDuration = 0.4f;
    [SerializeField] private float maxKnockbackDuration = 1.8f;

    [Header("Landing Death")]
    [SerializeField] private float dieOnLandingSpeedKmh = 14f;

    [Header("Truck Push Assist")]
    [SerializeField] private float truckPushAssistAcceleration = 1.2f;
    [SerializeField] private int effectiveZombiePushCap = 8;
    [SerializeField] private float throttleEscapeThreshold = 0.08f;
    [SerializeField] private float throttleEscapeMultiplier = 0.05f;

    [Header("Escape Shove")]
    [SerializeField] private float escapeImpulseBase = 2.5f;
    [SerializeField] private float escapeImpulseSpeedMultiplier = 0.5f;
    [SerializeField] private float escapeUpImpulse = 0.35f;
    [SerializeField] private float escapeDuration = 0.2f;

    private int currentPushContributorsThisFixedStep;

    public float CurrentSpeedKmh
    {
        get
        {
            if (truckRb == null)
                return 0f;

            return truckRb.linearVelocity.magnitude * 3.6f;
        }
    }

    public Rigidbody GetTruckRigidbody() => truckRb;

    public bool IsDriverTryingToMove()
    {
        return Mathf.Abs(Input.GetAxis("Vertical")) >= throttleEscapeThreshold;
    }

    public bool ShouldZombiePushTruck()
    {
        return CurrentSpeedKmh < pushThresholdKmh && !IsDriverTryingToMove();
    }

    private void FixedUpdate()
    {
        currentPushContributorsThisFixedStep = 0;
    }

    public void ResolveImpact(ZombieFlowAgent zombie)
    {
        if (zombie == null || zombie.IsDead)
            return;

        float speed = CurrentSpeedKmh;

        if (speed >= killThresholdKmh)
        {
            zombie.Die();
            return;
        }

        if (speed < minKnockbackSpeedKmh)
            return;

        Vector3 impulse = GetScaledKnockbackImpulse(zombie);
        float duration = GetScaledKnockbackDuration();
        bool dieOnLanding = speed >= dieOnLandingSpeedKmh;

        zombie.ApplyKnockbackImpulse(impulse, duration, dieOnLanding);
    }

    public void ApplyTruckPushAssist(Vector3 worldPushDir, float strength01)
    {
        if (truckRb == null)
            return;

        if (currentPushContributorsThisFixedStep >= effectiveZombiePushCap)
            return;

        Vector3 dir = worldPushDir;
        dir.y = 0f;

        if (dir.sqrMagnitude < 0.0001f)
            return;

        dir.Normalize();

        float multiplier = 1f;

        if (IsDriverTryingToMove())
            multiplier *= throttleEscapeMultiplier;

        float speedFade = 1f - Mathf.Clamp01(CurrentSpeedKmh / Mathf.Max(0.01f, pushThresholdKmh));
        multiplier *= speedFade;

        if (multiplier <= 0.001f)
            return;

        currentPushContributorsThisFixedStep++;

        truckRb.AddForce(
            dir * truckPushAssistAcceleration * Mathf.Clamp01(strength01) * multiplier,
            ForceMode.Acceleration
        );
    }

    public void TryEscapePush(ZombieFlowAgent zombie)
    {
        if (zombie == null || zombie.IsDead || truckRb == null)
            return;

        float throttle = Input.GetAxis("Vertical");
        if (Mathf.Abs(throttle) < throttleEscapeThreshold)
            return;

        Vector3 away = zombie.transform.position - transform.position;
        away.y = 0f;

        if (away.sqrMagnitude < 0.001f)
            away = transform.forward;

        away.Normalize();

        Vector3 driveDir = throttle >= 0f ? transform.forward : -transform.forward;

        float truckForwardSpeed = Mathf.Abs(Vector3.Dot(truckRb.linearVelocity, driveDir));
        float shove = escapeImpulseBase + truckForwardSpeed * escapeImpulseSpeedMultiplier + Mathf.Abs(throttle) * 4f;

        Vector3 impulse = (away * 0.8f + driveDir * 0.6f).normalized * shove + Vector3.up * escapeUpImpulse;
        zombie.ApplyKnockbackImpulse(impulse, escapeDuration, false);
    }

    public void CrushZombie(ZombieFlowAgent zombie)
    {
        if (zombie == null || zombie.IsDead)
            return;

        zombie.Die();
    }

    private Vector3 GetScaledKnockbackImpulse(ZombieFlowAgent zombie)
    {
        float speed = CurrentSpeedKmh;
        float t = Mathf.InverseLerp(minKnockbackSpeedKmh, maxKnockbackSpeedKmh, speed);

        float horizontal = Mathf.Lerp(minHorizontalImpulse, maxHorizontalImpulse, t);
        float vertical = Mathf.Lerp(minVerticalImpulse, maxVerticalImpulse, t);

        Vector3 away = zombie.transform.position - transform.position;
        away.y = 0f;

        if (away.sqrMagnitude < 0.001f)
            away = transform.forward;

        away.Normalize();

        return away * horizontal + Vector3.up * vertical;
    }

    private float GetScaledKnockbackDuration()
    {
        float speed = CurrentSpeedKmh;
        float t = Mathf.InverseLerp(minKnockbackSpeedKmh, maxKnockbackSpeedKmh, speed);
        return Mathf.Lerp(minKnockbackDuration, maxKnockbackDuration, t);
    }
}