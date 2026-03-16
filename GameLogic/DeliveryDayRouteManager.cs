using System.Collections.Generic;
using UnityEngine;
using Barmetler.RoadSystem;

public class DeliveryDayRouteManager : MonoBehaviour
{
    [Header("End Reward")]
    [SerializeField] private float deliveryTimerSeconds = 0f;

    [SerializeField] private int maxTimeBonus = 1000;
    [SerializeField] private float timeBonusDecayDurationSeconds = 300f;
    [SerializeField] private int timeBonusStep = 50;

    [Header("Delivery Reward")]
    [SerializeField] private int rewardPerSuccessfulDelivery = 150;

    [Header("Penalty")]
    [SerializeField] private int redLightPenaltyAmount = 100;
    [SerializeField] private int turnSignalPenaltyAmount = 40;
    [SerializeField] private int speedPenaltyAmount = 60;

    [Header("References")]
    [SerializeField] private Transform truckTransform;
    [SerializeField] private TruckDeliveryDestinationManager destinationManager;
    [SerializeField] private TruckRoadSystemNavigator navigator;
    [SerializeField] private GamePhaseManager phaseManager;
    [SerializeField] private EndScreenController endScreen;

    [Header("Locations")]
    [SerializeField] private List<DeliveryLocationTrigger> allDeliveryLocations = new List<DeliveryLocationTrigger>();
    [SerializeField] private DeliveryLocationTrigger garageReturnLocation;

    [Header("Difficulty By Day")]
    [SerializeField] private List<int> deliveriesPerDay = new List<int> { 3, 5, 8 };
    [SerializeField] private int maxDeliveriesFallback = 10;

    [Header("Distance Bias")]
    [SerializeField] private int nearestCandidatePoolDay1 = 4;
    [SerializeField] private int candidatePoolIncreasePerDay = 3;

    [Header("Selection")]
    [SerializeField] private bool useNavigatorRouteLength = true;
    [SerializeField] private bool pickRandomWithinPool = true;

    [Header("Debug")]
    [SerializeField] private bool logRoute = true;

    public int CurrentDay { get; private set; } = 1;
    public int DeliveriesCompletedThisNight { get; private set; }
    public int DeliveriesRequiredThisNight { get; private set; }
    public bool RouteFinished { get; private set; }
    public bool DeliveryNightActive { get; private set; }

    private DeliveryLocationTrigger currentTarget;
    private readonly HashSet<DeliveryLocationTrigger> visited = new HashSet<DeliveryLocationTrigger>();

    public DeliveryLocationTrigger CurrentTarget => currentTarget;

    private void Awake()
    {
        if (endScreen == null)
            endScreen = FindFirstObjectByType<EndScreenController>();

        for (int i = 0; i < allDeliveryLocations.Count; i++)
        {
            if (allDeliveryLocations[i] != null)
                allDeliveryLocations[i].Initialize(this);
        }

        if (garageReturnLocation != null)
            garageReturnLocation.Initialize(this);
    }

    private void Start()
    {
        PrepareDay(CurrentDay);
    }

    private void Update()
    {
        if (DeliveryNightActive && !RouteFinished)
        {
            deliveryTimerSeconds += Time.deltaTime;
        }
    }

    public void PrepareDay(int dayNumber)
    {
        CurrentDay = Mathf.Max(1, dayNumber);
        RouteFinished = false;
        DeliveryNightActive = false;
        DeliveriesCompletedThisNight = 0;
        deliveryTimerSeconds = 0f;

        visited.Clear();
        currentTarget = null;

        int dayIndex = CurrentDay - 1;
        DeliveriesRequiredThisNight = dayIndex < deliveriesPerDay.Count
            ? deliveriesPerDay[dayIndex]
            : maxDeliveriesFallback;

        DeliveriesRequiredThisNight = Mathf.Min(DeliveriesRequiredThisNight, allDeliveryLocations.Count);

        if (logRoute)
        {
            Debug.Log($"[DeliveryDayRouteManager] PrepareDay start. Day={CurrentDay}, RequiredStops={DeliveriesRequiredThisNight}, TotalLocations={allDeliveryLocations.Count}");
        }

        DeactivateAllLocationTriggers();

        DeliveryLocationTrigger preview = ChooseNextDeliveryTarget();

        if (preview != null)
        {
            currentTarget = preview;
            currentTarget.SetArmed(true);

            if (destinationManager != null)
                destinationManager.SetDestination(currentTarget.transform);

            if (navigator != null)
            {
                navigator.SetStartTransform(truckTransform);
                navigator.SetGoalAndRepath(currentTarget.transform.position);
            }

            if (logRoute)
                Debug.Log($"[DeliveryDayRouteManager] Preview target chosen and armed: {currentTarget.name}");
        }
        else
        {
            if (destinationManager != null)
                destinationManager.ClearDestination();

            if (navigator != null)
                navigator.ClearGoal();

            Debug.LogWarning("[DeliveryDayRouteManager] No preview target could be chosen.");
        }

        if (logRoute)
            Debug.Log($"[DeliveryDayRouteManager] Prepared Day {CurrentDay}. Required stops: {DeliveriesRequiredThisNight}");
    }

