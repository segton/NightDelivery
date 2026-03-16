using System.Collections.Generic;
using UnityEngine;

public class ZombieFlowSpawner : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ZombieFlowFieldManager flowField;
    [SerializeField] private ZombieSpatialGrid spatialGrid;
    [SerializeField] private ZombieFlowSimulationManager simulationManager;
    [SerializeField] private GameObject zombiePrefab;
    [SerializeField] private Transform distanceReference;

    [Header("Spawn Area")]
    [SerializeField] private Transform centerPoint;
    [SerializeField] private Vector2 spawnAreaSize = new Vector2(40f, 40f);
    [SerializeField] private int spawnCount = 100;
    [SerializeField] private float ySpawnOffset = 20f;

    [Header("Grounding")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float groundProbeDistance = 100f;
    [SerializeField] private float spawnFootOffset = 0.95f;

    [Header("Spacing")]
    [SerializeField] private float minSpawnSeparation = 2f;
    [SerializeField] private int maxSpawnAttemptsPerZombie = 20;

    [Header("Randomization")]
    [SerializeField] private bool randomYaw = true;

    [Header("Debug")]
    [SerializeField] private bool spawnOnStart = true;
    [SerializeField] private bool logGroundMisses = false;

    private readonly List<ZombieFlowAgent> spawnedAgents = new();
    private readonly List<Vector3> usedSpawnPoints = new();

    private void Start()
    {
        if (spawnOnStart)
            SpawnAll();
    }

    [ContextMenu("Spawn All")]
    public void SpawnAll()
    {
        if (zombiePrefab == null || flowField == null || spatialGrid == null)
        {
            Debug.LogWarning("ZombieFlowSpawner is missing required references.");
            return;
        }

        ClearSpawned();
        usedSpawnPoints.Clear();

        Vector3 center = centerPoint != null ? centerPoint.position : transform.position;

        for (int i = 0; i < spawnCount; i++)
        {
            Vector3 spawnPos = FindValidSpawnPosition(center);

            Quaternion rot = randomYaw
                ? Quaternion.Euler(0f, Random.Range(0f, 360f), 0f)
                : Quaternion.identity;

            GameObject go = Instantiate(zombiePrefab, spawnPos, rot);
            go.transform.position = spawnPos;
            go.transform.rotation = rot;

            ZombieFlowAgent agent = go.GetComponent<ZombieFlowAgent>();
            if (agent == null)
            {
                Debug.LogWarning($"Spawned prefab '{zombiePrefab.name}' has no ZombieFlowAgent.");
                Destroy(go);
                continue;
            }

            agent.Initialize(flowField, spatialGrid);
            spawnedAgents.Add(agent);

            ZombieCrowdPoseRenderer poseRenderer = go.GetComponent<ZombieCrowdPoseRenderer>();
            if (poseRenderer != null && distanceReference != null)
                poseRenderer.SetDistanceReference(distanceReference);

            if (simulationManager != null)
                simulationManager.RegisterAgent(agent);
        }
    }

    [ContextMenu("Clear Spawned")]
    public void ClearSpawned()
    {
        if (simulationManager != null)
        {
            for (int i = 0; i < spawnedAgents.Count; i++)
            {
                if (spawnedAgents[i] != null)
                    simulationManager.UnregisterAgent(spawnedAgents[i]);
            }
        }

        for (int i = spawnedAgents.Count - 1; i >= 0; i--)
        {
            if (spawnedAgents[i] != null)
                Destroy(spawnedAgents[i].gameObject);
        }

        spawnedAgents.Clear();
    }

    private Vector3 FindValidSpawnPosition(Vector3 center)
    {
        for (int attempt = 0; attempt < maxSpawnAttemptsPerZombie; attempt++)
        {
            Vector3 candidate = GetRandomGroundedPosition(center);

            if (IsFarEnoughFromOthers(candidate))
            {
                usedSpawnPoints.Add(candidate);
                return candidate;
            }
        }

        Vector3 fallback = GetRandomGroundedPosition(center);
        usedSpawnPoints.Add(fallback);
        return fallback;
    }

    private Vector3 GetRandomGroundedPosition(Vector3 center)
    {
        Vector3 pos = center + new Vector3(
            Random.Range(-spawnAreaSize.x * 0.5f, spawnAreaSize.x * 0.5f),
            ySpawnOffset,
            Random.Range(-spawnAreaSize.y * 0.5f, spawnAreaSize.y * 0.5f)
        );

        if (Physics.Raycast(pos, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
        {
            pos.y = hit.point.y + spawnFootOffset;
        }
        else
        {
            if (logGroundMisses)
                Debug.LogWarning($"Ground raycast missed at XZ ({pos.x:F2}, {pos.z:F2}).");

            pos.y = center.y;
        }

        return pos;
    }

    private bool IsFarEnoughFromOthers(Vector3 candidate)
    {
        float minSqr = minSpawnSeparation * minSpawnSeparation;

        for (int i = 0; i < usedSpawnPoints.Count; i++)
        {
            Vector3 delta = usedSpawnPoints[i] - candidate;
            delta.y = 0f;

            if (delta.sqrMagnitude < minSqr)
                return false;
        }

        return true;
    }

    private void OnDrawGizmosSelected()
    {
        Vector3 center = centerPoint != null ? centerPoint.position : transform.position;
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireCube(center, new Vector3(spawnAreaSize.x, 0.2f, spawnAreaSize.y));
    }
}