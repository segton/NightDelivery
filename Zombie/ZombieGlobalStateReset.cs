using Unity.Entities;
using UnityEngine;
using UnityEngine.SceneManagement;

public class ZombieGlobalStateReset : MonoBehaviour
{
    private void Start()
    {
        var world = World.DefaultGameObjectInjectionWorld;
        if (world == null)
            return;

        var em = world.EntityManager;

        var query = em.CreateEntityQuery(typeof(ZombieGlobalState));

        if (query.IsEmpty)
            return;

        var entity = query.GetSingletonEntity();

        ZombieGlobalState state = em.GetComponentData<ZombieGlobalState>(entity);
        state.FreezeZombies = false;

        em.SetComponentData(entity, state);
    }
}