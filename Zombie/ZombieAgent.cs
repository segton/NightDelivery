using System.Collections;
using UnityEngine;
using UnityEngine.AI;

public class ZombieAgent : MonoBehaviour
{
    public enum ZombieState
    {
        Idle,
        Walk,
        Run,
        PushAttack,
        Climb,
        Knocked,
        Recovering,
        Dead
    }

    public enum ZombieLODLevel
    {
        Near,
        Mid,
        Far
    }

    public enum ZombieHordeRole
    {
        Dormant,
        Follower,
        Contact,
        Knocked,
        Dead
    }

    public enum ZombiePerfMode
    {
        Contact,
        NearFollower,
        FarFollower,
        Dormant,
        Knocked,
        Dead
    }

    [Header("References")]
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Rigidbody rb;
    [SerializeField] private Animator animator;
    [SerializeField] private AudioSource audioSource;

    [Header("Optional Component Overrides")]
    [Tooltip("If empty, all non-trigger colliders on this zombie will be auto-managed.")]
    [SerializeField] private Collider[] managedPhysicsColliders;
    [Tooltip("Optional extra behaviours to disable when this zombie is not near the player.")]
    [SerializeField] private Behaviour[] distanceDisabledBehaviours;

    [Header("Movement")]
    [SerializeField] private float followerMoveSpeed = 2.2f;
    [SerializeField] private float followerCatchupSpeed = 3.8f;
    [SerializeField] private float contactMoveSpeed = 4.5f;
    [SerializeField] private float followerRotationSpeed = 8f;
    [SerializeField] private float followSlotTolerance = 0.65f;
    [SerializeField] private float catchupDistance = 4f;
    [SerializeField] private float contactPushStartDistance = 2.3f;

    [Header("Ground Snap")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float groundCheckStartHeight = 0.8f;
    [SerializeField] private float groundCheckDistance = 3f;
    [SerializeField] private float groundCheckRadius = 0.18f;
    [SerializeField] private float groundSnapLerp = 14f;
    [SerializeField] private float maxKnockRecoverTime = 4f;
    [SerializeField] private float groundOffset = 0.02f;
    [SerializeField] private bool alignToGroundNormal = false;
    [SerializeField] private float maxGroundAlignAngle = 18f;

    [Header("Foot Placement")]
    [Tooltip("Optional root used to estimate where the zombie's feet actually are. Leave empty to use this transform.")]
    [SerializeField] private Transform footReferenceRoot;
    [Tooltip("If true, estimate how far the pivot sits above the feet from the current model/collider setup.")]
    [SerializeField] private bool autoCalculateFootOffset = true;
    [Tooltip("Added on top of the auto-calculated value, or used directly when auto-calculate is off.")]
    [SerializeField] private float manualFootOffset = 0f;

    [Header("Push")]
    [SerializeField] private float pushForce = 90f;
    [SerializeField] private float maxPushSpeed = 2.0f;
    [SerializeField] private float pushVelocityDamping = 3.0f;
    [SerializeField] private float reenableAgentDelay = 0.25f;
    [SerializeField] private float pushRandomSide = 0.03f;
    [SerializeField] private float pushTurnSpeed = 8f;

    [Header("Knockback")]
    [SerializeField] private float postKnockNavMeshSnapRadius = 3f;

    [Header("Under Truck")]
    [SerializeField] private float underTruckRecoverDelay = 0.6f;

    [Header("Animation")]
    [SerializeField] private string speedParam = "Speed";
    [SerializeField] private string pushingParam = "IsPushing";
    [SerializeField] private string climbingParam = "IsClimbing";
    [SerializeField] private string knockedParam = "IsKnocked";
    [SerializeField] private string recoverTriggerParam = "RecoverTrigger";
    [SerializeField] private float runAnimThreshold = 2f;
    [SerializeField] private float walkAnimThreshold = 0.1f;
    [SerializeField] private float recoverAnimDelay = 0.75f;
    [SerializeField] private float midAnimatorUpdateInterval = 0.08f;
    [SerializeField] private float farAnimatorUpdateInterval = 0.2f;

    [Header("Audio")]
    [SerializeField] private AudioClip[] idleClips;
    [SerializeField] private AudioClip[] walkClips;
    [SerializeField] private AudioClip[] runClips;
    [SerializeField] private AudioClip[] attackClips;
    [SerializeField] private AudioClip[] impactClips;
    [SerializeField] private AudioClip[] recoverClips;
    [SerializeField] private Vector2 pitchRange = new Vector2(0.95f, 1.05f);
    [SerializeField] private float minTimeBetweenVoiceClips = 1.2f;

    public ZombieLODLevel CurrentLOD { get; private set; } = ZombieLODLevel.Far;
    public ZombieHordeRole CurrentRole { get; private set; } = ZombieHordeRole.Dormant;
    public ZombiePerfMode CurrentPerfMode { get; private set; } = ZombiePerfMode.Dormant;
    public bool IsDead => isDead;
    public bool IsKnocked => isKnocked;

    private ZombieState currentState = ZombieState.Idle;
    private ZombieHordeController hordeController;
    private TruckZombieImpactResolver pushResolver;

    private Transform target;
    private bool isDead;
    private bool isKnocked;
    private bool dieOnLanding;
    private bool pushingTruck;
    private bool isClimbing;
    private bool useAggressiveMove;
    private bool audioAllowed;
    private bool animatorAllowed = true;
    private Vector3 assignedSlot;
    private Vector3 spawnPosition;
    private Vector3 followerVelocity;
    private Rigidbody truckRb;
    private Coroutine knockRoutine;
    private Coroutine reenableRoutine;
    private float lastUnderTruckImpulse;
    private float lastVoiceTime;
    private float nextAnimatorUpdateTime;
    private float cachedFootOffset;

    private void Awake()
    {
        if (agent == null)
            agent = GetComponent<NavMeshAgent>();

        if (rb == null)
            rb = GetComponent<Rigidbody>();

        if (animator == null)
            animator = GetComponentInChildren<Animator>();

        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();

        if (managedPhysicsColliders == null || managedPhysicsColliders.Length == 0)
        {
            Collider[] all = GetComponentsInChildren<Collider>(true);
            int count = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].isTrigger)
                    count++;
            }

