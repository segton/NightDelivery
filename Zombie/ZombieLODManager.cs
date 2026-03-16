using System.Collections.Generic;
using UnityEngine;

public class ZombieLODManager : MonoBehaviour
{
    public static ZombieLODManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform target; 
    [SerializeField] private ZombieHordeController hordeController;

    [Header("LOD Distances")]
    [SerializeField] private float nearDistance = 20f;
    [SerializeField] private float midDistance = 50f;

    [Header("Update")]
    [SerializeField] private float lodRefreshInterval = 0.6f;
    [SerializeField] private int nearLogicBuckets = 1;
    [SerializeField] private int midLogicBuckets = 3;
    [SerializeField] private int farLogicBuckets = 12;

    [Header("Debug")]
    [SerializeField] private bool logCounts = false;

    private readonly List<ZombieAgent> zombies = new List<ZombieAgent>();
    private float nextLodRefreshTime;
    private int currentBucket;
    private float nearDistanceSqr;
    private float midDistanceSqr;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }

        RebuildDistanceCache();
    }

    private void OnValidate()
    {
        nearLogicBuckets = Mathf.Max(1, nearLogicBuckets);
        midLogicBuckets = Mathf.Max(1, midLogicBuckets);
        farLogicBuckets = Mathf.Max(1, farLogicBuckets);
        lodRefreshInterval = Mathf.Max(0.05f, lodRefreshInterval);
        nearDistance = Mathf.Max(0f, nearDistance);
        midDistance = Mathf.Max(nearDistance, midDistance);
        RebuildDistanceCache();
    }

    private void Start()
    {
        if (hordeController == null)
            hordeController = ZombieHordeController.Instance;

        if (hordeController != null)
            hordeController.SetTarget(target);

        ZombieAgent[] found = FindObjectsByType<ZombieAgent>(FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
            Register(found[i]);

        RefreshZombieLODs();
    }

    private void Update()
    {
        if (target == null)
            return;

        if (Time.time >= nextLodRefreshTime)
        {
            RefreshZombieLODs();
            nextLodRefreshTime = Time.time + lodRefreshInterval;
        }

        currentBucket++;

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

            switch (zombie.CurrentLOD)
            {
                case ZombieAgent.ZombieLODLevel.Near:
                    if ((currentBucket + i) % nearLogicBuckets == 0)
                        zombie.TickManaged(Time.deltaTime * nearLogicBuckets);
                    break;

                case ZombieAgent.ZombieLODLevel.Mid:
                    if ((currentBucket + i) % midLogicBuckets == 0)
                        zombie.TickManaged(Time.deltaTime * midLogicBuckets);
                    break;

                case ZombieAgent.ZombieLODLevel.Far:
                    if ((currentBucket + i) % farLogicBuckets == 0)
                        zombie.TickManaged(Time.deltaTime * farLogicBuckets);
                    break;
            }
        }
    }

    private void RefreshZombieLODs()
    {
        if (target == null)
            return;

        int nearCount = 0;
        int midCount = 0;
        int farCount = 0;
        Vector3 targetPos = target.position;

        for (int i = zombies.Count - 1; i >= 0; i--)
        {
            ZombieAgent zombie = zombies[i];
            if (zombie == null)
            {
                zombies.RemoveAt(i);
                continue;
            }

            float sqrDistance = (zombie.transform.position - targetPos).sqrMagnitude;
            if (sqrDistance <= nearDistanceSqr)
            {
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Near);
                nearCount++;
            }
            else if (sqrDistance <= midDistanceSqr)
            {
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Mid);
                midCount++;
            }
            else
            {
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Far);
                farCount++;
            }
        }

        if (logCounts)
            Debug.Log($"[ZombieLODManager] Near: {nearCount}, Mid: {midCount}, Far: {farCount}");
    }

    public void Register(ZombieAgent zombie)
    {
        if (zombie == null || zombies.Contains(zombie))
            return;

        zombies.Add(zombie);
        zombie.SetTarget(target);

        if (hordeController == null)
            hordeController = ZombieHordeController.Instance;

        if (hordeController != null)
            hordeController.Register(zombie);
    }

    public void Unregister(ZombieAgent zombie)
    {
        zombies.Remove(zombie);

        if (hordeController == null)
            hordeController = ZombieHordeController.Instance;

        if (hordeController != null)
            hordeController.Unregister(zombie);
    }

    private void RebuildDistanceCache()
    {
        nearDistanceSqr = nearDistance * nearDistance;
        midDistanceSqr = midDistance * midDistance;
    }
}
