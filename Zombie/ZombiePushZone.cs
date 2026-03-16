using UnityEngine;

public class ZombiePushZone : MonoBehaviour
{
    [SerializeField] private TruckZombieImpactResolver resolver;

    private void OnTriggerStay(Collider other)
    {
        ZombieFlowAgent zombie = other.GetComponentInParent<ZombieFlowAgent>();
        if (zombie == null || zombie.IsDead || zombie.IsKnocked)
            return;

        if (resolver.ShouldZombiePushTruck())
            zombie.StartPushing(resolver);
        else
            resolver.TryEscapePush(zombie);
    }

    private void OnTriggerExit(Collider other)
    {
        ZombieFlowAgent zombie = other.GetComponentInParent<ZombieFlowAgent>();
        if (zombie == null)
            return;

        zombie.StopPushing();
    }
}