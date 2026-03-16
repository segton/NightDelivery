using Unity.Entities;
using Unity.Mathematics;

public struct ECSZombieCrowdTag : IComponentData { }

public struct ECSZombieDead : IComponentData
{
    public byte Value; // 0 = alive, 1 = dead
}

public struct ECSZombieCrowdTarget : IComponentData
{
    public float3 Position;

    public float3 Forward;
    public float3 Right;

    public float3 BodyCenter;
    public float3 KillCenter;

    public float3 BodyHalfExtents;
    public float3 KillHalfExtents;

    public float KillSpeedThresholdMps;
    public float CurrentTruckSpeedMps;
}

public struct ECSZombieCrowdAgent : IComponentData
{
    public float MoveSpeed;
    public float Acceleration;

    public float JitterRadius;

    public float SeparationRadius;
    public float SeparationWeight;

    public float TruckAvoidDistance;
    public float TruckAvoidWeight;
    public float TruckSideFlowWeight;

    public float ChaseSlowRadius;
    public float MinChaseSpeedFactor;

    public float ObstacleDetectDistance;
    public float ObstacleAvoidWeight;
    public float MaxClimbHeight;

    public float NearBehaviorRadius;
    public float ChaseActivationRadius;

    // New outer-band settings
    public float OuterRingInnerRadius;
    public float OuterRingOuterRadius;
    public float OuterRingTangentialWeight;
    public float OuterRingRadialWeight;
    public float OuterRingFlowWeight;
    public float OuterRingJitterStrength;
    public float OuterSeparationRadius;
    public float OuterSeparationWeight;

    public int NearGroundInterval;
    public int FarGroundInterval;
    public int NearObstacleInterval;
    public int FarObstacleInterval;

    public int NearBehaviorStride;

    public float TruckContactShell;
    public float TruckStopShell;

    // Far-behavior settings
    public float FarMoveSpeedMultiplier;
    public byte FarZombiesIgnoreObstacles;
    public float ObstacleEnableRadius;

    public int SlotIndex;
}
public struct ECSZombieCrowdVelocity : IComponentData
{
    public float3 Value;
}

public struct ECSZombieCrowdPose : IComponentData
{
    public float Phase;
    public float PhaseSpeed;
}

public struct ECSZombieCrowdPoseIndices : IComponentData
{
    public int IdleMeshIndex;
    public int RunMeshAIndex;
    public int RunMeshBIndex;
    public int RunMeshCIndex;
}

public struct ECSZombieCrowdVisualOffset : IComponentData
{
    public float3 PositionOffset;
    public quaternion RotationOffset;
    public float Scale;
}

public struct ECSZombieGrounding : IComponentData
{
    public float FootOffset;
    public float ProbeUp;
    public float ProbeDown;
    public float SnapLerp;
}

public struct ECSZombieCrowdWorldPosition : IComponentData
{
    public float3 Value;
}
public struct WebGLZombieRenderTag : IComponentData
{
}
public struct ZombieGlobalState : IComponentData
{
    public bool FreezeZombies;
}
public struct ZombieKillCountedTag : IComponentData
{
}