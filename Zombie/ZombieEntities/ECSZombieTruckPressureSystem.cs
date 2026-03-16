using Unity.Entities;
using Unity.Mathematics;
using UnityEngine;

[UpdateInGroup(typeof(SimulationSystemGroup))]
public partial struct ECSZombieTruckPressureSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<ECSZombieCrowdTarget>();
    }

    public void OnUpdate(ref SystemState state)
    {
        if (ZombieTruckPressureReceiver.Instance == null)
            return;

        ECSZombieCrowdTarget target = SystemAPI.GetSingleton<ECSZombieCrowdTarget>();

        float3 truckCenter = target.BodyCenter;
        float3 truckRight = math.normalizesafe(target.Right, new float3(1f, 0f, 0f));
        float3 truckForward = math.normalizesafe(target.Forward, new float3(0f, 0f, 1f));
        float3 truckHalf = target.BodyHalfExtents;

        // Tuning
        const float pushShell = 1.35f;
        const float verticalTolerance = 2.2f;
        const float maxDistancePastSurface = 1.35f;
        const int maxContributors = 140;

        // Behavior thresholds
        const int contactCountForShake = 4;
        const int contactCountForPush = 14;
        const float fullPushContacts = 28f;

        // Speed gating
        const float noPushAboveSpeed = 5.5f;     // m/s ~= 19.8 km/h
        const float fadePushAboveSpeed = 2.0f;   // m/s ~= 7.2 km/h

        float leftPressure = 0f;
        float rightPressure = 0f;
        float frontPressure = 0f;
        float rearPressure = 0f;
        float yawPressure = 0f;

        int contactCount = 0;
        int contributors = 0;

        foreach (var worldPos in SystemAPI.Query<RefRO<ECSZombieCrowdWorldPosition>>())
        {
            float3 pos = worldPos.ValueRO.Value;

            if (math.abs(pos.y - truckCenter.y) > verticalTolerance)
                continue;

            float3 toZombie = pos - truckCenter;

            float localX = math.dot(toZombie, truckRight);
            float localZ = math.dot(toZombie, truckForward);

            float absX = math.abs(localX);
            float absZ = math.abs(localZ);

            float dx = absX - truckHalf.x;
            float dz = absZ - truckHalf.z;

            bool sideBand = dx >= 0f && dx <= maxDistancePastSurface && absZ <= (truckHalf.z + pushShell);
            bool endBand = dz >= 0f && dz <= maxDistancePastSurface && absX <= (truckHalf.x + pushShell);

            if (!sideBand && !endBand)
                continue;

            contactCount++;

            if (sideBand)
            {
                float bandWeight = 1f - math.saturate(dx / maxDistancePastSurface);
                float zBias = math.saturate(absZ / math.max(0.001f, truckHalf.z));

                if (localX < 0f)
                    leftPressure += bandWeight;
                else
                    rightPressure += bandWeight;

                float xSign = math.sign(localX);
                float zSign = math.sign(localZ);
                yawPressure += (-xSign * zSign) * bandWeight * zBias;

                contributors++;
            }

            if (endBand)
            {
                float bandWeight = 1f - math.saturate(dz / maxDistancePastSurface);
                float xBias = math.saturate(absX / math.max(0.001f, truckHalf.x));

                if (localZ > 0f)
                    frontPressure += bandWeight;
                else
                    rearPressure += bandWeight;

                float zSign = math.sign(localZ);
                float xSign = math.sign(localX);
                yawPressure += (-zSign * xSign) * bandWeight * xBias * 0.75f;

                contributors++;
            }

            if (contributors >= maxContributors)
                break;
        }

        float localPushX = 0f;
        float localPushZ = 0f;
        float finalYaw = 0f;
        float shakeAmount = 0f;

        if (contactCount >= contactCountForShake)
        {
            shakeAmount = math.saturate((contactCount - contactCountForShake) / 10f);
        }

        if (contactCount >= contactCountForPush)
        {
            float normalize = math.max(1f, contributors * 0.45f);

            localPushX = (leftPressure - rightPressure) / normalize;
            localPushZ = (rearPressure - frontPressure) / normalize;
            finalYaw = yawPressure / normalize;

            // Crowd density ramp. Push starts gently only after enough zombies gather.
            float surroundFactor = math.saturate((contactCount - contactCountForPush) / (fullPushContacts - contactCountForPush));

            // Speed gate. Fast truck should mostly ignore crowd push.
            float speed = 0f;

            if (ZombieTruckPressureReceiver.Instance != null)
            {
                var rb = ZombieTruckPressureReceiver.Instance.GetComponent<Rigidbody>();
                if (rb != null)
                    speed = rb.linearVelocity.magnitude;
            }

            float speedFactor = 1f - math.saturate(
                (speed - fadePushAboveSpeed) /
                math.max(0.001f, noPushAboveSpeed - fadePushAboveSpeed)
            );

            localPushX *= surroundFactor * speedFactor;
            localPushZ *= surroundFactor * speedFactor;
            finalYaw *= surroundFactor * speedFactor * 0.75f;
        }

        ZombieTruckPressureReceiver.Instance.ApplyCrowdPressure(
            new Vector3(localPushX, 0f, localPushZ),
            finalYaw,
            shakeAmount
        );
    }
}