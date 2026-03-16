using System.Collections.Generic;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

public class WebGLZombieInstancedRenderer : MonoBehaviour
{
    [Header("Sources")]
    [SerializeField] private ECSZombieCrowdBootstrap bootstrap;

    [Header("Visuals")]
    [SerializeField] private Mesh idleMesh;
    [SerializeField] private Mesh runMeshA;
    [SerializeField] private Mesh runMeshB;
    [SerializeField] private Mesh runMeshC;
    [SerializeField] private Material zombieMaterial;

    [Header("Tracking")]
    [SerializeField] private Transform target;
    [SerializeField] private float maxRenderDistance = 120f;
    [SerializeField] private int maxRenderedZombies = 800;

    [Header("Scale")]
    [SerializeField] private Vector3 instanceScale = Vector3.one;

    [Header("Update")]
    [SerializeField] private int queryEveryNFrames = 1;

    [Header("Debug")]
    [SerializeField] private bool logStats = true;

    private EntityManager entityManager;
    private EntityQuery zombieQuery;
    private bool queryCreated;

    private NativeArray<LocalToWorld> cachedTransforms;
    private NativeArray<ECSZombieCrowdPose> cachedPoses;
    private bool cachedTransformsValid;
    private bool cachedPosesValid;
    private int lastZombieCount = -1;

    private readonly List<Matrix4x4> idleMatrices = new List<Matrix4x4>(1023);
    private readonly List<Matrix4x4> runAMatrices = new List<Matrix4x4>(1023);
    private readonly List<Matrix4x4> runBMatrices = new List<Matrix4x4>(1023);
    private readonly List<Matrix4x4> runCMatrices = new List<Matrix4x4>(1023);

    private const int BatchSize = 1023;

