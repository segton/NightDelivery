using UnityEngine;

[RequireComponent(typeof(Collider))]
public class Checkpoint : MonoBehaviour
{
    [SerializeField] private int index = 0;
    [SerializeField] private DrivingRouteManager routeManager;
    [SerializeField] private string truckTag = "Player"; // set your truck tag to Player

    public int Index => index;

    void Reset()
    {
        GetComponent<Collider>().isTrigger = true;
    }
    void OnEnable()
    {
        Debug.Log($"[Checkpoint] Enabled: {name}");
    }
    void OnTriggerEnter(Collider other)
    {
        Debug.Log($"[Checkpoint] ENTER by {other.name} (tag={other.tag}) root={other.transform.root.name} rootTag={other.transform.root.tag}");
        // Accept any collider that is part of the truck root hierarchy
        if (!other.transform.root.CompareTag(truckTag))
            return;

        if (!routeManager)
        {
            Debug.LogWarning($"[Checkpoint] RouteManager not assigned on {name}");
            return;
        }

        routeManager.OnCheckpointTriggered(this);
    }

    public void SetActiveVisual(bool active)
    {
        gameObject.SetActive(active);
    }
}