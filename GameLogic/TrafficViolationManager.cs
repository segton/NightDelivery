using UnityEngine;
using System;

public class TrafficViolationManager : MonoBehaviour
{
    public static TrafficViolationManager Instance;

    public int redLightViolations;
    public int turnSignalViolations;
    public int speedViolations;

    public int TotalViolations =>
        redLightViolations + turnSignalViolations + speedViolations;

    public Action OnViolationsUpdated;

    void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
            Destroy(gameObject);
    }

    void LogStatus()
    {
        Debug.Log(
            $"[TrafficRules] RedLight:{redLightViolations} | " +
            $"TurnSignal:{turnSignalViolations} | " +
            $"Speed:{speedViolations} | " +
            $"Total:{TotalViolations}");
    }

    public void ResetViolations()
    {
        redLightViolations = 0;
        turnSignalViolations = 0;
        speedViolations = 0;

        LogStatus();
        OnViolationsUpdated?.Invoke();
    }

    public void AddRedLightViolation()
    {
        redLightViolations++;
        LogStatus();
        OnViolationsUpdated?.Invoke();
    }

    public void AddTurnSignalViolation()
    {
        turnSignalViolations++;
        LogStatus();
        OnViolationsUpdated?.Invoke();
    }

    public void AddSpeedViolation()
    {
        speedViolations++;
        LogStatus();
        OnViolationsUpdated?.Invoke();
    }
}