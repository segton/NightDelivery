using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class ZombieFlowAgent : MonoBehaviour
{
    public enum CrowdZombieState
    {
        Crowd,
        PushingTruck,
        Knocked,
        Dead
    }

    [Header("References")]
    [SerializeField] private ZombieFlowFieldManager flowField;
    [SerializeField] private ZombieSpatialGrid spatialGrid;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Collider physicsCollider;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float acceleration = 10f;
    [SerializeField] private float turnSpeed = 10f;

    [Header("Separation")]
    [SerializeField] private float separationRadius = 1.25f;
    [SerializeField] private float separationWeight = 2f;

    [Header("Ground Snap")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float groundProbeHeight = 2f;
    [SerializeField] private float groundProbeDistance = 10f;
    [SerializeField] private float footOffset = 0.95f;
    [SerializeField] private float groundSnapLerp = 15f;

    [Header("Push")]
    [SerializeField] private float pushFacingTurnSpeed = 8f;
    [SerializeField] private float reenableCrowdDelay = 0.2f;

    [Header("Knockback")]
    [SerializeField] private float maxKnockRecoverTime = 4f;
    [SerializeField] private float groundCheckStartHeight = 0.8f;
    [SerializeField] private float groundCheckDistance = 3f;
    [SerializeField] private float groundCheckRadius = 0.18f;

    [Header("Under Truck")]
    [SerializeField] private float underTruckRecoverDelay = 0.6f;

    private Vector3 velocity;
    private bool isInitialized;
    private bool dieOnLanding;
    private float lastUnderTruckImpulse;
    private Coroutine knockRoutine;
    private Coroutine recoverRoutine;

    private TruckZombieImpactResolver pushResolver;
    private Rigidbody truckRb;

    public Vector3 Position => transform.position;
    public bool IsInitialized => isInitialized;
    public Vector3 Velocity => velocity;
    public float CurrentSpeed => velocity.magnitude;
    public bool IsDead => CurrentState == CrowdZombieState.Dead;
    public bool IsKnocked => CurrentState == CrowdZombieState.Knocked;
    public bool IsPushing => CurrentState == CrowdZombieState.PushingTruck;

    public CrowdZombieState CurrentState { get; private set; } = CrowdZombieState.Crowd;

    private void Reset()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (physicsCollider == null) physicsCollider = GetComponent<Collider>();
    }

    private void Awake()
    {
        if (rb == null) rb = GetComponent<Rigidbody>();
        if (physicsCollider == null) physicsCollider = GetComponent<Collider>();

        SetCrowdPhysicsState();
    }

    public void Initialize(ZombieFlowFieldManager flow, ZombieSpatialGrid grid)
    {
        flowField = flow;
        spatialGrid = grid;
        velocity = Vector3.zero;
        isInitialized = true;
        CurrentState = CrowdZombieState.Crowd;

        Vector3 pos = SnapToGroundInstant(transform.position);
        transform.position = pos;

        SetCrowdPhysicsState();
    }

    public void SimTick(float dt)
    {
        if (!isInitialized || flowField == null || spatialGrid == null)
            return;

        if (IsDead || IsKnocked || IsPushing)
            return;

        Vector3 currentPosition = transform.position;

        Vector3 flowDir = flowField.SampleDirection(currentPosition);
        Vector3 separation = ComputeSeparation(currentPosition);

        Vector3 desiredDir = flowDir + separation * separationWeight;
        desiredDir.y = 0f;

        if (desiredDir.sqrMagnitude > 0.0001f)
            desiredDir.Normalize();

        Vector3 desiredVelocity = desiredDir * moveSpeed;
        velocity = Vector3.Lerp(velocity, desiredVelocity, acceleration * dt);

        currentPosition += velocity * dt;
        currentPosition = SnapToGround(currentPosition, dt);

        transform.position = currentPosition;

        Vector3 faceDir = velocity;
        faceDir.y = 0f;

        if (faceDir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(faceDir.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, turnSpeed * dt);
        }
    }

    private void FixedUpdate()
    {
        if (!IsPushing || pushResolver == null || truckRb == null)
            return;

        Vector3 toTruck = truckRb.worldCenterOfMass - transform.position;
        toTruck.y = 0f;

        if (toTruck.sqrMagnitude > 0.001f)
        {
            Vector3 dir = toTruck.normalized;

            pushResolver.ApplyTruckPushAssist(dir, 1f);

            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(
                transform.rotation,
                targetRot,
                pushFacingTurnSpeed * Time.fixedDeltaTime
            );
        }

        if (!pushResolver.ShouldZombiePushTruck())
            pushResolver.TryEscapePush(this);
    }

    private Vector3 ComputeSeparation(Vector3 currentPosition)
    {
        List<ZombieFlowAgent> neighbors = spatialGrid.QueryNeighbors(currentPosition, separationRadius);
        if (neighbors == null || neighbors.Count == 0)
            return Vector3.zero;

        Vector3 push = Vector3.zero;

        for (int i = 0; i < neighbors.Count; i++)
        {
            ZombieFlowAgent other = neighbors[i];
            if (other == null || other == this || other.IsDead || other.IsKnocked)
                continue;

            Vector3 delta = currentPosition - other.Position;
            delta.y = 0f;

            float dist = delta.magnitude;
            if (dist <= 0.001f || dist > separationRadius)
                continue;

            float strength = 1f - (dist / separationRadius);
            push += delta.normalized * strength;
        }

        return push;
    }

    public void StartPushing(TruckZombieImpactResolver resolver)
    {
        if (resolver == null || IsDead || IsKnocked)
            return;

        truckRb = resolver.GetTruckRigidbody();
        if (truckRb == null)
            return;

        if (recoverRoutine != null)
        {
            StopCoroutine(recoverRoutine);
            recoverRoutine = null;
        }

        pushResolver = resolver;
        CurrentState = CrowdZombieState.PushingTruck;
        velocity = Vector3.zero;

        SetPushPhysicsState();
    }

    public void StopPushing()
    {
        if (IsDead || IsKnocked)
            return;

        pushResolver = null;
        truckRb = null;

        if (recoverRoutine != null)
            StopCoroutine(recoverRoutine);

        recoverRoutine = StartCoroutine(ReturnToCrowdAfterDelay());
    }

    private IEnumerator ReturnToCrowdAfterDelay()
    {
        yield return new WaitForSeconds(reenableCrowdDelay);

        if (IsDead || IsKnocked)
            yield break;

        CurrentState = CrowdZombieState.Crowd;
        velocity = Vector3.zero;
        SetCrowdPhysicsState();

        Vector3 pos = SnapToGroundInstant(transform.position);
        transform.position = pos;
    }

    public bool CanReceiveUnderTruckImpulse(float cooldown)
    {
        return Time.time > lastUnderTruckImpulse + cooldown;
    }

    public void ApplyUnderTruckImpulse(Vector3 impulse)
    {
        if (IsDead)
            return;

        lastUnderTruckImpulse = Time.time;
        ExitPushState();
        CurrentState = CrowdZombieState.Knocked;
        dieOnLanding = false;
        velocity = Vector3.zero;

        SetKnockPhysicsState();

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.Impulse);
        }

        if (knockRoutine != null)
            StopCoroutine(knockRoutine);

        knockRoutine = StartCoroutine(RecoverAfterUnderTruck());
    }

    private IEnumerator RecoverAfterUnderTruck()
    {
        yield return new WaitForSeconds(underTruckRecoverDelay);

        if (!IsDead)
            RecoverFromKnock();
    }

    public void ApplyKnockbackImpulse(Vector3 impulse, float duration, bool shouldDieOnLanding)
    {
        if (IsDead)
            return;

        ExitPushState();
        CurrentState = CrowdZombieState.Knocked;
        dieOnLanding = shouldDieOnLanding;
        velocity = Vector3.zero;

        SetKnockPhysicsState();

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.Impulse);
        }

        if (knockRoutine != null)
            StopCoroutine(knockRoutine);

        knockRoutine = StartCoroutine(KnockbackRoutine(duration));
    }

    private IEnumerator KnockbackRoutine(float minAirTime)
    {
        float timer = 0f;

        while (true)
        {
            timer += Time.deltaTime;

            bool grounded = IsGroundedAfterKnockback();
            bool slowVertical = rb == null || Mathf.Abs(rb.linearVelocity.y) < 1.5f;

            if ((timer >= minAirTime && grounded && slowVertical) || timer >= maxKnockRecoverTime)
                break;

            yield return null;
        }

        if (dieOnLanding)
        {
            Die();
            yield break;
        }

        RecoverFromKnock();
    }

    private bool IsGroundedAfterKnockback()
    {
        Vector3 origin = transform.position + Vector3.up * groundCheckStartHeight;

        return Physics.SphereCast(
            origin,
            groundCheckRadius,
            Vector3.down,
            out _,
            groundCheckDistance,
            groundMask,
            QueryTriggerInteraction.Ignore
        );
    }

    private void RecoverFromKnock()
    {
        if (IsDead)
            return;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        CurrentState = CrowdZombieState.Crowd;
        dieOnLanding = false;
        velocity = Vector3.zero;

        SetCrowdPhysicsState();

        Vector3 pos = SnapToGroundInstant(transform.position);
        transform.position = pos;
    }

    public void Die()
    {
        if (IsDead)
            return;

        ExitPushState();
        CurrentState = CrowdZombieState.Dead;
        velocity = Vector3.zero;

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }

        if (physicsCollider != null)
            physicsCollider.enabled = false;

        gameObject.SetActive(false);
    }

    private void ExitPushState()
    {
        pushResolver = null;
        truckRb = null;
    }

    private void SetCrowdPhysicsState()
    {
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (physicsCollider != null)
            physicsCollider.enabled = true;
    }

    private void SetPushPhysicsState()
    {
        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        if (physicsCollider != null)
            physicsCollider.enabled = true;
    }

    private void SetKnockPhysicsState()
    {
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.detectCollisions = true;
        }

        if (physicsCollider != null)
            physicsCollider.enabled = true;
    }

    private Vector3 SnapToGround(Vector3 pos, float dt)
    {
        Vector3 origin = pos + Vector3.up * groundProbeHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            float targetY = hit.point.y + footOffset;
            pos.y = Mathf.Lerp(pos.y, targetY, groundSnapLerp * dt);
        }

        return pos;
    }

    private Vector3 SnapToGroundInstant(Vector3 pos)
    {
        Vector3 origin = pos + Vector3.up * groundProbeHeight;

        if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            pos.y = hit.point.y + footOffset;
        }

        return pos;
    }
}