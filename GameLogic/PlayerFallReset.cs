using UnityEngine;

public class PlayerFallReset : MonoBehaviour
{
    [Header("Reset Settings")]
    [SerializeField] private float fallThresholdY = -20f;
    [SerializeField] private Transform resetPoint;

    [Header("Physics")]
    [SerializeField] private bool resetVelocity = true;

    private Rigidbody rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    private void Update()
    {
        if (transform.position.y < fallThresholdY)
        {
            ResetPlayer();
        }
    }

    private void ResetPlayer()
    {
        if (resetPoint == null)
        {
            Debug.LogWarning("Reset point not assigned.");
            return;
        }

        if (rb != null && resetVelocity)
        {
            rb.linearVelocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }

        transform.position = resetPoint.position;
        transform.rotation = resetPoint.rotation;
    }
}