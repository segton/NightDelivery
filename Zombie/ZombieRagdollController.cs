using UnityEngine;
using UnityEngine.AI;

public class ZombieRagdollController : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Animator animator;
    [SerializeField] private NavMeshAgent agent;
    [SerializeField] private Collider rootCollider;       // root capsule collider
    [SerializeField] private Transform rootTransform;     // top-level zombie root
    [SerializeField] private Transform hips;              // pelvis / hips bone

    [Header("Ragdoll")]
    [SerializeField] private Rigidbody[] ragdollBodies;
    [SerializeField] private Collider[] ragdollColliders;

    [Header("Recovery")]
    [SerializeField] private float settleVelocityThreshold = 0.25f;
    [SerializeField] private float settleAngularThreshold = 1.0f;
    [SerializeField] private float uprightDotThreshold = 0.15f;
    [SerializeField] private float positionLift = 0.05f;
    [SerializeField] private float navMeshSampleDistance = 2.0f;

    [Header("Ground Check")]
    [SerializeField] private LayerMask groundMask = ~0;
    [SerializeField] private float groundProbeUp = 0.75f;
    [SerializeField] private float groundProbeDistance = 3.0f;

    public bool IsRagdollActive { get; private set; }

    private void Awake()
    {
        if (rootTransform == null)
            rootTransform = transform;

        IgnoreRootVsRagdollCollisions();
        SetRagdollState(false);
    }

    public void BeginRagdoll(Vector3 impulse, Vector3 hitPoint)
    {
        SetRagdollState(true);
        ApplyImpulse(impulse, hitPoint);
    }

    public bool IsSettled()
    {
        if (!IsRagdollActive || ragdollBodies == null)
            return true;

        float settleVelSqr = settleVelocityThreshold * settleVelocityThreshold;
        float settleAngSqr = settleAngularThreshold * settleAngularThreshold;

        for (int i = 0; i < ragdollBodies.Length; i++)
        {
            Rigidbody rb = ragdollBodies[i];
            if (rb == null)
                continue;

            if (rb.linearVelocity.sqrMagnitude > settleVelSqr)
                return false;

            if (rb.angularVelocity.sqrMagnitude > settleAngSqr)
                return false;
        }

        return true;
    }

    public bool IsGrounded()
    {
        if (hips == null)
            return true;

        Vector3 start = hips.position + Vector3.up * groundProbeUp;

        return Physics.Raycast(
            start,
            Vector3.down,
            groundProbeDistance,
            groundMask,
            QueryTriggerInteraction.Ignore);
    }

    public bool IsUprightEnoughToRecover()
    {
        if (hips == null)
            return true;

        return Vector3.Dot(hips.up, Vector3.up) >= uprightDotThreshold;
    }

    public void EndRagdollRecovery()
    {
        EndRagdoll();
    }

    public void EndRagdoll()
    {
        Vector3 recoverPos = GetRecoveryPosition();
        Quaternion recoverRot = GetRecoveryRotation();

        SetRagdollState(false);

        rootTransform.SetPositionAndRotation(recoverPos, recoverRot);

        if (animator != null)
            animator.Update(0f);

        if (agent != null)
        {
            agent.enabled = true;
            agent.Warp(rootTransform.position);
            agent.isStopped = false;
        }
    }

    public void ForceDisableRagdollForDeath()
    {
        SetRagdollState(false);
    }

    private void SetRagdollState(bool active)
    {
        IsRagdollActive = active;

        if (animator != null)
            animator.enabled = !active;

        if (agent != null)
        {
            if (active)
            {
                if (agent.enabled)
                {
                    agent.isStopped = true;
                    agent.ResetPath();
                    agent.enabled = false;
                }
            }
        }

        if (rootCollider != null)
            rootCollider.enabled = !active;

        if (ragdollBodies != null)
        {
            for (int i = 0; i < ragdollBodies.Length; i++)
            {
                Rigidbody rb = ragdollBodies[i];
                if (rb == null)
                    continue;

                rb.isKinematic = !active;
                rb.interpolation = RigidbodyInterpolation.Interpolate;
                rb.collisionDetectionMode = active
                    ? CollisionDetectionMode.ContinuousDynamic
                    : CollisionDetectionMode.ContinuousSpeculative;

                if (!active)
                {
                    rb.linearVelocity = Vector3.zero;
                    rb.angularVelocity = Vector3.zero;
                }
            }
        }

        if (ragdollColliders != null)
        {
            for (int i = 0; i < ragdollColliders.Length; i++)
            {
                Collider col = ragdollColliders[i];
                if (col == null)
                    continue;

                col.enabled = active;
            }
        }
    }

    private void ApplyImpulse(Vector3 impulse, Vector3 hitPoint)
    {
        if (!IsRagdollActive || ragdollBodies == null || ragdollBodies.Length == 0)
            return;

        Rigidbody bestBody = null;
        float bestDist = float.MaxValue;

        for (int i = 0; i < ragdollBodies.Length; i++)
        {
            Rigidbody rb = ragdollBodies[i];
            if (rb == null)
                continue;

            float dist = (rb.worldCenterOfMass - hitPoint).sqrMagnitude;
            if (dist < bestDist)
            {
                bestDist = dist;
                bestBody = rb;
            }
        }

        if (bestBody != null)
            bestBody.AddForceAtPosition(impulse, hitPoint, ForceMode.Impulse);
    }

    private Vector3 GetRecoveryPosition()
    {
        Vector3 pos = hips != null ? hips.position : rootTransform.position;

        Vector3 rayStart = pos + Vector3.up * groundProbeUp;
        if (Physics.Raycast(rayStart, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
            pos = hit.point + Vector3.up * positionLift;

        if (agent != null && NavMesh.SamplePosition(pos, out NavMeshHit navHit, navMeshSampleDistance, NavMesh.AllAreas))
            pos = navHit.position;

        return pos;
    }

    private Quaternion GetRecoveryRotation()
    {
        Vector3 forward = hips != null ? hips.forward : rootTransform.forward;
        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            forward = rootTransform.forward;

        forward.y = 0f;

        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;

        return Quaternion.LookRotation(forward.normalized, Vector3.up);
    }

    private void IgnoreRootVsRagdollCollisions()
    {
        if (rootCollider == null || ragdollColliders == null)
            return;

        for (int i = 0; i < ragdollColliders.Length; i++)
        {
            Collider col = ragdollColliders[i];
            if (col == null)
                continue;

            Physics.IgnoreCollision(rootCollider, col, true);
        }
    }
}