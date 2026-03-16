using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;
using Unity.Transforms;
using UnityEngine;
using UnityEngine.Rendering;

using Random = UnityEngine.Random;

public class ECSZombieCrowdBootstrap : MonoBehaviour
{

    [SerializeField] private TruckController truckController;

    [Header("Garage Mode")]
    [SerializeField] private bool disableZombieTrackingInGarage = true;
    [SerializeField] private Vector3 garageIgnoreTarget = new Vector3(0f, -10000f, 0f);

    [Header("Far Behavior")]
    [SerializeField] private float farMoveSpeedMultiplier = 0.55f;
    [SerializeField] private bool farZombiesIgnoreObstacles = true;
    [SerializeField] private float obstacleEnableRadius = 22f;

    [Header("Rendering")]
    [SerializeField] private Material crowdMaterial;
    [SerializeField] private Mesh idlePose;
    [SerializeField] private Mesh runPoseA;
    [SerializeField] private Mesh runPoseB;
    [SerializeField] private Mesh runPoseC;

    [Header("WebGL Fallback")]
    [SerializeField] private bool forceWebGLFallbackInEditor = false;

    [Header("Target")]
    [SerializeField] private Transform truck;
    [SerializeField] private Rigidbody truckRigidbody;
    [SerializeField] private BoxCollider truckBodyCollider;
    [SerializeField] private BoxCollider truckKillCollider;
    [SerializeField] private ZombieHordeFlowFieldManager flowFieldManager;

    [Header("Zombie Kill Settings")]
    [SerializeField] private float killSpeedThresholdKmh = 10f;

    [Header("Spawn")]
    [SerializeField] private int spawnCount = 5000;
    [SerializeField] private Vector2 spawnArea = new Vector2(120f, 120f);
    [SerializeField] private float spawnY = 0f;
    [SerializeField] private Vector3 center = Vector3.zero;

    [Header("Spawn Limits")]
    [SerializeField] private int webGLSpawnCount = 1200;
    [SerializeField] private int minimumSpawnCount = 300;
    [SerializeField, Range(0.1f, 1f)] private float webGLSpawnMultiplier = 1f;

