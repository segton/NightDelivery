using Unity.Burst;
using Unity.Entities;
using Unity.Mathematics;
using Unity.Rendering;

[BurstCompile]
[UpdateInGroup(typeof(PresentationSystemGroup))]
public partial struct ECSZombieCrowdPoseSwapSystem : ISystem
{
    [BurstCompile]
    public void OnUpdate(ref SystemState state)
    {
        foreach (var (velocity, pose, indices, meshInfo) in
                 SystemAPI.Query<
                     RefRO<ECSZombieCrowdVelocity>,
                     RefRO<ECSZombieCrowdPose>,
                     RefRO<ECSZombieCrowdPoseIndices>,
                     RefRW<MaterialMeshInfo>>())
        {
            float speed = math.length(velocity.ValueRO.Value);
            int meshIndex;

            if (speed < 0.1f)
            {
                meshIndex = indices.ValueRO.IdleMeshIndex;
            }
            else
            {
                // clearer visible cycle
                int frame = (int)math.floor(pose.ValueRO.Phase % 3f);

                switch (frame)
                {
                    case 0:
                        meshIndex = indices.ValueRO.RunMeshAIndex;
                        break;
                    case 1:
                        meshIndex = indices.ValueRO.RunMeshBIndex;
                        break;
                    default:
                        meshIndex = indices.ValueRO.RunMeshCIndex;
                        break;
                }
            }

            meshInfo.ValueRW = MaterialMeshInfo.FromRenderMeshArrayIndices(0, meshIndex);
        }
    }
}