            managedPhysicsColliders = new Collider[count];
            int index = 0;
            for (int i = 0; i < all.Length; i++)
            {
                if (!all[i].isTrigger)
                    managedPhysicsColliders[index++] = all[i];
            }
        }

        spawnPosition = transform.position;

        if (rb != null)
        {
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        if (agent != null)
        {
            agent.speed = contactMoveSpeed;
            agent.updateUpAxis = true;
        }

        CacheFootOffset();
        ApplyPerformanceMode(ZombiePerfMode.Dormant);
    }

    private void OnEnable()
    {
        if (ZombieLODManager.Instance != null)
            ZombieLODManager.Instance.Register(this);

        if (ZombieHordeController.Instance != null)
            ZombieHordeController.Instance.Register(this);
    }

    private void OnDisable()
    {
        if (ZombieLODManager.Instance != null)
            ZombieLODManager.Instance.Unregister(this);

        if (ZombieHordeController.Instance != null)
            ZombieHordeController.Instance.Unregister(this);
    }

    private void Update()
    {
        if (isDead || animator == null || !animatorAllowed || !animator.enabled)
            return;

        if (Time.time < nextAnimatorUpdateTime)
            return;

        float speed = GetCurrentAnimationSpeed();
        UpdateAnimatorParameters(speed);
        UpdateLocomotionState(speed);
        nextAnimatorUpdateTime = Time.time + GetAnimatorInterval();
    }

    private void FixedUpdate()
    {
        if (!pushingTruck || truckRb == null || pushResolver == null || isDead || isKnocked || rb == null)
            return;

        Vector3 toTruck = truckRb.worldCenterOfMass - rb.worldCenterOfMass;
        toTruck.y = 0f;

        if (toTruck.sqrMagnitude < 0.04f)
            return;

        Vector3 dir = toTruck.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir) * Random.Range(-pushRandomSide, pushRandomSide);
        Vector3 pushDir = (dir + side).normalized;

        Vector3 planarVel = new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z);
        float currentPlanarSpeed = planarVel.magnitude;

        if (currentPlanarSpeed < maxPushSpeed)
            rb.AddForce(pushDir * pushForce, ForceMode.Force);

        float distance = toTruck.magnitude;
        float assistStrength = 1f - Mathf.Clamp01(distance / 2.0f);
        if (assistStrength > 0f)
            pushResolver.ApplyTruckPushAssist(pushDir, assistStrength);

        Vector3 clampedPlanar = Vector3.ClampMagnitude(new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z), maxPushSpeed);
        rb.linearVelocity = new Vector3(clampedPlanar.x, Mathf.Clamp(rb.linearVelocity.y, -1.5f, 1.5f), clampedPlanar.z);
        rb.linearVelocity = Vector3.Lerp(rb.linearVelocity, new Vector3(rb.linearVelocity.x, 0f, rb.linearVelocity.z), pushVelocityDamping * Time.fixedDeltaTime);

        if (dir.sqrMagnitude > 0.001f)
        {
            Quaternion targetRot = Quaternion.LookRotation(dir, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, pushTurnSpeed * Time.fixedDeltaTime);
        }
    }

    private void CacheFootOffset()
    {
        if (!autoCalculateFootOffset)
        {
            cachedFootOffset = Mathf.Max(0f, manualFootOffset);
            return;
        }

        Transform root = footReferenceRoot != null ? footReferenceRoot : transform;

        if (TryGetCapsuleFootOffset(root, out float capsuleOffset))
        {
            cachedFootOffset = Mathf.Max(0f, capsuleOffset + manualFootOffset);
            return;
        }

        if (TryGetBoundsFootOffset(root, out float boundsOffset))
        {
            cachedFootOffset = Mathf.Max(0f, boundsOffset + manualFootOffset);
            return;
        }

        cachedFootOffset = Mathf.Max(0f, manualFootOffset);
    }

    private bool TryGetCapsuleFootOffset(Transform root, out float offset)
    {
        CapsuleCollider capsule = root.GetComponent<CapsuleCollider>();

        if (capsule == null && managedPhysicsColliders != null)
        {
            for (int i = 0; i < managedPhysicsColliders.Length; i++)
            {
                if (managedPhysicsColliders[i] is CapsuleCollider cc && cc.transform == root)
                {
                    capsule = cc;
                    break;
                }
            }
        }

        if (capsule != null)
        {
            offset = Mathf.Max(0f, capsule.height * 0.5f - capsule.center.y);
            return true;
        }

        offset = 0f;
        return false;
    }

    private bool TryGetBoundsFootOffset(Transform root, out float offset)
    {
        bool found = false;
        float lowestY = float.PositiveInfinity;

        Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
        for (int i = 0; i < renderers.Length; i++)
        {
            Renderer r = renderers[i];
            if (r == null)
                continue;

            lowestY = Mathf.Min(lowestY, r.bounds.min.y);
            found = true;
        }

        if (!found)
        {
            Collider[] colliders = root.GetComponentsInChildren<Collider>(true);
            for (int i = 0; i < colliders.Length; i++)
            {
                Collider c = colliders[i];
                if (c == null || c.isTrigger)
                    continue;

                lowestY = Mathf.Min(lowestY, c.bounds.min.y);
                found = true;
            }
        }

        if (found)
        {
            offset = Mathf.Max(0f, root.position.y - lowestY);
            return true;
        }

        offset = 0f;
        return false;
    }

    public void SetHordeController(ZombieHordeController controller)
    {
        hordeController = controller;
        if (controller != null)
            target = controller.Target;
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void SetLOD(ZombieLODLevel lod)
    {
        if (CurrentLOD == lod)
            return;

        CurrentLOD = lod;
        RefreshPerformanceMode();
    }

    public void AssignRole(ZombieHordeRole role, Vector3 slot, bool aggressiveMove, TruckZombieImpactResolver resolver)
    {
        if (isDead)
        {
            CurrentRole = ZombieHordeRole.Dead;
            ApplyPerformanceMode(ZombiePerfMode.Dead);
            return;
        }

        assignedSlot = slot;
        useAggressiveMove = aggressiveMove;

        if (role == ZombieHordeRole.Knocked)
        {
            CurrentRole = ZombieHordeRole.Knocked;
            ApplyPerformanceMode(ZombiePerfMode.Knocked);
            return;
        }

        if (CurrentRole == role && role != ZombieHordeRole.Contact)
        {
            RefreshPerformanceMode();
            return;
        }

        CurrentRole = role;

        switch (role)
        {
            case ZombieHordeRole.Contact:
                if (!isKnocked && !pushingTruck)
                {
                    EnsureAgentEnabled();
                    if (agent != null)
                        agent.speed = contactMoveSpeed;
                }
                break;

            case ZombieHordeRole.Follower:
            case ZombieHordeRole.Dormant:
                if (pushingTruck)
                    StopPushing();
                if (!isKnocked)
                    StopAndDisableAgent();
                break;

            case ZombieHordeRole.Dead:
                Die();
                return;
        }

        if (resolver != null)
            pushResolver = resolver;

        RefreshPerformanceMode();
    }

    public void TickManaged(float deltaTime)
    {
        if (isDead || isKnocked || isClimbing)
            return;

        if (target == null && hordeController != null)
            target = hordeController.Target;

        switch (CurrentRole)
        {
            case ZombieHordeRole.Contact:
                TickContact();
                break;

            case ZombieHordeRole.Follower:
                TickFollower(deltaTime);
                break;

            case ZombieHordeRole.Dormant:
                TickDormant();
                break;
        }
    }

    public void TickAI(float distanceToTarget)
    {
        TickManaged(Time.deltaTime);
    }

    private void TickContact()
    {
        if (target == null)
            return;

        if (pushResolver == null && hordeController != null)
            pushResolver = hordeController.ImpactResolver;

        EnsureAgentEnabled();
        if (agent == null || !agent.enabled)
            return;

        if (pushingTruck)
        {
            if (pushResolver == null || !pushResolver.ShouldZombiePushTruck())
                StopPushing();
            return;
        }

        agent.speed = contactMoveSpeed;
        agent.isStopped = false;
        agent.SetDestination(assignedSlot);

        Vector3 toTarget = target.position - transform.position;
        toTarget.y = 0f;
        float distanceToTarget = toTarget.magnitude;

        if (distanceToTarget <= contactPushStartDistance && pushResolver != null && pushResolver.ShouldZombiePushTruck())
            StartPushing(pushResolver);
    }

    private void TickFollower(float deltaTime)
    {
        if (pushingTruck)
            StopPushing();

        StopAndDisableAgent();
        SetFollowerPhysicsState();

        Vector3 planarCurrent = transform.position;
        Vector3 planarTarget = assignedSlot;
        planarCurrent.y = 0f;
        planarTarget.y = 0f;

        Vector3 toSlot = planarTarget - planarCurrent;
        float distance = toSlot.magnitude;

        if (distance <= followSlotTolerance)
        {
            followerVelocity = Vector3.Lerp(followerVelocity, Vector3.zero, 6f * deltaTime);
            SnapToGround(deltaTime);
            return;
        }

        float speed = distance >= catchupDistance || useAggressiveMove ? followerCatchupSpeed : followerMoveSpeed;
        Vector3 desiredVelocity = toSlot.normalized * speed;
        followerVelocity = Vector3.Lerp(followerVelocity, desiredVelocity, 6f * deltaTime);

        transform.position += followerVelocity * deltaTime;
        SnapToGround(deltaTime);

        Vector3 look = new Vector3(followerVelocity.x, 0f, followerVelocity.z);
        if (look.sqrMagnitude > 0.0005f)
        {
            Quaternion targetRot = Quaternion.LookRotation(look.normalized, Vector3.up);
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, followerRotationSpeed * deltaTime);
        }
    }

    private void TickDormant()
    {
        if (pushingTruck)
            StopPushing();

        followerVelocity = Vector3.zero;
        StopAndDisableAgent();
        SetFollowerPhysicsState();
        SnapToGround(Time.deltaTime);
    }

    private void SnapToGround(float deltaTime)
    {
        Vector3 origin = transform.position + Vector3.up * groundCheckStartHeight;
        if (!Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out RaycastHit hit, groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore))
            return;

        Vector3 pos = transform.position;
        float desiredY = hit.point.y + cachedFootOffset + groundOffset;
        pos.y = Mathf.Lerp(pos.y, desiredY, groundSnapLerp * deltaTime);
        transform.position = pos;

        if (alignToGroundNormal)
        {
            float angle = Vector3.Angle(hit.normal, Vector3.up);
            if (angle <= maxGroundAlignAngle)
            {
                Vector3 forwardProjected = Vector3.ProjectOnPlane(transform.forward, hit.normal).normalized;
                if (forwardProjected.sqrMagnitude > 0.0001f)
                {
                    Quaternion groundRotation = Quaternion.LookRotation(forwardProjected, hit.normal);
                    transform.rotation = Quaternion.Slerp(transform.rotation, groundRotation, followerRotationSpeed * deltaTime);
                }
            }
        }
    }

    private float GetAnimatorInterval()
    {
        switch (CurrentLOD)
        {
            case ZombieLODLevel.Far:
                return farAnimatorUpdateInterval;
            case ZombieLODLevel.Mid:
                return midAnimatorUpdateInterval;
            default:
                return 0f;
        }
    }

    private float GetCurrentAnimationSpeed()
    {
        if ((isKnocked || pushingTruck) && rb != null && !rb.isKinematic)
            return rb.linearVelocity.magnitude;

        if (agent != null && agent.enabled)
            return agent.velocity.magnitude;

        return new Vector3(followerVelocity.x, 0f, followerVelocity.z).magnitude;
    }

    private void UpdateAnimatorParameters(float speed)
    {
        if (animator == null || !animator.enabled)
            return;

        animator.SetFloat(speedParam, speed);
        animator.SetBool(pushingParam, pushingTruck);
        animator.SetBool(climbingParam, isClimbing);
        animator.SetBool(knockedParam, isKnocked);
    }

    private void UpdateLocomotionState(float speed)
    {
        if (isKnocked || pushingTruck || isClimbing || isDead)
            return;

        if (CurrentRole == ZombieHordeRole.Dormant)
        {
            SetState(ZombieState.Idle);
            return;
        }

        if (speed < walkAnimThreshold)
            SetState(ZombieState.Idle);
        else if (speed < runAnimThreshold)
            SetState(ZombieState.Walk);
        else
            SetState(ZombieState.Run);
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
        isKnocked = true;
        dieOnLanding = false;
        CurrentRole = ZombieHordeRole.Knocked;
        pushingTruck = false;
        truckRb = null;
        followerVelocity = Vector3.zero;

        SetState(ZombieState.Knocked);
        StopAndDisableAgent();
        ApplyPerformanceMode(ZombiePerfMode.Knocked);

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.detectCollisions = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.Impulse);
        }

        PlayRandomClip(impactClips);

        if (knockRoutine != null)
            StopCoroutine(knockRoutine);

        knockRoutine = StartCoroutine(RecoverAfterUnderTruck());
    }

    private IEnumerator RecoverAfterUnderTruck()
    {
        yield return new WaitForSeconds(underTruckRecoverDelay);

        if (!IsDead)
            RecoverFromKnock(false);
    }

    public void StartPushing(TruckZombieImpactResolver resolver)
    {
        if (IsDead || isKnocked || resolver == null)
            return;

        truckRb = resolver.GetTruckRigidbody();
        if (truckRb == null)
            return;

        pushResolver = resolver;
        pushingTruck = true;

        if (reenableRoutine != null)
        {
            StopCoroutine(reenableRoutine);
            reenableRoutine = null;
        }

        StopAndDisableAgent();
        ApplyPerformanceMode(ZombiePerfMode.Contact);

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.detectCollisions = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        SetState(ZombieState.PushAttack);
        PlayRandomClip(attackClips);
    }

    public void StopPushing()
    {
        pushingTruck = false;
        truckRb = null;

        if (isDead || isKnocked)
            return;

        if (reenableRoutine != null)
            StopCoroutine(reenableRoutine);

        reenableRoutine = StartCoroutine(ReenableAgentAfterDelay());
    }

    private IEnumerator ReenableAgentAfterDelay()
    {
        yield return new WaitForSeconds(reenableAgentDelay);

        if (isDead || isKnocked || pushingTruck)
            yield break;

        SetFollowerPhysicsState();
        RefreshPerformanceMode();

        if (CurrentRole == ZombieHordeRole.Contact && CurrentLOD != ZombieLODLevel.Far)
            EnsureAgentEnabled();
    }

    public void ApplyKnockbackImpulse(Vector3 impulse, float duration, bool shouldDieOnLanding)
    {
        if (isDead)
            return;

        dieOnLanding = shouldDieOnLanding;
        isKnocked = true;
        CurrentRole = ZombieHordeRole.Knocked;
        pushingTruck = false;
        truckRb = null;
        followerVelocity = Vector3.zero;

        SetState(ZombieState.Knocked);
        StopAndDisableAgent();
        ApplyPerformanceMode(ZombiePerfMode.Knocked);

        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
            rb.detectCollisions = true;
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.AddForce(impulse, ForceMode.Impulse);
        }

        PlayRandomClip(impactClips);

        if (knockRoutine != null)
            StopCoroutine(knockRoutine);

        knockRoutine = StartCoroutine(KnockbackRoutine(duration));
    }

    private bool IsGroundedAfterKnockback()
    {
        Vector3 origin = transform.position + Vector3.up * groundCheckStartHeight;
        return Physics.SphereCast(origin, groundCheckRadius, Vector3.down, out _, groundCheckDistance, groundMask, QueryTriggerInteraction.Ignore);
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

        RecoverFromKnock(true);
    }

    private void RecoverFromKnock(bool triggerRecoverAnim)
    {
        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }

        if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, postKnockNavMeshSnapRadius, NavMesh.AllAreas))
            transform.position = hit.position;

        isKnocked = false;
        CurrentRole = ZombieHordeRole.Dormant;
        RefreshPerformanceMode();
        SnapToGround(1f);

        if (triggerRecoverAnim)
        {
            SetState(ZombieState.Recovering);
            TriggerRecoverAnimationAndSound();
            StartCoroutine(FinishRecoverState());
        }
        else
        {
            UpdateLocomotionState(GetCurrentAnimationSpeed());
        }

        knockRoutine = null;
    }

    private IEnumerator FinishRecoverState()
    {
        yield return new WaitForSeconds(recoverAnimDelay);

        if (!isDead && !isKnocked && !pushingTruck && !isClimbing)
            UpdateLocomotionState(GetCurrentAnimationSpeed());
    }

    public void Die()
    {
        if (isDead)
            return;

        isDead = true;
        CurrentRole = ZombieHordeRole.Dead;
        pushingTruck = false;
        truckRb = null;
        followerVelocity = Vector3.zero;

        if (knockRoutine != null)
            StopCoroutine(knockRoutine);

        if (reenableRoutine != null)
            StopCoroutine(reenableRoutine);

        StopAndDisableAgent();
        ApplyPerformanceMode(ZombiePerfMode.Dead);

        if (rb != null)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
            rb.useGravity = false;
            rb.detectCollisions = false;
        }

        SetState(ZombieState.Dead);
        gameObject.SetActive(false);
    }

    public void SetClimbing(bool climbing)
    {
        isClimbing = climbing;

        if (climbing)
            SetState(ZombieState.Climb);
        else if (!isDead && !isKnocked && !pushingTruck)
            UpdateLocomotionState(GetCurrentAnimationSpeed());
    }

    private void TriggerRecoverAnimationAndSound()
    {
        if (animator != null && animator.enabled && !string.IsNullOrEmpty(recoverTriggerParam))
            animator.SetTrigger(recoverTriggerParam);

        PlayRandomClip(recoverClips);
    }

    private void SetState(ZombieState newState)
    {
        if (currentState == newState)
            return;

        currentState = newState;

        if (animator != null && animator.enabled)
        {
            animator.SetBool(pushingParam, currentState == ZombieState.PushAttack);
            animator.SetBool(climbingParam, currentState == ZombieState.Climb);
            animator.SetBool(knockedParam, currentState == ZombieState.Knocked);
        }

        switch (currentState)
        {
            case ZombieState.Idle:
                TryPlayStateClip(idleClips);
                break;
            case ZombieState.Walk:
                TryPlayStateClip(walkClips);
                break;
            case ZombieState.Run:
                TryPlayStateClip(runClips);
                break;
            case ZombieState.PushAttack:
                TryPlayStateClip(attackClips);
                break;
            case ZombieState.Recovering:
                TryPlayStateClip(recoverClips);
                break;
        }
    }

    private void TryPlayStateClip(AudioClip[] clips)
    {
        if (!audioAllowed || Time.time < lastVoiceTime + minTimeBetweenVoiceClips)
            return;

        PlayRandomClip(clips);
        lastVoiceTime = Time.time;
    }

    private void PlayRandomClip(AudioClip[] clips)
    {
        if (!audioAllowed || audioSource == null || !audioSource.enabled || clips == null || clips.Length == 0)
            return;

        int index = Random.Range(0, clips.Length);
        audioSource.pitch = Random.Range(pitchRange.x, pitchRange.y);
        audioSource.PlayOneShot(clips[index]);
    }

    private void RefreshPerformanceMode()
    {
        ZombiePerfMode perfMode;

        if (isDead)
            perfMode = ZombiePerfMode.Dead;
        else if (isKnocked)
            perfMode = ZombiePerfMode.Knocked;
        else
        {
            switch (CurrentRole)
            {
                case ZombieHordeRole.Contact:
                    perfMode = ZombiePerfMode.Contact;
                    break;
                case ZombieHordeRole.Follower:
                    perfMode = CurrentLOD == ZombieLODLevel.Near ? ZombiePerfMode.NearFollower : ZombiePerfMode.FarFollower;
                    break;
                default:
                    perfMode = ZombiePerfMode.Dormant;
                    break;
            }
        }

        ApplyPerformanceMode(perfMode);
    }

    public void ApplyPerformanceMode(ZombiePerfMode mode)
    {
        CurrentPerfMode = mode;

        bool enableAgent = mode == ZombiePerfMode.Contact && !pushingTruck && !isKnocked && !isDead;
        bool enableAnimator = mode == ZombiePerfMode.Contact || mode == ZombiePerfMode.NearFollower || mode == ZombiePerfMode.Knocked;
        bool enableAudio = mode == ZombiePerfMode.Contact;
        bool enablePhysicsColliders = mode == ZombiePerfMode.Contact || mode == ZombiePerfMode.Knocked;
        bool enableExtraBehaviours = mode == ZombiePerfMode.Contact || mode == ZombiePerfMode.NearFollower || mode == ZombiePerfMode.Knocked;

        animatorAllowed = enableAnimator;
        audioAllowed = enableAudio;

        if (audioSource != null)
        {
            audioSource.enabled = enableAudio;
            if (!enableAudio)
                audioSource.Stop();
        }

        if (animator != null)
        {
            animator.enabled = enableAnimator;
            if (enableAnimator)
                nextAnimatorUpdateTime = 0f;
        }

        if (distanceDisabledBehaviours != null)
        {
            for (int i = 0; i < distanceDisabledBehaviours.Length; i++)
            {
                if (distanceDisabledBehaviours[i] != null)
                    distanceDisabledBehaviours[i].enabled = enableExtraBehaviours;
            }
        }

        if (managedPhysicsColliders != null)
        {
            for (int i = 0; i < managedPhysicsColliders.Length; i++)
            {
                if (managedPhysicsColliders[i] != null)
                    managedPhysicsColliders[i].enabled = enablePhysicsColliders;
            }
        }

        if (rb != null)
        {
            bool dynamicPhysics = mode == ZombiePerfMode.Knocked || pushingTruck;
            rb.isKinematic = !dynamicPhysics;
            rb.useGravity = dynamicPhysics;
            rb.detectCollisions = enablePhysicsColliders;

            if (!dynamicPhysics)
            {
                rb.linearVelocity = Vector3.zero;
                rb.angularVelocity = Vector3.zero;
            }
        }

        if (enableAgent)
            EnsureAgentEnabled();
        else
            StopAndDisableAgent();
    }

    private void SetFollowerPhysicsState()
    {
        if (rb == null)
            return;

        rb.isKinematic = true;
        rb.useGravity = false;
        rb.detectCollisions = false;
        rb.linearVelocity = Vector3.zero;
        rb.angularVelocity = Vector3.zero;
    }

    private void EnsureAgentEnabled()
    {
        if (agent == null)
            return;

        if (!agent.enabled)
        {
            if (NavMesh.SamplePosition(transform.position, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                transform.position = hit.position;

            agent.enabled = true;
        }

agent.isStopped = false;
    }

    private void StopAndDisableAgent()
{
    if (agent == null)
        return;

    if (agent.enabled)
    {
        agent.isStopped = true;
        agent.ResetPath();
        agent.enabled = false;
    }
}
}