    public void BeginDeliveryNight()
    {
        Debug.Log("[DeliveryDayRouteManager] BeginDeliveryNight called");

        if (currentTarget == null)
        {
            currentTarget = ChooseNextDeliveryTarget();
            if (currentTarget == null)
            {
                Debug.LogWarning("[DeliveryDayRouteManager] BeginDeliveryNight aborted: no target");
                return;
            }
        }

        deliveryTimerSeconds = 0f;
        DeliveryNightActive = true;
        RouteFinished = false;

        DeactivateAllLocationTriggers();
        currentTarget.SetArmed(true);

        if (destinationManager != null)
            destinationManager.SetDestination(currentTarget.transform);

        if (navigator != null)
        {
            navigator.SetStartTransform(truckTransform);
            navigator.SetGoalAndRepath(currentTarget.transform.position);
        }

        Debug.Log($"[DeliveryDayRouteManager] DeliveryNight started. Armed target: {currentTarget.name}");
    }

    public void OnLocationTriggered(DeliveryLocationTrigger triggered)
    {
        Debug.Log($"[DeliveryDayRouteManager] OnLocationTriggered called by: {(triggered ? triggered.name : "NULL")}");

        if (RouteFinished || triggered == null)
            return;

        if (currentTarget == null)
        {
            Debug.Log("[DeliveryDayRouteManager] Ignored: currentTarget is null");
            return;
        }

        if (triggered != currentTarget)
        {
            Debug.Log($"[DeliveryDayRouteManager] Ignored: triggered ({triggered.name}) != currentTarget ({currentTarget.name})");
            return;
        }

        if (triggered == garageReturnLocation)
        {
            CompleteDay();
            return;
        }

        visited.Add(triggered);
        DeliveriesCompletedThisNight++;

        if (DeliveriesCompletedThisNight >= DeliveriesRequiredThisNight)
        {
            currentTarget = garageReturnLocation;

            DeactivateAllLocationTriggers();
            currentTarget.SetArmed(true);

            if (destinationManager != null)
                destinationManager.SetDestination(currentTarget.transform);

            if (navigator != null)
            {
                navigator.SetStartTransform(truckTransform);
                navigator.SetGoalAndRepath(currentTarget.transform.position);
            }

            Debug.Log("[DeliveryDayRouteManager] Final target: return to garage");
            return;
        }

        currentTarget = ChooseNextDeliveryTarget();

        if (currentTarget == null)
            currentTarget = garageReturnLocation;

        DeactivateAllLocationTriggers();
        currentTarget.SetArmed(true);

        if (destinationManager != null)
            destinationManager.SetDestination(currentTarget.transform);

        if (navigator != null)
        {
            navigator.SetStartTransform(truckTransform);
            navigator.SetGoalAndRepath(currentTarget.transform.position);
        }

        Debug.Log($"[DeliveryDayRouteManager] Next target armed: {currentTarget.name}");
    }

    private DeliveryLocationTrigger ChooseNextDeliveryTarget()
    {
        List<DeliveryLocationTrigger> candidates = new List<DeliveryLocationTrigger>();

        for (int i = 0; i < allDeliveryLocations.Count; i++)
        {
            DeliveryLocationTrigger loc = allDeliveryLocations[i];
            if (loc == null || loc == garageReturnLocation || visited.Contains(loc))
                continue;

            candidates.Add(loc);
        }

        Debug.Log($"[DeliveryDayRouteManager] Candidate count after filtering: {candidates.Count}");

        if (candidates.Count == 0)
            return null;

        int candidatePool = nearestCandidatePoolDay1 + ((CurrentDay - 1) * candidatePoolIncreasePerDay);
        candidatePool = Mathf.Clamp(candidatePool, 1, candidates.Count);

        candidates.Sort((a, b) =>
        {
            float da = GetCandidateScore(a);
            float db = GetCandidateScore(b);
            return da.CompareTo(db);
        });

        List<DeliveryLocationTrigger> pool = candidates.GetRange(0, candidatePool);

        DeliveryLocationTrigger chosen = (!pickRandomWithinPool || pool.Count == 1)
            ? pool[0]
            : pool[Random.Range(0, pool.Count)];

        Debug.Log($"[DeliveryDayRouteManager] Chosen next target: {(chosen != null ? chosen.name : "NULL")}");
        return chosen;
    }

