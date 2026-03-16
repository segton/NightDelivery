using System.Collections.Generic;
using UnityEngine;

public class ZombieHordeController : MonoBehaviour
{
    public static ZombieHordeController Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform target;
    [SerializeField] private TruckZombieImpactResolver impactResolver;

    [Header("Assignment Refresh")]
    [SerializeField] private float refreshInterval = 0.15f;
    [SerializeField] private float maxActiveDistance = 60f;
    [SerializeField] private float despawnDistance = 110f;

    [Header("Role Caps")]
    [SerializeField] private int maxContactZombies = 10;
    [SerializeField] private int maxFollowerZombies = 40;

    [Header("Contact Ring")]
    [SerializeField] private float contactRadius = 2.8f;
    [SerializeField] private float contactForwardBias = 0.2f;
    [SerializeField] private float contactAngleJitter = 6f;

    [Header("Follower Rings")]
    [SerializeField] private float followerRadiusStart = 4.5f;
    [SerializeField] private float followerRadiusStep = 1.75f;
    [SerializeField] private int followerRingCapacity = 14;
    [SerializeField] private float followerForwardBias = -0.6f;
    [SerializeField] private float followerAngleJitter = 9f;

    [Header("Shared Perception")]
    [SerializeField] private float losCheckHeight = 1.2f;
    [SerializeField] private LayerMask lineOfSightBlockMask;
    [SerializeField] private float losRefreshInterval = 0.25f;

    private readonly List<ZombieAgent> zombies = new List<ZombieAgent>(256);
    private readonly List<ZombieAgent> candidates = new List<ZombieAgent>(256);
    private readonly List<Vector3> contactSlots = new List<Vector3>(32);
    private readonly List<Vector3> followerSlots = new List<Vector3>(128);
    private readonly List<ZombieAgent> unassigned = new List<ZombieAgent>(256);

    private float nextRefreshTime;
    private float nextLosRefreshTime;
    private bool sharedHasLineOfSight = true;

