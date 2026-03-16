using UnityEngine;

public class ZombieCrushZone : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Rigidbody truckRb;

    [Header("Under-Truck Knock Away")]
    [SerializeField] private float baseHorizontalImpulse = 4f;
    [SerializeField] private float maxHorizontalImpulse = 10f;
    [SerializeField] private float verticalImpulse = 1.5f;
    [SerializeField] private float minTruckSpeedKmh = 1.5f;
    [SerializeField] private float maxTruckSpeedKmh = 20f;

    [Header("Validation")]
    [SerializeField] private float crushHeightTolerance = 0.35f;
    [SerializeField] private float centerDeadZone = 0.2f;
    [SerializeField] private float impulseCooldown = 0.5f;

    private void OnTriggerStay(Collider other)
    {
        ZombieFlowAgent zombie = other.GetComponentInParent<ZombieFlowAgent>();
        if (zombie == null || zombie.IsDead || zombie.IsKnocked)
            return;

        if (truckRb == null)
            return;

        float truckSpeedKmh = truckRb.linearVelocity.magnitude * 3.6f;
        if (truckSpeedKmh < minTruckSpeedKmh)
            return;

        if (!zombie.CanReceiveUnderTruckImpulse(impulseCooldown))
            return;

        Vector3 zombiePos = zombie.transform.position;
        Vector3 zonePos = transform.position;

        float heightDiff = zombiePos.y - zonePos.y;
        if (heightDiff > crushHeightTolerance)
            return;

        Vector3 horizontal = zombiePos - zonePos;
        horizontal.y = 0f;

        if (horizontal.sqrMagnitude < centerDeadZone * centerDeadZone)
        {
            horizontal = Vector3.Cross(Vector3.up, truckRb.transform.forward);
            if (Random.value < 0.5f)
                horizontal = -horizontal;
        }

        horizontal.Normalize();

        float t = Mathf.InverseLerp(minTruckSpeedKmh, maxTruckSpeedKmh, truckSpeedKmh);
        float horizontalImpulse = Mathf.Lerp(baseHorizontalImpulse, maxHorizontalImpulse, t);

        Vector3 impulse = horizontal * horizontalImpulse + Vector3.up * verticalImpulse;
        zombie.ApplyUnderTruckImpulse(impulse);
    }
}