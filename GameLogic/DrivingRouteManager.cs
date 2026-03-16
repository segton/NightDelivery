using System.Collections.Generic;
using UnityEngine;

public class DrivingRouteManager : MonoBehaviour
{
    [Header("Route")]
    [SerializeField] private List<Checkpoint> checkpoints = new List<Checkpoint>();
    [SerializeField] private Transform truckRoot; // assign the truck transform here

    [Header("Behaviour")]
    [SerializeField] private bool autoCollectFromChildren = true;
    [SerializeField] private bool loopRoute = false;

    [Header("End Screen")]
    [Tooltip("Drag your EndScreenController (the script on EndScreenPanel) here.")]
    [SerializeField] private EndScreenController endScreen;

    [Tooltip("Freeze time when the route finishes.")]
    [SerializeField] private bool freezeOnFinish = true;

    [Header("Debug")]
    [SerializeField] private bool logProgress = true;

    public int CurrentIndex { get; private set; } = 0;
    public bool Finished { get; private set; } = false;

    public int TotalCheckpoints => checkpoints.Count;

    public Checkpoint CurrentCheckpoint =>
        (Finished || checkpoints == null || checkpoints.Count == 0 || CurrentIndex < 0 || CurrentIndex >= checkpoints.Count)
            ? null
            : checkpoints[CurrentIndex];

    void Awake()
    {
        if (autoCollectFromChildren && checkpoints.Count == 0)
            checkpoints.AddRange(GetComponentsInChildren<Checkpoint>(true));

        // Ensure order is stable
        checkpoints.Sort((a, b) => a.Index.CompareTo(b.Index));
    }

    void Start()
    {
        if (!truckRoot)
            Debug.LogWarning("[DrivingRouteManager] Truck root not assigned.");

        if (!endScreen)
            endScreen = FindFirstObjectByType<EndScreenController>();

        ActivateOnly(CurrentIndex);
    }

    void ActivateOnly(int idx)
    {
        for (int i = 0; i < checkpoints.Count; i++)
        {
            if (checkpoints[i])
                checkpoints[i].SetActiveVisual(i == idx);
        }
    }

    public void OnCheckpointTriggered(Checkpoint cp)
    {
        // Ignore invalid calls; do NOT end the game here.
        if (cp == null || checkpoints == null || checkpoints.Count == 0)
            return;

        // If already finished, ignore further triggers.
        if (Finished)
            return;

        // Only accept the NEXT required checkpoint
        if (cp.Index != CurrentIndex)
            return;

        if (logProgress)
            Debug.Log($"[Route] Cleared checkpoint {cp.Index + 1}/{checkpoints.Count}");

        CurrentIndex++;

        // ------------------------------
        // FINAL CHECKPOINT REACHED HERE:
        // ------------------------------
        if (CurrentIndex >= checkpoints.Count)
        {
            if (loopRoute)
            {
                CurrentIndex = 0;
                ActivateOnly(CurrentIndex);
                return;
            }

            Finished = true;
            ActivateOnly(-1); // disable all checkpoint visuals
            if (logProgress)
                Debug.Log("[Route] FINISHED - showing end screen");

            // Show categorized violations end screen
            if (endScreen)
            {
                //endScreen.ShowResults();
            }
            else
            {
                Debug.LogWarning("[DrivingRouteManager] EndScreenController not assigned/found.");
            }

            // Optional freeze
            if (freezeOnFinish)
                Time.timeScale = 0f;

            return;
        }

        ActivateOnly(CurrentIndex);
    }
}