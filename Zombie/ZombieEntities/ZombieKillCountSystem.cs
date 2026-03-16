using Unity.Collections;
using Unity.Entities;

[UpdateInGroup(typeof(SimulationSystemGroup))]
public partial struct ZombieKillCountSystem : ISystem
{
    public void OnCreate(ref SystemState state)
    {
        state.RequireForUpdate<ECSZombieCrowdTag>();
    }

    public void OnUpdate(ref SystemState state)
    {
        if (ZombieKillTracker.Instance == null)
            return;

        EntityCommandBuffer ecb = new EntityCommandBuffer(Allocator.Temp);

        foreach (var (dead, entity) in
                 SystemAPI.Query<RefRO<ECSZombieDead>>()
                 .WithAll<ECSZombieCrowdTag>()
                 .WithNone<ZombieKillCountedTag>()
                 .WithEntityAccess())
        {
            if (dead.ValueRO.Value != 1)
                continue;

            ZombieKillTracker.Instance.AddKill();
            ecb.AddComponent<ZombieKillCountedTag>(entity);
        }

        ecb.Playback(state.EntityManager);
        ecb.Dispose();
    }
}