using System;
using TMPro;
using UnityEngine;

public class DeliveryScoringManager : MonoBehaviour
{
    public static DeliveryScoringManager Instance { get; private set; }

    [Header("Timer UI")]
    [SerializeField] private TMP_Text timerText;

    [Header("Score Rules")]
    [SerializeField] private int baseScore = 1000;
    [SerializeField] private float timePenaltyPerSecond = 1.5f;

    [Header("Violation Penalties")]
    [SerializeField] private int redLightPenalty = 120;
    [SerializeField] private int turnSignalPenalty = 50;
    [SerializeField] private int speedPenalty = 80;

    [Header("Currency Payout")]
    [SerializeField] private int minimumPayout = 50;
    [SerializeField] private float moneyPerScorePoint = 0.2f;

    public bool IsRunActive { get; private set; }
    public float ElapsedTimeSeconds { get; private set; }
    public int LastFinalScore { get; private set; }
    public int LastCurrencyAward { get; private set; }

    public int LastTimePenalty { get; private set; }
    public int LastViolationPenalty { get; private set; }

    public Action OnTimerUpdated;
    public Action OnRunStarted;
    public Action OnRunEnded;

    private void Awake()
    {
        if (Instance == null)
            Instance = this;
        else
        {
            Destroy(gameObject);
            return;
        }
    }

    private void Update()
    {
        if (!IsRunActive)
            return;

        ElapsedTimeSeconds += Time.deltaTime;
        UpdateTimerUI();
        OnTimerUpdated?.Invoke();
    }

    public void StartRun()
    {
        ElapsedTimeSeconds = 0f;
        LastFinalScore = 0;
        LastCurrencyAward = 0;
        LastTimePenalty = 0;
        LastViolationPenalty = 0;
        IsRunActive = true;

        UpdateTimerUI();
        OnRunStarted?.Invoke();
    }

    public DeliveryScoreResult CompleteRun()
    {
        IsRunActive = false;

        TrafficViolationManager v = TrafficViolationManager.Instance;

        int redLights = v != null ? v.redLightViolations : 0;
        int turnSignals = v != null ? v.turnSignalViolations : 0;
        int speeds = v != null ? v.speedViolations : 0;

        int timePenalty = Mathf.RoundToInt(ElapsedTimeSeconds * timePenaltyPerSecond);
        int violationPenalty =
            (redLights * redLightPenalty) +
            (turnSignals * turnSignalPenalty) +
            (speeds * speedPenalty);

        int finalScore = Mathf.Max(0, baseScore - timePenalty - violationPenalty);
        int currencyAward = Mathf.Max(minimumPayout, Mathf.RoundToInt(finalScore * moneyPerScorePoint));

        LastTimePenalty = timePenalty;
        LastViolationPenalty = violationPenalty;
        LastFinalScore = finalScore;
        LastCurrencyAward = currencyAward;

        DeliveryScoreResult result = new DeliveryScoreResult
        {
            elapsedTimeSeconds = ElapsedTimeSeconds,
            baseScore = baseScore,
            timePenalty = timePenalty,
            redLightViolations = redLights,
            turnSignalViolations = turnSignals,
            speedViolations = speeds,
            redLightPenaltyPerViolation = redLightPenalty,
            turnSignalPenaltyPerViolation = turnSignalPenalty,
            speedPenaltyPerViolation = speedPenalty,
            violationPenaltyTotal = violationPenalty,
            finalScore = finalScore,
            currencyAward = currencyAward
        };

        OnRunEnded?.Invoke();
        return result;
    }

    public void CancelRun()
    {
        IsRunActive = false;
        ElapsedTimeSeconds = 0f;
        UpdateTimerUI();
    }

    public static string FormatTime(float seconds)
    {
        int totalSeconds = Mathf.Max(0, Mathf.FloorToInt(seconds));
        int minutes = totalSeconds / 60;
        int secs = totalSeconds % 60;
        return $"{minutes:00}:{secs:00}";
    }

    private void UpdateTimerUI()
    {
        if (timerText != null)
            timerText.text = FormatTime(ElapsedTimeSeconds);
    }
}

[Serializable]
public struct DeliveryScoreResult
{
    public float elapsedTimeSeconds;

    public int baseScore;
    public int timePenalty;

    public int redLightViolations;
    public int turnSignalViolations;
    public int speedViolations;

    public int redLightPenaltyPerViolation;
    public int turnSignalPenaltyPerViolation;
    public int speedPenaltyPerViolation;

    public int violationPenaltyTotal;
    public int finalScore;
    public int currencyAward;
}