    private float GetCandidateScore(DeliveryLocationTrigger loc)
    {
        if (loc == null)
            return float.PositiveInfinity;

        if (!useNavigatorRouteLength || navigator == null || truckTransform == null)
            return (loc.transform.position - truckTransform.position).sqrMagnitude;

        navigator.SetStartTransform(truckTransform);
        navigator.SetGoalAndRepath(loc.transform.position);

        float length = GetCurrentNavigatorPathLength();
        if (length <= 0.01f)
            return (loc.transform.position - truckTransform.position).sqrMagnitude;

        return length;
    }

    private float GetCurrentNavigatorPathLength()
    {
        if (navigator == null || navigator.CurrentPoints == null || navigator.CurrentPoints.Count == 0 || truckTransform == null)
            return 0f;

        float total = 0f;
        Vector3 prev = truckTransform.position;

        for (int i = 0; i < navigator.CurrentPoints.Count; i++)
        {
            Vector3 p = navigator.CurrentPoints[i].position;
            total += Vector3.Distance(prev, p);
            prev = p;
        }

        return total;
    }

    private int CalculateTimeBonus()
    {
        if (timeBonusDecayDurationSeconds <= 0f)
            return maxTimeBonus;

        float normalized = Mathf.Clamp01(deliveryTimerSeconds / timeBonusDecayDurationSeconds);
        float rawBonus = Mathf.Lerp(maxTimeBonus, 0f, normalized);

        int steppedBonus = Mathf.FloorToInt(rawBonus / Mathf.Max(1, timeBonusStep)) * timeBonusStep;
        return Mathf.Clamp(steppedBonus, 0, maxTimeBonus);
    }

    private int CalculateDeliveryReward()
    {
        return Mathf.Max(0, DeliveriesCompletedThisNight * rewardPerSuccessfulDelivery);
    }

    private int CalculatePenalty()
    {
        var v = TrafficViolationManager.Instance;
        if (v == null)
            return 0;

        return
            (v.redLightViolations * redLightPenaltyAmount) +
            (v.turnSignalViolations * turnSignalPenaltyAmount) +
            (v.speedViolations * speedPenaltyAmount);
    }

    private int CalculateFundsReward(out int timeBonus, out int deliveryReward, out int totalPenalty)
    {
        timeBonus = CalculateTimeBonus();
        deliveryReward = CalculateDeliveryReward();
        totalPenalty = CalculatePenalty();

        return Mathf.Max(0, timeBonus + deliveryReward - totalPenalty);
    }

    private void CompleteDay()
    {
        RouteFinished = true;
        DeliveryNightActive = false;

        DeactivateAllLocationTriggers();

        if (destinationManager != null)
            destinationManager.ClearDestination();

        if (navigator != null)
            navigator.ClearGoal();

        Debug.Log($"[DeliveryDayRouteManager] Day {CurrentDay} complete.");

        int timeBonus;
        int deliveryReward;
        int totalPenalty;
        int fundsReward = CalculateFundsReward(out timeBonus, out deliveryReward, out totalPenalty);

        if (endScreen != null)
        {
            endScreen.ShowResults(
                CurrentDay,
                deliveryTimerSeconds,
                timeBonus,
                deliveryReward,
                totalPenalty,
                fundsReward
            );
        }

        Time.timeScale = 0f;
    }

    public void ContinueToNextDay()
    {
        Time.timeScale = 1f;

        int nextDay = CurrentDay + 1;

        if (phaseManager != null)
            phaseManager.SetGarageDay();

        PrepareDay(nextDay);
    }

    private void DeactivateAllLocationTriggers()
    {
        for (int i = 0; i < allDeliveryLocations.Count; i++)
        {
            if (allDeliveryLocations[i] != null)
                allDeliveryLocations[i].SetArmed(false);
        }

        if (garageReturnLocation != null)
            garageReturnLocation.SetArmed(false);
    }
}