    [Header("Movement")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float acceleration = 8f;
    [SerializeField] private float jitterRadius = 0.25f;

    [Header("Crowd Spacing")]
    [SerializeField] private float truckAvoidDistance = 1.0f;
    [SerializeField] private float truckAvoidWeight = 0.8f;
    [SerializeField] private float truckSideFlowWeight = 0.45f;
    [SerializeField] private float chaseSlowRadius = 3f;
    [SerializeField, Range(0.05f, 1f)] private float minChaseSpeedFactor = 0.4f;

    [Header("Near Crowd")]
    [SerializeField] private float nearBehaviorRadius = 7f;
    [SerializeField] private float nearSeparationRadius = 1.0f;
    [SerializeField] private float nearSeparationWeight = 1.5f;

    [Header("Outer Ring Band")]
    [SerializeField] private float outerRingInnerRadius = 10f;
    [SerializeField] private float outerRingOuterRadius = 18f;
    [SerializeField] private float outerRingTangentialWeight = 1.0f;
    [SerializeField] private float outerRingRadialWeight = 0.7f;
    [SerializeField] private float outerRingFlowWeight = 0.9f;
    [SerializeField] private float outerRingJitterStrength = 0.08f;
    [SerializeField] private float outerSeparationRadius = 0.8f;
    [SerializeField] private float outerSeparationWeight = 0.45f;
    [SerializeField] private float chaseActivationRadius = 35f;

    [Header("Truck Contact")]
    [SerializeField] private float truckContactShell = 0.08f;
    [SerializeField] private float truckStopShell = 0.50f;

    [Header("Obstacle Avoidance")]
    [SerializeField] private LayerMask obstacleMask;
    [SerializeField] private float obstacleDetectDistance = 1.6f;
    [SerializeField] private float obstacleAvoidWeight = 3.2f;
    [SerializeField] private float maxClimbHeight = 0.4f;

    [Header("Update Intervals")]
    [SerializeField] private int nearGroundInterval = 1;
    [SerializeField] private int farGroundInterval = 4;
    [SerializeField] private int nearObstacleInterval = 1;
    [SerializeField] private int farObstacleInterval = 5;

    [Header("Fallback Truck Body Box")]
    [SerializeField] private Vector3 truckBodyCenterLocal = new Vector3(0f, 0.6f, 0f);
    [SerializeField] private Vector3 truckBodyHalfExtents = new Vector3(1.35f, 1.6f, 4.8f);

    [Header("Fallback Truck Kill Box")]
    [SerializeField] private Vector3 truckKillCenterLocal = new Vector3(0f, 0.25f, 0.1f);
    [SerializeField] private Vector3 truckKillHalfExtents = new Vector3(1.15f, 0.7f, 4.2f);

    [Header("Grounding")]
    [SerializeField] private LayerMask groundMask;
    [SerializeField] private float groundProbeHeight = 40f;
    [SerializeField] private float groundProbeDistance = 100f;
    [SerializeField] private float footOffset = 0.95f;
    [SerializeField] private float runtimeProbeUp = 3f;
    [SerializeField] private float runtimeProbeDown = 10f;
    [SerializeField] private float groundSnapLerp = 12f;

    [Header("Visual Offset Fix")]
    [SerializeField] private Vector3 visualPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 visualRotationOffsetEuler = new Vector3(-90f, 0f, 0f);
    [SerializeField] private float visualScale = 1f;

    [Header("Animation")]
    [SerializeField] private float runPhaseSpeed = 8f;

    [Header("Rendering Settings")]
    [SerializeField] private bool castShadows = false;
    [SerializeField] private bool receiveShadows = false;

    private EntityManager em;
    private Entity prototype;
    private bool bootstrapped;

    public static LayerMask RuntimeGroundMask;
    public static LayerMask RuntimeObstacleMask;
    public Mesh WebGLIdleMesh => idlePose;
    public Mesh WebGLRunMeshA => runPoseA;
    public Mesh WebGLRunMeshB => runPoseB;
    public Mesh WebGLRunMeshC => runPoseC != null ? runPoseC : runPoseB;

    public Mesh WebGLFallbackMesh => runPoseA != null ? runPoseA : idlePose;
    public Material WebGLFallbackMaterial => crowdMaterial;
    public Transform TargetTransform => truck;
    public bool UsingWebGLFallback => ShouldUseWebGLFallback();

    private void Start()
    {
        World world = World.DefaultGameObjectInjectionWorld;
        if (world == null)
            return;

        em = world.EntityManager;

        RuntimeGroundMask = groundMask;
        RuntimeObstacleMask = obstacleMask;

        CreateOrReplaceTargetSingleton();
        ClearExistingZombies();

        CreatePrototype();
        if (prototype == Entity.Null)
        {
            Debug.LogError("Prototype creation failed. Crowd will not spawn.");
            return;
        }

        int effectiveSpawnCount = GetEffectiveSpawnCount();
        Debug.Log($"[ECSZombieCrowdBootstrap] Spawning {effectiveSpawnCount} zombies. WebGLFallback={ShouldUseWebGLFallback()}", this);
        SpawnCrowd(effectiveSpawnCount);

        if (flowFieldManager != null && truck != null)
            flowFieldManager.Initialize(truck);

        bootstrapped = true;

        EntityQuery stateQuery = em.CreateEntityQuery(typeof(ZombieGlobalState));
        using var stateEntities = stateQuery.ToEntityArray(Unity.Collections.Allocator.Temp);

        if (stateEntities.Length == 0)
        {
            Entity stateEntity = em.CreateEntity(typeof(ZombieGlobalState));
            em.SetComponentData(stateEntity, new ZombieGlobalState { FreezeZombies = false });
        }
        else
        {
            em.SetComponentData(stateEntities[0], new ZombieGlobalState { FreezeZombies = false });

            for (int i = 1; i < stateEntities.Length; i++)
                em.DestroyEntity(stateEntities[i]);
        }
    }
    private void UpdateZombieFreezeState()
    {
        if (truckController == null)
            return;

        bool freeze = !truckController.allowInput;

        EntityQuery q = em.CreateEntityQuery(typeof(ZombieGlobalState));
        if (q.IsEmptyIgnoreFilter)
            return;

        Entity e = q.GetSingletonEntity();
        ZombieGlobalState state = em.GetComponentData<ZombieGlobalState>(e);
        state.FreezeZombies = freeze;
        em.SetComponentData(e, state);
    }
    private void ClearExistingZombies()
    {
        EntityQuery query = em.CreateEntityQuery(typeof(ECSZombieCrowdTag));

        if (!query.IsEmptyIgnoreFilter)
        {
            int count = query.CalculateEntityCount();
            Debug.Log($"[ECSZombieCrowdBootstrap] Clearing {count} existing zombies.");

            em.DestroyEntity(query);
        }
    }
    private void Update()
    {
        if (!bootstrapped || truck == null)
            return;
        UpdateZombieFreezeState();
        CreateOrReplaceTargetSingleton();

    }

    private int GetEffectiveSpawnCount()
    {
        int result = spawnCount;

        if (ShouldUseWebGLFallback())
        {
            int scaled = Mathf.RoundToInt(spawnCount * webGLSpawnMultiplier);

            if (webGLSpawnCount > 0)
                scaled = Mathf.Min(scaled, webGLSpawnCount);

            result = Mathf.Max(minimumSpawnCount, scaled);
        }

        return Mathf.Max(1, result);
    }
    private bool ShouldUseWebGLFallback()
    {
#if UNITY_WEBGL && !UNITY_EDITOR
        return true;
#else
        return forceWebGLFallbackInEditor;
#endif
    }


    private void CreateOrReplaceTargetSingleton()
    {
        bool inGarageMode = disableZombieTrackingInGarage &&
                            truckController != null &&
                            !truckController.allowInput;

        float3 forward = truck != null ? (float3)truck.forward : new float3(0f, 0f, 1f);
        float3 right = truck != null ? (float3)truck.right : new float3(1f, 0f, 0f);

        forward.y = 0f;
        right.y = 0f;

        if (math.lengthsq(forward) < 0.0001f) forward = new float3(0f, 0f, 1f);
        if (math.lengthsq(right) < 0.0001f) right = new float3(1f, 0f, 0f);

        forward = math.normalize(forward);
        right = math.normalize(right);

        float3 truckPos = truck != null ? (float3)truck.position : float3.zero;

        float3 bodyCenter;
        float3 bodyHalf;
        GetWorldBox(truckBodyCollider, truckBodyCenterLocal, truckBodyHalfExtents, out bodyCenter, out bodyHalf);

        float3 killCenter;
        float3 killHalf;
        GetWorldBox(truckKillCollider, truckKillCenterLocal, truckKillHalfExtents, out killCenter, out killHalf);

        float currentTruckSpeedMps = 0f;
        if (truckRigidbody != null)
            currentTruckSpeedMps = truckRigidbody.linearVelocity.magnitude;

        float killSpeedThresholdMps = Mathf.Max(0f, killSpeedThresholdKmh) / 3.6f;

        if (inGarageMode)
        {
            truckPos = (float3)garageIgnoreTarget;
            bodyCenter = (float3)garageIgnoreTarget;
            killCenter = (float3)garageIgnoreTarget;
            bodyHalf = float3.zero;
            killHalf = float3.zero;
            currentTruckSpeedMps = 0f;
        }

        EntityQuery q = em.CreateEntityQuery(typeof(ECSZombieCrowdTarget));

        ECSZombieCrowdTarget data = new ECSZombieCrowdTarget
        {
            Position = truckPos,
            Forward = forward,
            Right = right,
            BodyCenter = bodyCenter,
            KillCenter = killCenter,
            BodyHalfExtents = bodyHalf,
            KillHalfExtents = killHalf,
            KillSpeedThresholdMps = killSpeedThresholdMps,
            CurrentTruckSpeedMps = currentTruckSpeedMps
        };

        if (q.IsEmptyIgnoreFilter)
        {
            Entity e = em.CreateEntity(typeof(ECSZombieCrowdTarget));
            em.SetComponentData(e, data);
        }
        else
        {
            em.SetComponentData(q.GetSingletonEntity(), data);
        }
    }

    private void GetWorldBox(
        BoxCollider source,
        Vector3 fallbackCenterLocal,
        Vector3 fallbackHalfExtents,
        out float3 worldCenter,
        out float3 worldHalf)
    {
        if (truck != null && source != null)
        {
            Transform t = source.transform;
            Vector3 scale = t.lossyScale;
            Vector3 absScale = new Vector3(Mathf.Abs(scale.x), Mathf.Abs(scale.y), Mathf.Abs(scale.z));
            Vector3 scaledSize = Vector3.Scale(source.size, absScale);

            worldCenter = t.TransformPoint(source.center);
            worldHalf = scaledSize * 0.5f;
        }
        else
        {
            float3 truckPos = truck != null ? (float3)truck.position : float3.zero;
            float3 right = truck != null ? (float3)truck.right : new float3(1f, 0f, 0f);
            float3 forward = truck != null ? (float3)truck.forward : new float3(0f, 0f, 1f);

            worldCenter =
                truckPos +
                right * fallbackCenterLocal.x +
                new float3(0f, fallbackCenterLocal.y, 0f) +
                forward * fallbackCenterLocal.z;

            worldHalf = fallbackHalfExtents;
        }
    }

    private void CreatePrototype()
    {
        bool useWebGLFallback = ShouldUseWebGLFallback();

        if (!useWebGLFallback && (crowdMaterial == null || idlePose == null || runPoseA == null || runPoseB == null))
        {
            Debug.LogError("ECSZombieCrowdBootstrap is missing material or required baked meshes.");
            prototype = Entity.Null;
            return;
        }

        prototype = em.CreateEntity();

        if (!useWebGLFallback)
        {
            RenderMeshDescription desc = new RenderMeshDescription(
                shadowCastingMode: castShadows ? ShadowCastingMode.On : ShadowCastingMode.Off,
                receiveShadows: receiveShadows
            );

            Mesh[] meshes = runPoseC != null
                ? new[] { idlePose, runPoseA, runPoseB, runPoseC }
                : new[] { idlePose, runPoseA, runPoseB };

            RenderMeshArray renderMeshArray = new RenderMeshArray(
                new[] { crowdMaterial },
                meshes
            );

            RenderMeshUtility.AddComponents(
                prototype,
                em,
                desc,
                renderMeshArray,
                MaterialMeshInfo.FromRenderMeshArrayIndices(0, 0)
            );
        }
        else
        {
            em.AddComponent<WebGLZombieRenderTag>(prototype);
            em.AddComponentData(prototype, new LocalToWorld { Value = float4x4.identity });
        }

        em.AddComponentData(prototype, LocalTransform.FromPositionRotationScale(float3.zero, quaternion.identity, visualScale));
        em.AddComponentData(prototype, new ECSZombieCrowdTag());
        em.AddComponentData(prototype, new ECSZombieDead { Value = 0 });
        em.AddComponentData(prototype, new ECSZombieCrowdVelocity { Value = float3.zero });
        em.AddComponentData(prototype, new ECSZombieCrowdWorldPosition { Value = float3.zero });

        em.AddComponentData(prototype, new ECSZombieCrowdPose
        {
            Phase = 0f,
            PhaseSpeed = runPhaseSpeed
        });

        em.AddComponentData(prototype, CreateAgent(0));

        em.AddComponentData(prototype, new ECSZombieCrowdPoseIndices
        {
            IdleMeshIndex = 0,
            RunMeshAIndex = 1,
            RunMeshBIndex = 2,
            RunMeshCIndex = runPoseC != null ? 3 : 2
        });

        em.AddComponentData(prototype, new ECSZombieCrowdVisualOffset
        {
            PositionOffset = visualPositionOffset,
            RotationOffset = quaternion.Euler(math.radians(visualRotationOffsetEuler)),
            Scale = visualScale
        });

        em.AddComponentData(prototype, new ECSZombieGrounding
        {
            FootOffset = footOffset,
            ProbeUp = runtimeProbeUp,
            ProbeDown = runtimeProbeDown,
            SnapLerp = groundSnapLerp
        });
    }

    private ECSZombieCrowdAgent CreateAgent(int slotIndex)
    {
        return new ECSZombieCrowdAgent
        {
            MoveSpeed = moveSpeed,
            Acceleration = acceleration,
            JitterRadius = jitterRadius,

            SeparationRadius = nearSeparationRadius,
            SeparationWeight = nearSeparationWeight,

            TruckAvoidDistance = truckAvoidDistance,
            TruckAvoidWeight = truckAvoidWeight,
            TruckSideFlowWeight = truckSideFlowWeight,

            ChaseSlowRadius = chaseSlowRadius,
            MinChaseSpeedFactor = minChaseSpeedFactor,

            ObstacleDetectDistance = obstacleDetectDistance,
            ObstacleAvoidWeight = obstacleAvoidWeight,
            MaxClimbHeight = maxClimbHeight,

            NearBehaviorRadius = nearBehaviorRadius,
            ChaseActivationRadius = chaseActivationRadius,

            OuterRingInnerRadius = outerRingInnerRadius,
            OuterRingOuterRadius = outerRingOuterRadius,
            OuterRingTangentialWeight = outerRingTangentialWeight,
            OuterRingRadialWeight = outerRingRadialWeight,
            OuterRingFlowWeight = outerRingFlowWeight,
            OuterRingJitterStrength = outerRingJitterStrength,
            OuterSeparationRadius = outerSeparationRadius,
            OuterSeparationWeight = outerSeparationWeight,

            NearGroundInterval = Mathf.Max(1, nearGroundInterval),
            FarGroundInterval = Mathf.Max(1, farGroundInterval),
            NearObstacleInterval = Mathf.Max(1, nearObstacleInterval),
            FarObstacleInterval = Mathf.Max(1, farObstacleInterval),

            NearBehaviorStride = 1,

            TruckContactShell = truckContactShell,
            TruckStopShell = truckStopShell,

            FarMoveSpeedMultiplier = farMoveSpeedMultiplier,
            FarZombiesIgnoreObstacles = farZombiesIgnoreObstacles ? (byte)1 : (byte)0,
            ObstacleEnableRadius = obstacleEnableRadius,

            SlotIndex = slotIndex
        };
    }

    private void SpawnCrowd(int count)
    {
        for (int i = 0; i < count; i++)
        {
            Entity e = em.Instantiate(prototype);

            Vector3 pos = center + new Vector3(
                Random.Range(-spawnArea.x * 0.5f, spawnArea.x * 0.5f),
                spawnY + groundProbeHeight,
                Random.Range(-spawnArea.y * 0.5f, spawnArea.y * 0.5f)
            );

            if (Physics.Raycast(pos, Vector3.down, out RaycastHit hit, groundProbeDistance, groundMask, QueryTriggerInteraction.Ignore))
                pos.y = hit.point.y + footOffset;
            else
                pos.y = spawnY;

            quaternion rot = quaternion.RotateY(math.radians(Random.Range(0f, 360f)));
            float3 basePos = (float3)pos;

            em.SetComponentData(e, new ECSZombieCrowdWorldPosition { Value = basePos });

            float3 renderPos = basePos + math.rotate(rot, (float3)visualPositionOffset);
            quaternion renderRot = math.mul(rot, quaternion.Euler(math.radians(visualRotationOffsetEuler)));

            em.SetComponentData(e, LocalTransform.FromPositionRotationScale(renderPos, renderRot, visualScale));

            if (em.HasComponent<LocalToWorld>(e))
            {
                em.SetComponentData(e, new LocalToWorld
                {
                    Value = float4x4.TRS(renderPos, renderRot, new float3(visualScale, visualScale, visualScale))
                });
            }

            em.SetComponentData(e, CreateAgent(i));

            em.SetComponentData(e, new ECSZombieCrowdPose
            {
                Phase = Random.Range(0f, 10f),
                PhaseSpeed = runPhaseSpeed
            });

            em.SetComponentData(e, new ECSZombieDead { Value = 0 });
        }
    }
}