    public Transform Target => target;
    public TruckZombieImpactResolver ImpactResolver => impactResolver;
    public bool SharedHasLineOfSight => sharedHasLineOfSight;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else if (Instance != this)
        {
            Destroy(gameObject);
            return;
        }
    }

    private void OnValidate()
    {
        refreshInterval = Mathf.Max(0.05f, refreshInterval);
        losRefreshInterval = Mathf.Max(0.05f, losRefreshInterval);
        maxActiveDistance = Mathf.Max(1f, maxActiveDistance);
        despawnDistance = Mathf.Max(maxActiveDistance, despawnDistance);
        maxContactZombies = Mathf.Max(0, maxContactZombies);
        maxFollowerZombies = Mathf.Max(0, maxFollowerZombies);
        followerRingCapacity = Mathf.Max(1, followerRingCapacity);
    }

    private void Update()
    {
        if (target == null)
            return;

        if (Time.time >= nextLosRefreshTime)
        {
            sharedHasLineOfSight = ComputeSharedLineOfSight();
            nextLosRefreshTime = Time.time + losRefreshInterval;
        }

        if (Time.time >= nextRefreshTime)
        {
            RefreshAssignments();
            nextRefreshTime = Time.time + refreshInterval;
        }
    }

    public void SetTarget(Transform newTarget)
    {
        target = newTarget;
    }

    public void SetImpactResolver(TruckZombieImpactResolver resolver)
    {
        impactResolver = resolver;
    }

    public void Register(ZombieAgent zombie)
    {
        if (zombie == null || zombies.Contains(zombie))
            return;

        zombies.Add(zombie);
        zombie.SetHordeController(this);
    }

    public void Unregister(ZombieAgent zombie)
    {
        zombies.Remove(zombie);
    }

    private void RefreshAssignments()
    {
        candidates.Clear();

        Vector3 targetPos = target.position;
        float maxActiveDistanceSqr = maxActiveDistance * maxActiveDistance;
        float despawnDistanceSqr = despawnDistance * despawnDistance;

        for (int i = zombies.Count - 1; i >= 0; i--)
        {
            ZombieAgent zombie = zombies[i];
            if (zombie == null)
            {
                zombies.RemoveAt(i);
                continue;
            }

            if (!zombie.gameObject.activeInHierarchy)
                continue;

            if (zombie.IsDead)
            {
                zombie.AssignRole(ZombieAgent.ZombieHordeRole.Dead, zombie.transform.position, false, impactResolver);
                continue;
            }

            if (zombie.IsKnocked)
            {
                zombie.AssignRole(ZombieAgent.ZombieHordeRole.Knocked, zombie.transform.position, false, impactResolver);
                continue;
            }

            float sqrDistance = (zombie.transform.position - targetPos).sqrMagnitude;

            if (sqrDistance > despawnDistanceSqr)
            {
                zombie.gameObject.SetActive(false);
                continue;
            }

            if (sqrDistance <= maxActiveDistanceSqr)
                candidates.Add(zombie);
            else
                zombie.AssignRole(ZombieAgent.ZombieHordeRole.Dormant, zombie.transform.position, false, impactResolver);
        }

        candidates.Sort((a, b) =>
        {
            float da = (a.transform.position - targetPos).sqrMagnitude;
            float db = (b.transform.position - targetPos).sqrMagnitude;
            return da.CompareTo(db);
        });

        BuildSlots(contactSlots, Mathf.Min(maxContactZombies, candidates.Count), true);
        int remainingForFollowers = Mathf.Max(0, Mathf.Min(maxFollowerZombies, candidates.Count - contactSlots.Count));
        BuildSlots(followerSlots, remainingForFollowers, false);

        unassigned.Clear();
        unassigned.AddRange(candidates);

        AssignClosestToSlots(contactSlots, ZombieAgent.ZombieHordeRole.Contact, true);
        AssignClosestToSlots(followerSlots, ZombieAgent.ZombieHordeRole.Follower, sharedHasLineOfSight);

        for (int i = 0; i < unassigned.Count; i++)
            unassigned[i].AssignRole(ZombieAgent.ZombieHordeRole.Dormant, unassigned[i].transform.position, false, impactResolver);
    }

    private void BuildSlots(List<Vector3> slots, int count, bool contact)
    {
        slots.Clear();
        if (target == null || count <= 0)
            return;

        Vector3 center = target.position;
        Vector3 forward = target.forward;
        forward.y = 0f;
        if (forward.sqrMagnitude < 0.001f)
            forward = Vector3.forward;
        forward.Normalize();

        Vector3 right = Vector3.Cross(Vector3.up, forward);

        if (contact)
        {
            for (int i = 0; i < count; i++)
            {
                float angle = (360f / Mathf.Max(1, count)) * i + Mathf.Sin(i * 1.71f) * contactAngleJitter;
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 dir = rot * forward;
                Vector3 slot = center + dir * contactRadius + forward * contactForwardBias;
                slot.y = center.y;
                slots.Add(slot);
            }
            return;
        }

        int created = 0;
        int ring = 0;
        while (created < count)
        {
            int ringCount = Mathf.Min(followerRingCapacity + ring * 4, count - created);
            float radius = followerRadiusStart + ring * followerRadiusStep;
            float ringAngleOffset = ring * 11.5f;

            for (int i = 0; i < ringCount && created < count; i++)
            {
                float angle = ringAngleOffset + (360f / Mathf.Max(1, ringCount)) * i + Mathf.Sin((created + 1) * 1.37f) * followerAngleJitter;
                Quaternion rot = Quaternion.AngleAxis(angle, Vector3.up);
                Vector3 dir = rot * forward;
                Vector3 slot = center + dir * radius + forward * followerForwardBias + right * Mathf.Sin(created * 0.73f) * 0.35f;
                slot.y = center.y;
                slots.Add(slot);
                created++;
            }

            ring++;
        }
    }

    private void AssignClosestToSlots(List<Vector3> slots, ZombieAgent.ZombieHordeRole role, bool aggressiveMove)
    {
        for (int i = 0; i < slots.Count; i++)
        {
            int bestIndex = -1;
            float bestDistance = float.MaxValue;

            for (int j = 0; j < unassigned.Count; j++)
            {
                ZombieAgent zombie = unassigned[j];
                float sqrDistance = (zombie.transform.position - slots[i]).sqrMagnitude;
                if (sqrDistance < bestDistance)
                {
                    bestDistance = sqrDistance;
                    bestIndex = j;
                }
            }

            if (bestIndex < 0)
                break;

            ZombieAgent chosen = unassigned[bestIndex];
            unassigned.RemoveAt(bestIndex);
            chosen.AssignRole(role, slots[i], aggressiveMove, impactResolver);
        }
    }

    private bool ComputeSharedLineOfSight()
    {
        if (target == null)
            return true;

        Vector3 targetPoint = target.position + Vector3.up * 1.0f;
        Vector3 center = GetHordeCenter();
        Vector3 toTarget = target.position - center;
        toTarget.y = 0f;

        Vector3 right = toTarget.sqrMagnitude > 0.001f
            ? Vector3.Cross(Vector3.up, toTarget.normalized)
            : Vector3.right;

        Vector3[] origins =
        {
            center + Vector3.up * losCheckHeight,
            center + right * 2.0f + Vector3.up * losCheckHeight,
            center - right * 2.0f + Vector3.up * losCheckHeight
        };

        for (int i = 0; i < origins.Length; i++)
        {
            Vector3 dir = targetPoint - origins[i];
            float dist = dir.magnitude;
            if (dist <= 0.01f)
                return true;

            dir /= dist;
            if (!Physics.Raycast(origins[i], dir, dist, lineOfSightBlockMask, QueryTriggerInteraction.Ignore))
                return true;
        }

        return false;
    }

    private Vector3 GetHordeCenter()
    {
        Vector3 sum = Vector3.zero;
        int count = 0;

        for (int i = 0; i < zombies.Count; i++)
        {
            ZombieAgent zombie = zombies[i];
            if (zombie == null || zombie.IsDead || !zombie.gameObject.activeInHierarchy)
                continue;

            sum += zombie.transform.position;
            count++;
        }

        if (count == 0)
            return transform.position;

        return sum / count;
    }
}
