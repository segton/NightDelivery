using UnityEngine;

public class ZombieImpactZone : MonoBehaviour
{
    [SerializeField] private TruckZombieImpactResolver resolver;

    private void OnTriggerEnter(Collider other)
    {
        ZombieFlowAgent zombie = other.GetComponentInParent<ZombieFlowAgent>();
        if (zombie == null)
            return;

        resolver.ResolveImpact(zombie);
    }
}