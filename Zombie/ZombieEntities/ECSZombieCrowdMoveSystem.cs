using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Transforms;
using UnityEngine;

[UpdateInGroup(typeof(SimulationSystemGroup))]
[UpdateBefore(typeof(TransformSystemGroup))]
public partial struct ECSZombieCrowdMoveSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<ECSZombieCrowdTarget>();
    }

    public void OnUpdate(ref SystemState state)
    {
        if (!SystemAPI.HasSingleton<ZombieGlobalState>())
            return;

        var global = SystemAPI.GetSingleton<ZombieGlobalState>();

        if (global.FreezeZombies)
            return;

        EntityManager em = state.EntityManager;
        state.CompleteDependency();

        float dt = SystemAPI.Time.DeltaTime;

        int frame = Time.frameCount;
        ECSZombieCrowdTarget target = SystemAPI.GetSingleton<ECSZombieCrowdTarget>();

        EntityQuery query = em.CreateEntityQuery(new EntityQueryDesc
        {
            All = new ComponentType[]
            {
                ComponentType.ReadOnly<ECSZombieCrowdTag>(),
                ComponentType.ReadOnly<ECSZombieCrowdAgent>(),
                ComponentType.ReadWrite<ECSZombieCrowdVelocity>(),
                ComponentType.ReadWrite<ECSZombieCrowdPose>(),
                ComponentType.ReadOnly<ECSZombieCrowdVisualOffset>(),
                ComponentType.ReadOnly<ECSZombieGrounding>(),
                ComponentType.ReadWrite<ECSZombieCrowdWorldPosition>(),
                ComponentType.ReadWrite<LocalTransform>(),
                ComponentType.ReadWrite<ECSZombieDead>()
            }
        });

        NativeArray<Entity> entities = query.ToEntityArray(Allocator.Temp);
        NativeArray<ECSZombieCrowdAgent> agents = query.ToComponentDataArray<ECSZombieCrowdAgent>(Allocator.Temp);
        NativeArray<ECSZombieCrowdVelocity> velocities = query.ToComponentDataArray<ECSZombieCrowdVelocity>(Allocator.Temp);
        NativeArray<ECSZombieCrowdPose> poses = query.ToComponentDataArray<ECSZombieCrowdPose>(Allocator.Temp);
        NativeArray<ECSZombieCrowdVisualOffset> visualOffsets = query.ToComponentDataArray<ECSZombieCrowdVisualOffset>(Allocator.Temp);
        NativeArray<ECSZombieGrounding> groundings = query.ToComponentDataArray<ECSZombieGrounding>(Allocator.Temp);
        NativeArray<ECSZombieCrowdWorldPosition> worldPositions = query.ToComponentDataArray<ECSZombieCrowdWorldPosition>(Allocator.Temp);
        NativeArray<LocalTransform> transforms = query.ToComponentDataArray<LocalTransform>(Allocator.Temp);
        NativeArray<ECSZombieDead> deadStates = query.ToComponentDataArray<ECSZombieDead>(Allocator.Temp);

        int count = entities.Length;
        NativeArray<byte> nearFlags = new NativeArray<byte>(count, Allocator.Temp);

        float cellSize = 1.4f;
        if (agents.Length > 0)
            cellSize = math.max(1.2f, math.max(agents[0].SeparationRadius, agents[0].OuterSeparationRadius) * 1.6f);

        NativeParallelMultiHashMap<int, int> spatialMap =
            new NativeParallelMultiHashMap<int, int>(math.max(count * 2, 32), Allocator.Temp);

        for (int i = 0; i < count; i++)
        {
            if (deadStates[i].Value != 0)
                continue;

            float3 pos = worldPositions[i].Value;
            int2 cell = WorldToCell(pos, cellSize);
            spatialMap.Add(HashCell(cell), i);
        }

        for (int i = 0; i < count; i++)
        {
            if (deadStates[i].Value != 0)
                continue;

            float3 pos = worldPositions[i].Value;
            float distToTruck = FlatDistance(pos, target.Position);
            nearFlags[i] = distToTruck <= agents[i].NearBehaviorRadius ? (byte)1 : (byte)0;
        }

        for (int i = 0; i < count; i++)
        {
            if (deadStates[i].Value != 0)
                continue;

            ECSZombieCrowdAgent agent = agents[i];
            ECSZombieGrounding grounding = groundings[i];
            ECSZombieCrowdVelocity velocity = velocities[i];
            ECSZombieCrowdPose pose = poses[i];
            ECSZombieCrowdVisualOffset visualOffset = visualOffsets[i];
            ECSZombieCrowdWorldPosition worldPos = worldPositions[i];
            LocalTransform transform = transforms[i];

            float3 currentPos = worldPos.Value;
            bool wasSliding = false;

            bool canKill = target.CurrentTruckSpeedMps >= target.KillSpeedThresholdMps;
            if (canKill && IsInsideXZBox(currentPos, target.KillCenter, target.Right, target.Forward, target.KillHalfExtents))
            {
                deadStates[i] = new ECSZombieDead { Value = 1 };

                ECSZombieDeathFxBridge.Enqueue((Vector3)currentPos);

                float3 hiddenPos = new float3(0f, -9999f, 0f);
                worldPositions[i] = new ECSZombieCrowdWorldPosition { Value = hiddenPos };
                velocities[i] = new ECSZombieCrowdVelocity { Value = float3.zero };
                transforms[i] = LocalTransform.FromPositionRotationScale(hiddenPos, quaternion.identity, 0.0001f);
                continue;
            }

            bool nearBehavior = nearFlags[i] != 0;

            float3 toTruck = target.Position - currentPos;
            toTruck.y = 0f;
            float distToTruck = math.length(toTruck);
            float3 directTruckDir = distToTruck > 0.001f ? toTruck / distToTruck : new float3(0f, 0f, 1f);

            float3 closestOnTruck = ClosestPointOnXZBox(
                currentPos,
                target.BodyCenter,
                target.Right,
                target.Forward,
                target.BodyHalfExtents);

            float3 awayFromTruck = currentPos - closestOnTruck;
            awayFromTruck.y = 0f;

            float distFromTruckSurface = math.length(awayFromTruck);
            float3 outward =
                distFromTruckSurface > 0.001f
                    ? awayFromTruck / distFromTruckSurface
                    : SafeOutwardDirFromInsideBox(currentPos, target.BodyCenter, target.Right, target.Forward);

            float3 desiredDir;
            float desiredSpeedFactor = 1f;

            if (nearBehavior)
            {
                float3 tangent = new float3(-outward.z, 0f, outward.x);
                if ((agent.SlotIndex & 1) == 0)
                    tangent = -tangent;

                float3 separation = ComputeSeparation(
                    i,
                    currentPos,
                    math.max(agent.SeparationRadius, 0.8f),
                    math.max(agent.SeparationWeight, 0.5f),
                    cellSize,
                    worldPositions,
                    deadStates,
                    spatialMap,
                    nearOnly: true,
                    nearFlags: nearFlags);

                float3 towardTruckSurface = -outward;

                if (distFromTruckSurface > agent.TruckStopShell)
                {
                    desiredDir =
                        towardTruckSurface * 1.0f +
                        tangent * 0.10f +
                        separation * 1.2f;
                }
                else if (distFromTruckSurface > agent.TruckContactShell)
                {
                    desiredDir =
                        towardTruckSurface * 0.10f +
                        tangent * 0.16f +
                        separation * 1.9f;

                    desiredSpeedFactor = 0.45f;
                }
                else
                {
                    desiredDir =
                        tangent * 0.10f +
                        separation * 2.3f;

                    desiredSpeedFactor = 0.20f;
                }
            }
            else
            {
                float3 flowDir = directTruckDir;
                if (ZombieHordeFlowFieldManager.Instance != null)
                {
                    Vector3 flow = ZombieHordeFlowFieldManager.Instance.SampleDirection(currentPos);
                    float3 sampled = (float3)flow;
                    sampled.y = 0f;

                    if (math.lengthsq(sampled) > 0.0001f)
                        flowDir = math.normalize(sampled);
                }

                float3 radialDir = directTruckDir;
                float3 tangent = new float3(-radialDir.z, 0f, radialDir.x);
                if ((agent.SlotIndex & 1) == 0)
                    tangent = -tangent;

                float bandMid = (agent.OuterRingInnerRadius + agent.OuterRingOuterRadius) * 0.5f;
                float bandHalf = math.max(0.2f, (agent.OuterRingOuterRadius - agent.OuterRingInnerRadius) * 0.5f);
                float radialError = distToTruck - bandMid;

                float3 radialCorrection = float3.zero;
                if (radialError < -bandHalf)
                    radialCorrection = -radialDir;
                else if (radialError > bandHalf)
                    radialCorrection = radialDir;
                else
                    radialCorrection = -radialDir * (radialError / bandHalf);

                float3 outerSeparation = ComputeSeparation(
                    i,
                    currentPos,
                    math.max(agent.OuterSeparationRadius, 0.01f),
                    math.max(agent.OuterSeparationWeight, 0f),
                    cellSize,
                    worldPositions,
                    deadStates,
                    spatialMap,
                    nearOnly: false,
                    nearFlags: nearFlags);

                float seed = math.frac((agent.SlotIndex * 0.6180339887f) + 0.173f);
                float jitterAngle = (seed + frame * 0.0007f) * math.PI * 2f;
                float3 jitter = new float3(math.cos(jitterAngle), 0f, math.sin(jitterAngle)) * agent.OuterRingJitterStrength;

                float3 bandDir =
                    tangent * agent.OuterRingTangentialWeight +
                    radialCorrection * agent.OuterRingRadialWeight +
                    outerSeparation +
                    jitter;

                if (math.lengthsq(flowDir) > 0.0001f)
                {
                    bool needsInwardHelp =
                        distToTruck > agent.OuterRingOuterRadius ||
                        distToTruck > agent.ChaseActivationRadius;

                    if (needsInwardHelp)
                        bandDir += flowDir * agent.OuterRingFlowWeight;
                }

                desiredDir = bandDir;
            }

            desiredDir.y = 0f;
            if (math.lengthsq(desiredDir) > 0.0001f)
                desiredDir = math.normalize(desiredDir);
            else
                desiredDir = directTruckDir;

            // Far zombies shamble more slowly until they enter near behavior.
            float behaviorSpeedMultiplier = nearBehavior ? 1f : 1.2f;

            float desiredSpeed = agent.MoveSpeed * behaviorSpeedMultiplier * desiredSpeedFactor;

            if (distToTruck < agent.ChaseSlowRadius)
            {
                float t = math.saturate(distToTruck / math.max(0.001f, agent.ChaseSlowRadius));
                desiredSpeed *= math.lerp(agent.MinChaseSpeedFactor, 1f, t);
            }

            float3 desiredVel = desiredDir * desiredSpeed;
            float3 newVel = math.lerp(velocity.Value, desiredVel, math.saturate(agent.Acceleration * dt));
            float3 newPos = currentPos + newVel * dt;

            newPos = SoftPushOutsideTruck(
                newPos,
                target.BodyCenter,
                target.Right,
                target.Forward,
                target.BodyHalfExtents,
                math.max(agent.TruckContactShell, 0.03f));

            // Only near zombies should care about obstacle steering.
            if (nearBehavior)
            {
                int obstacleInterval = nearBehavior ? agent.NearObstacleInterval : agent.FarObstacleInterval;
                bool doObstacleUpdate = obstacleInterval > 0 && ((frame + agent.SlotIndex) % obstacleInterval) == 0;

                if (doObstacleUpdate)
                {
                    float3 obstacleSteer = ComputeObstacleAvoidance(currentPos, desiredDir, agent, grounding);
                    obstacleSteer.y = 0f;

                    if (math.lengthsq(obstacleSteer) > 0.0001f)
                    {
                        float speed = math.length(newVel);
                        float3 adjustedDir = math.normalize(math.normalize(newVel) + obstacleSteer);
                        newVel = adjustedDir * speed;
                        newPos = currentPos + newVel * dt;

                        newPos = SoftPushOutsideTruck(
                            newPos,
                            target.BodyCenter,
                            target.Right,
                            target.Forward,
                            target.BodyHalfExtents,
                            math.max(agent.TruckContactShell, 0.03f));
                    }
                }
            }
            if (nearBehavior && IsBlockedAtPosition(newPos, grounding))
            {
                float3 moveDir = math.lengthsq(directTruckDir) > 0.0001f
                    ? math.normalize(directTruckDir)
                    : (math.lengthsq(desiredDir) > 0.0001f ? math.normalize(desiredDir) : new float3(0f, 0f, 1f));

                float3 backOffDir = -moveDir;
                float3 left = new float3(-moveDir.z, 0f, moveDir.x);
                float3 right = -left;

                if ((agent.SlotIndex & 1) == 0)
                {
                    float3 temp = left;
                    left = right;
                    right = temp;
                }

                float originalSpeed = math.length(newVel);
                float escapeSpeed = math.max(originalSpeed * 0.65f, agent.MoveSpeed * 0.45f);

                bool foundEscape = false;

                // First try backing off cleanly instead of surfing the wall.
                float3 tryVelBack = backOffDir * escapeSpeed;
                float3 tryPosBack = currentPos + tryVelBack * dt;

                if (!IsBlockedAtPosition(tryPosBack, grounding))
                {
                    newVel = tryVelBack;
                    newPos = tryPosBack;
                    foundEscape = true;
                }
                else
                {
                    // Then try diagonal disengage, still biased away from the wall.
                    float3 tryDirA = math.normalize(backOffDir * 0.75f + left * 0.25f);
                    float3 tryDirB = math.normalize(backOffDir * 0.75f + right * 0.25f);

                    float3 tryVelA = tryDirA * escapeSpeed;
                    float3 tryPosA = currentPos + tryVelA * dt;

                    if (!IsBlockedAtPosition(tryPosA, grounding))
                    {
                        newVel = tryVelA;
                        newPos = tryPosA;
                        foundEscape = true;
                    }
                    else
                    {
                        float3 tryVelB = tryDirB * escapeSpeed;
                        float3 tryPosB = currentPos + tryVelB * dt;

                        if (!IsBlockedAtPosition(tryPosB, grounding))
                        {
                            newVel = tryVelB;
                            newPos = tryPosB;
                            foundEscape = true;
                        }
                    }
                }

                if (!foundEscape)
                {
                    newVel *= 0.15f;
                    newPos = currentPos + newVel * dt;
                }

                wasSliding = true;
            }

            int groundInterval = nearBehavior ? agent.NearGroundInterval : agent.FarGroundInterval;
            bool doGroundUpdate = groundInterval > 0 && ((frame + agent.SlotIndex) % groundInterval) == 0;

            if (doGroundUpdate)
            {
                float currentGroundY;
                float nextGroundY;
                bool hasCurrentGround = TrySampleGroundHeight(currentPos, grounding, out currentGroundY);
                bool hasNextGround = TrySampleGroundHeight(newPos, grounding, out nextGroundY);

                if (hasCurrentGround && hasNextGround)
                {
                    float climbDelta = nextGroundY - currentGroundY;

                    if (climbDelta > agent.MaxClimbHeight)
                    {
                        newVel *= 0.15f;
                        newPos = currentPos;
                        nextGroundY = currentGroundY;
                    }

                    newPos.y = math.lerp(
                        newPos.y,
                        nextGroundY + grounding.FootOffset,
                        math.saturate(grounding.SnapLerp * dt));
                }
            }
            else
            {
                newPos.y = currentPos.y;
            }

            // ----------------------------------------------------------------------
            // Movement writeback
            // ----------------------------------------------------------------------
            worldPositions[i] = new ECSZombieCrowdWorldPosition { Value = newPos };
            velocities[i] = new ECSZombieCrowdVelocity { Value = newVel };

            // ----------------------------------------------------------------------
            // Recover pure simulation rotation from visible rotation
            // so visual offset is not compounded every frame.
            // ----------------------------------------------------------------------
            quaternion simRot = math.normalize(
                math.mul(transform.Rotation, math.inverse(visualOffset.RotationOffset))
            );

            // ----------------------------------------------------------------------
            // Y-only facing from actual movement direction.
            // This gives visible turning without reintroducing spin.
            // ----------------------------------------------------------------------
            float3 faceDir = -newVel;
            faceDir.y = 0f;

            // If almost stationary, fall back to chase intent.
            if (math.lengthsq(faceDir) < 0.0025f)
            {
                if (math.lengthsq(directTruckDir) > 0.0001f)
                    faceDir = directTruckDir;
                else if (math.lengthsq(desiredDir) > 0.0001f)
                    faceDir = desiredDir;
            }

            faceDir.y = 0f;

            if (math.lengthsq(faceDir) > 0.0001f)
            {
                faceDir = math.normalize(faceDir);

                float3 currentForward = math.forward(simRot);
                currentForward.y = 0f;

                if (math.lengthsq(currentForward) < 0.0001f)
                    currentForward = faceDir;
                else
                    currentForward = math.normalize(currentForward);

                float dot = math.clamp(math.dot(currentForward, faceDir), -1f, 1f);
                float angle = math.acos(dot);

                float crossY = currentForward.x * faceDir.z - currentForward.z * faceDir.x;
                if (crossY < 0f)
                    angle = -angle;

                // Faster turning when moving normally, slower when escaping/sliding.
                float maxTurnPerFrame = math.radians(wasSliding ? 120f : 240f) * dt;
                angle = math.clamp(angle, -maxTurnPerFrame, maxTurnPerFrame);

                if (math.abs(angle) > 0.0001f)
                {
                    quaternion yawDelta = quaternion.AxisAngle(math.up(), angle);
                    simRot = math.normalize(math.mul(yawDelta, simRot));
                }
            }

            // ----------------------------------------------------------------------
            // Rebuild final visible transform
            // ----------------------------------------------------------------------
            quaternion finalRot = math.normalize(math.mul(simRot, visualOffset.RotationOffset));
            float3 finalPos = newPos + math.rotate(simRot, visualOffset.PositionOffset);

            transforms[i] = LocalTransform.FromPositionRotationScale(finalPos, finalRot, transform.Scale);

            // ----------------------------------------------------------------------
            // Pose update
            // ----------------------------------------------------------------------
            float moveAmount = math.length(newVel);
            poses[i] = new ECSZombieCrowdPose
            {
                Phase = pose.Phase + dt * pose.PhaseSpeed * math.saturate(moveAmount / math.max(0.01f, agent.MoveSpeed)),
                PhaseSpeed = pose.PhaseSpeed
            };
        }

        for (int i = 0; i < count; i++)
        {
            em.SetComponentData(entities[i], worldPositions[i]);
            em.SetComponentData(entities[i], velocities[i]);
            em.SetComponentData(entities[i], poses[i]);
            em.SetComponentData(entities[i], transforms[i]);
            em.SetComponentData(entities[i], deadStates[i]);
        }

        spatialMap.Dispose();
        nearFlags.Dispose();
        entities.Dispose();
        agents.Dispose();
        velocities.Dispose();
        poses.Dispose();
        visualOffsets.Dispose();
        groundings.Dispose();
        worldPositions.Dispose();
        transforms.Dispose();
        deadStates.Dispose();
    }

    private static float3 ComputeSeparation(
        int selfIndex,
        float3 currentPos,
        float radius,
        float weight,
        float cellSize,
        NativeArray<ECSZombieCrowdWorldPosition> allPositions,
        NativeArray<ECSZombieDead> deadStates,
        NativeParallelMultiHashMap<int, int> spatialMap,
        bool nearOnly,
        NativeArray<byte> nearFlags)
    {
        if (radius <= 0.001f || weight <= 0.001f)
            return float3.zero;

        float radiusSq = radius * radius;
        float3 push = float3.zero;
        int2 baseCell = WorldToCell(currentPos, cellSize);

        for (int dz = -1; dz <= 1; dz++)
        {
            for (int dx = -1; dx <= 1; dx++)
            {
                int2 cell = new int2(baseCell.x + dx, baseCell.y + dz);
                int hash = HashCell(cell);

                NativeParallelMultiHashMapIterator<int> it;
                int otherIndex;

                if (!spatialMap.TryGetFirstValue(hash, out otherIndex, out it))
                    continue;

                do
                {
                    if (otherIndex == selfIndex)
                        continue;

                    if (deadStates[otherIndex].Value != 0)
                        continue;

                    if (nearOnly && nearFlags[otherIndex] == 0)
                        continue;

                    float3 otherPos = allPositions[otherIndex].Value;
                    float3 delta = currentPos - otherPos;
                    delta.y = 0f;

                    float distSq = math.lengthsq(delta);
                    if (distSq <= 0.000001f || distSq > radiusSq)
                        continue;

                    float dist = math.sqrt(distSq);
                    float strength = 1f - math.saturate(dist / radius);
                    push += math.normalize(delta) * strength;
                }
                while (spatialMap.TryGetNextValue(out otherIndex, ref it));
            }
        }

        if (math.lengthsq(push) > 0.0001f)
            push = math.normalize(push) * weight;

        return push;
    }

    private static float3 ComputeObstacleAvoidance(
        float3 currentPos,
        float3 desiredDir,
        ECSZombieCrowdAgent agent,
        ECSZombieGrounding grounding)
    {
        if (math.lengthsq(desiredDir) < 0.0001f)
            return float3.zero;

        Vector3 origin = (Vector3)currentPos + Vector3.up * math.max(grounding.FootOffset, 0.6f);
        Vector3 forward = ((Vector3)desiredDir).normalized;
        float castRadius = 0.42f;
        float castDistance = math.max(0.5f, agent.ObstacleDetectDistance);

        if (!Physics.SphereCast(
                origin,
                castRadius,
                forward,
                out RaycastHit centerHit,
                castDistance,
                ECSZombieCrowdBootstrap.RuntimeObstacleMask,
                QueryTriggerInteraction.Ignore))
        {
            return float3.zero;
        }

        Vector3 wallNormal = centerHit.normal;
        wallNormal.y = 0f;
        if (wallNormal.sqrMagnitude < 0.0001f)
            wallNormal = -forward;
        wallNormal.Normalize();

        Vector3 tangentA = Vector3.Cross(Vector3.up, wallNormal).normalized;
        Vector3 tangentB = -tangentA;

        bool aBlocked = Physics.SphereCast(
            origin,
            castRadius,
            tangentA,
            out _,
            castDistance * 0.9f,
            ECSZombieCrowdBootstrap.RuntimeObstacleMask,
            QueryTriggerInteraction.Ignore);

        bool bBlocked = Physics.SphereCast(
            origin,
            castRadius,
            tangentB,
            out _,
            castDistance * 0.9f,
            ECSZombieCrowdBootstrap.RuntimeObstacleMask,
            QueryTriggerInteraction.Ignore);

        Vector3 chosenTangent;
        if (!aBlocked && bBlocked)
            chosenTangent = tangentA;
        else if (aBlocked && !bBlocked)
            chosenTangent = tangentB;
        else
            chosenTangent = Vector3.Dot(tangentA, forward) >= Vector3.Dot(tangentB, forward) ? tangentA : tangentB;

        Vector3 steer =
            wallNormal * (agent.ObstacleAvoidWeight * 0.85f) +
            chosenTangent * (agent.ObstacleAvoidWeight * 1.9f);

        return (float3)steer;
    }

    private static bool IsBlockedAtPosition(float3 pos, ECSZombieGrounding grounding)
    {
        Vector3 center = (Vector3)pos + Vector3.up * math.max(grounding.FootOffset, 0.9f);
        Vector3 halfExtents = new Vector3(0.32f, 0.9f, 0.32f);

        return Physics.CheckBox(
            center,
            halfExtents,
            Quaternion.identity,
            ECSZombieCrowdBootstrap.RuntimeObstacleMask,
            QueryTriggerInteraction.Ignore);
    }

    private static bool TrySampleGroundHeight(
        float3 pos,
        ECSZombieGrounding grounding,
        out float groundY)
    {
        Vector3 rayOrigin = (Vector3)pos + Vector3.up * grounding.ProbeUp;

        if (Physics.Raycast(
                rayOrigin,
                Vector3.down,
                out RaycastHit hit,
                grounding.ProbeUp + grounding.ProbeDown,
                ECSZombieCrowdBootstrap.RuntimeGroundMask,
                QueryTriggerInteraction.Ignore))
        {
            groundY = hit.point.y;
            return true;
        }

        groundY = pos.y;
        return false;
    }

    private static float FlatDistance(float3 a, float3 b)
    {
        float3 d = a - b;
        d.y = 0f;
        return math.length(d);
    }

    private static int2 WorldToCell(float3 pos, float cellSize)
    {
        return new int2(
            (int)math.floor(pos.x / cellSize),
            (int)math.floor(pos.z / cellSize));
    }

    private static int HashCell(int2 cell)
    {
        unchecked
        {
            return cell.x * 73856093 ^ cell.y * 19349663;
        }
    }

    private static bool IsInsideXZBox(
        float3 point,
        float3 boxCenter,
        float3 right,
        float3 forward,
        float3 halfExtents)
    {
        float3 delta = point - boxCenter;
        float localX = math.dot(delta, right);
        float localZ = math.dot(delta, forward);
        float localY = delta.y;

        return
            math.abs(localX) <= halfExtents.x &&
            math.abs(localY) <= halfExtents.y &&
            math.abs(localZ) <= halfExtents.z;
    }

    private static float3 ClosestPointOnXZBox(
        float3 point,
        float3 boxCenter,
        float3 right,
        float3 forward,
        float3 halfExtents)
    {
        float3 delta = point - boxCenter;

        float localX = math.dot(delta, right);
        float localZ = math.dot(delta, forward);

        float clampedX = math.clamp(localX, -halfExtents.x, halfExtents.x);
        float clampedZ = math.clamp(localZ, -halfExtents.z, halfExtents.z);

        return boxCenter + right * clampedX + forward * clampedZ;
    }

    private static float3 SafeOutwardDirFromInsideBox(
        float3 point,
        float3 boxCenter,
        float3 right,
        float3 forward)
    {
        float3 delta = point - boxCenter;

        float localX = math.dot(delta, right);
        float localZ = math.dot(delta, forward);

        if (math.abs(localX) > math.abs(localZ))
            return localX >= 0f ? right : -right;

        return localZ >= 0f ? forward : -forward;
    }

    private static float3 SoftPushOutsideTruck(
        float3 point,
        float3 boxCenter,
        float3 right,
        float3 forward,
        float3 halfExtents,
        float shell)
    {
        float3 closest = ClosestPointOnXZBox(point, boxCenter, right, forward, halfExtents);
        float3 delta = point - closest;
        delta.y = 0f;

        float dist = math.length(delta);

        if (dist >= shell)
            return point;

        float3 dir = dist > 0.001f ? delta / dist : SafeOutwardDirFromInsideBox(point, boxCenter, right, forward);
        float3 pushed = closest + dir * shell;
        pushed.y = point.y;
        return pushed;
    }
}