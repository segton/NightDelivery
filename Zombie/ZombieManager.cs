using System.Collections.Generic;
using UnityEngine;

public class ZombieManager : MonoBehaviour
{
    public static ZombieManager Instance { get; private set; }

    [Header("References")]
    [SerializeField] private Transform truckTransform;

    [Header("LOD Distances")]
    [SerializeField] private float nearRange = 20f;
    [SerializeField] private float midRange = 50f;

    [Header("Update")]
    [SerializeField] private float lodRefreshInterval = 0.5f;
    [SerializeField] private int logicBuckets = 4;

    private readonly List<ZombieAgent> zombies = new List<ZombieAgent>();
    private float nextLodRefreshTime;
    private int currentBucket;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Start()
    {
        ZombieAgent[] found = FindObjectsByType<ZombieAgent>(FindObjectsSortMode.None);
        for (int i = 0; i < found.Length; i++)
        {
            Register(found[i]);
        }

        RefreshZombieLODs();
    }

    private void Update()
    {
        if (truckTransform == null)
            return;

        if (Time.time >= nextLodRefreshTime)
        {
            RefreshZombieLODs();
            nextLodRefreshTime = Time.time + lodRefreshInterval;
        }

        currentBucket = (currentBucket + 1) % Mathf.Max(1, logicBuckets);

        for (int i = 0; i < zombies.Count; i++)
        {
            ZombieAgent zombie = zombies[i];
            if (zombie == null || !zombie.gameObject.activeInHierarchy)
                continue;

            if ((i % logicBuckets) != currentBucket)
                continue;

            float distance = Vector3.Distance(zombie.transform.position, truckTransform.position);
            zombie.TickAI(distance);
        }
    }

    private void RefreshZombieLODs()
    {
        for (int i = 0; i < zombies.Count; i++)
        {
            ZombieAgent zombie = zombies[i];
            if (zombie == null)
                continue;

            float distance = Vector3.Distance(zombie.transform.position, truckTransform.position);

            if (distance <= nearRange)
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Near);
            else if (distance <= midRange)
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Mid);
            else
                zombie.SetLOD(ZombieAgent.ZombieLODLevel.Far);
        }
    }

    public void Register(ZombieAgent zombie)
    {
        if (zombie == null || zombies.Contains(zombie))
            return;

        zombies.Add(zombie);
        zombie.SetTarget(truckTransform);
    }

    public void Unregister(ZombieAgent zombie)
    {
        zombies.Remove(zombie);
    }
}