    private bool ShouldRun()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return true;
#else
        return bootstrap != null && bootstrap.UsingWebGLFallback;
#endif
    }

    private void Reset()
    {
        if (bootstrap == null)
            bootstrap = FindFirstObjectByType<ECSZombieCrowdBootstrap>();
    }

    private void Awake()
    {
        if (bootstrap == null)
            bootstrap = FindFirstObjectByType<ECSZombieCrowdBootstrap>();

        if (!ShouldRun())
        {
            enabled = false;
            return;
        }

        if (bootstrap != null)
        {
            if (idleMesh == null)
                idleMesh = bootstrap.WebGLIdleMesh;

            if (runMeshA == null)
                runMeshA = bootstrap.WebGLRunMeshA;

            if (runMeshB == null)
                runMeshB = bootstrap.WebGLRunMeshB;

            if (runMeshC == null)
                runMeshC = bootstrap.WebGLRunMeshC;

            if (zombieMaterial == null)
                zombieMaterial = bootstrap.WebGLFallbackMaterial;

            if (target == null)
                target = bootstrap.TargetTransform;
        }

        if (runMeshA == null && idleMesh != null)
            runMeshA = idleMesh;

        if (runMeshB == null && runMeshA != null)
            runMeshB = runMeshA;

        if (runMeshC == null && runMeshB != null)
            runMeshC = runMeshB;

        if (zombieMaterial != null)
            zombieMaterial.enableInstancing = true;

        if (World.DefaultGameObjectInjectionWorld == null)
        {
            Debug.LogError("[WebGLZombieInstancedRenderer] No default ECS world found.", this);
            enabled = false;
            return;
        }

        entityManager = World.DefaultGameObjectInjectionWorld.EntityManager;

        zombieQuery = entityManager.CreateEntityQuery(new EntityQueryDesc
        {
            All = new ComponentType[]
            {
                ComponentType.ReadOnly<WebGLZombieRenderTag>(),
                ComponentType.ReadOnly<LocalToWorld>(),
                ComponentType.ReadOnly<ECSZombieCrowdPose>()
            }
        });

        queryCreated = true;

        Debug.Log("[WebGLZombieInstancedRenderer] Initialized.", this);
    }

    private void OnDisable()
    {
        DisposeCache();
    }

    private void LateUpdate()
    {
        if (!ShouldRun())
            return;

        if (!queryCreated)
            return;

        if (runMeshA == null && idleMesh == null)
        {
            Debug.LogWarning("[WebGLZombieInstancedRenderer] Missing zombie meshes.", this);
            return;
        }

        if (zombieMaterial == null)
        {
            Debug.LogWarning("[WebGLZombieInstancedRenderer] Missing zombie material.", this);
            return;
        }

        if (target == null)
        {
            Debug.LogWarning("[WebGLZombieInstancedRenderer] Missing target transform.", this);
            return;
        }

        if (queryEveryNFrames > 1 && (Time.frameCount % queryEveryNFrames) != 0)
        {
            DrawCached();
            return;
        }

        RefreshCache();
        DrawCached();
    }

    private void RefreshCache()
    {
        DisposeCache();

        int count = zombieQuery.CalculateEntityCount();
        lastZombieCount = count;

        if (count <= 0)
        {
            if (logStats && Time.frameCount % 60 == 0)
                Debug.Log("[WebGLZombieInstancedRenderer] No fallback zombie entities found.", this);
            return;
        }

        cachedTransforms = zombieQuery.ToComponentDataArray<LocalToWorld>(Allocator.Persistent);
        cachedPoses = zombieQuery.ToComponentDataArray<ECSZombieCrowdPose>(Allocator.Persistent);

        cachedTransformsValid = true;
        cachedPosesValid = true;
    }

    private void DrawCached()
    {
        if (!cachedTransformsValid || !cachedPosesValid)
            return;

        if (!cachedTransforms.IsCreated || !cachedPoses.IsCreated)
            return;

        if (cachedTransforms.Length == 0 || cachedPoses.Length == 0)
            return;

        idleMatrices.Clear();
        runAMatrices.Clear();
        runBMatrices.Clear();
        runCMatrices.Clear();

        float3 targetPos = target.position;
        float maxDistSq = maxRenderDistance * maxRenderDistance;
        int rendered = 0;

        int count = math.min(cachedTransforms.Length, cachedPoses.Length);

        for (int i = 0; i < count; i++)
        {
            float4x4 ltw = cachedTransforms[i].Value;
            float3 pos = ltw.c3.xyz;

            if (math.distancesq(pos, targetPos) > maxDistSq)
                continue;

            Matrix4x4 matrix = new Matrix4x4();
            matrix.SetColumn(0, new Vector4(ltw.c0.x * instanceScale.x, ltw.c0.y * instanceScale.x, ltw.c0.z * instanceScale.x, 0f));
            matrix.SetColumn(1, new Vector4(ltw.c1.x * instanceScale.y, ltw.c1.y * instanceScale.y, ltw.c1.z * instanceScale.y, 0f));
            matrix.SetColumn(2, new Vector4(ltw.c2.x * instanceScale.z, ltw.c2.y * instanceScale.z, ltw.c2.z * instanceScale.z, 0f));
            matrix.SetColumn(3, new Vector4(ltw.c3.x, ltw.c3.y, ltw.c3.z, 1f));

            float phase = cachedPoses[i].Phase;
            int frame = GetFrameIndex(phase);

            switch (frame)
            {
                case 0:
                    idleMatrices.Add(matrix);
                    break;
                case 1:
                    runAMatrices.Add(matrix);
                    break;
                case 2:
                    runBMatrices.Add(matrix);
                    break;
                default:
                    runCMatrices.Add(matrix);
                    break;
            }

            rendered++;
            if (rendered >= maxRenderedZombies)
                break;
        }

        DrawBatchList(idleMesh, idleMatrices);
        DrawBatchList(runMeshA, runAMatrices);
        DrawBatchList(runMeshB, runBMatrices);
        DrawBatchList(runMeshC, runCMatrices);

        if (logStats && Time.frameCount % 60 == 0)
        {
            int totalDrawn = idleMatrices.Count + runAMatrices.Count + runBMatrices.Count + runCMatrices.Count;
            Debug.Log($"[WebGLZombieInstancedRenderer] Zombies total={lastZombieCount}, drawn={totalDrawn}, idle={idleMatrices.Count}, A={runAMatrices.Count}, B={runBMatrices.Count}, C={runCMatrices.Count}", this);
        }
    }

    private int GetFrameIndex(float phase)
    {
        phase = math.abs(phase);
        int frame = ((int)math.floor(phase)) % 4;
        return frame;
    }

    private void DrawBatchList(Mesh mesh, List<Matrix4x4> source)
    {
        if (mesh == null || source.Count == 0)
            return;

        int total = source.Count;

        for (int i = 0; i < total; i += BatchSize)
        {
            int count = Mathf.Min(BatchSize, total - i);
            Matrix4x4[] batch = new Matrix4x4[count];
            source.CopyTo(i, batch, 0, count);

            Graphics.DrawMeshInstanced(
                mesh,
                0,
                zombieMaterial,
                batch,
                count
            );
        }
    }

    private void DisposeCache()
    {
        if (cachedTransformsValid && cachedTransforms.IsCreated)
            cachedTransforms.Dispose();

        if (cachedPosesValid && cachedPoses.IsCreated)
            cachedPoses.Dispose();

        cachedTransforms = default;
        cachedPoses = default;
        cachedTransformsValid = false;
        cachedPosesValid = false;
    }
}