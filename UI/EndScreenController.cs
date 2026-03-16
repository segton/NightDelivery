using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

public class EndScreenController : MonoBehaviour
{
    public bool IsShowingResults => panel != null && panel.activeSelf;

    [Header("UI")]
    [SerializeField] private GameObject panel;
    [SerializeField] private TMP_Text dayText;
    [SerializeField] private TMP_Text timeText;
    [SerializeField] private TMP_Text timeBonusText;
    [SerializeField] private TMP_Text deliveryRewardText;
    [SerializeField] private TMP_Text penaltyText;
    [SerializeField] private TMP_Text fundsEarnedText;

    [SerializeField] private TMP_Text zombiesKilledText;   // NEW

    [SerializeField] private TMP_Text redLightText;
    [SerializeField] private TMP_Text signalText;
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private TMP_Text totalText;

    [Header("Score / Reward")]
    [SerializeField] private int pendingFundsReward;

    [Header("References")]
    [SerializeField] private DeliveryDayRouteManager routeManager;
    [SerializeField] private PlayerCurrency playerCurrency;
    [SerializeField] private GarageManager garageManager;

    private void Start()
    {
        if (panel != null)
            panel.SetActive(false);

        if (routeManager == null)
            routeManager = FindFirstObjectByType<DeliveryDayRouteManager>();

        if (playerCurrency == null)
            playerCurrency = FindFirstObjectByType<PlayerCurrency>();

        if (garageManager == null)
            garageManager = FindFirstObjectByType<GarageManager>();
    }

    public void ShowResults(
        int completedDay,
        float totalTimeSeconds,
        int timeBonus,
        int deliveryReward,
        int totalPenalty,
        int fundsReward)
    {
        TrafficViolationManager v = TrafficViolationManager.Instance;

        pendingFundsReward = Mathf.Max(0, fundsReward);

        if (dayText != null)
            dayText.text = $"Day {completedDay + 1}";

        if (timeText != null)
            timeText.text = $"Total Time: {FormatTime(totalTimeSeconds)}";

        if (timeBonusText != null)
            timeBonusText.text = $"Time Bonus: +${timeBonus}";

        if (deliveryRewardText != null)
            deliveryRewardText.text = $"Delivery Reward: +${deliveryReward}";

        if (penaltyText != null)
            penaltyText.text = $"Penalty: -${totalPenalty}";

        if (fundsEarnedText != null)
            fundsEarnedText.text = $"Funds Earned: +${pendingFundsReward}";

        // NEW: Zombies killed stat
        if (zombiesKilledText != null && ZombieKillTracker.Instance != null)
        {
            zombiesKilledText.text =
                $"Zombies Killed: {ZombieKillTracker.Instance.ZombiesKilledToday}";
        }

        if (v != null)
        {
            if (redLightText != null)
                redLightText.text = $"Red Light Violations: {v.redLightViolations}";

            if (signalText != null)
                signalText.text = $"Turn Signal Violations: {v.turnSignalViolations}";

            if (speedText != null)
                speedText.text = $"Speed Violations: {v.speedViolations}";

            if (totalText != null)
                totalText.text = $"Total Violations: {v.TotalViolations}";
        }
        else
        {
            if (redLightText != null)
                redLightText.text = "Red Light Violations: 0";

            if (signalText != null)
                signalText.text = "Turn Signal Violations: 0";

            if (speedText != null)
                signalText.text = "Turn Signal Violations: 0";

            if (speedText != null)
                speedText.text = "Speed Violations: 0";

            if (totalText != null)
                totalText.text = "Total Violations: 0";
        }

        if (panel != null)
            panel.SetActive(true);

        if (CursorStateManager.Instance != null)
            CursorStateManager.Instance.ForceShowCursor();
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void ContinueToNextDay()
    {
        if (playerCurrency != null && pendingFundsReward > 0)
            playerCurrency.AddMoney(pendingFundsReward);

        if (garageManager != null)
            garageManager.RefreshGarageUI();

        // Reset daily zombie count
        if (ZombieKillTracker.Instance != null)
            ZombieKillTracker.Instance.ResetDayCount();

        pendingFundsReward = 0;

        if (panel != null)
            panel.SetActive(false);

        if (EventSystem.current != null)
            EventSystem.current.SetSelectedGameObject(null);

        if (routeManager != null)
            routeManager.ContinueToNextDay();
    }

    private string FormatTime(float totalSeconds)
    {
        int seconds = Mathf.Max(0, Mathf.FloorToInt(totalSeconds));
        int minutes = seconds / 60;
        int remainingSeconds = seconds % 60;
        return $"{minutes:00}:{remainingSeconds:00}";
    }
}