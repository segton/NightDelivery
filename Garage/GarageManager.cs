using TMPro;
using UnityEngine;

public class GarageManager : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TruckUpgradeData truckUpgradeData;
    [SerializeField] private PlayerCurrency playerCurrency;
    [SerializeField] private GameObject garageUI;
    [SerializeField] private GamePhaseManager phaseManager;
    [SerializeField] private DeliveryDayRouteManager routeManager;

    [Header("UI")]
    [SerializeField] private TMP_Text fundsText;
    [SerializeField] private SimplePopupMessage popupMessage;
    [SerializeField] private GarageUpgradeUI[] upgradePanels;

    private bool garageOpen;

    public TruckUpgradeData UpgradeData => truckUpgradeData;
    public PlayerCurrency Currency => playerCurrency;
    public bool IsGarageOpen => garageOpen;

    private void Start()
    {
        OpenGarage();
        RefreshGarageUI();
    }

    public void OpenGarage()
    {
        garageOpen = true;

        if (garageUI != null)
            garageUI.SetActive(true);

        RefreshGarageUI();
    }

    public void CloseGarage()
    {
        garageOpen = false;

        if (garageUI != null)
            garageUI.SetActive(false);
    }

    public void CloseGarageAndLockCursor()
    {
        CloseGarage();
    }

    public void StartDelivery()
    {
        Debug.Log("[GarageManager] StartDelivery called");

        if (!garageOpen)
        {
            Debug.Log("[GarageManager] StartDelivery aborted: garageOpen is false");
            return;
        }

        if (phaseManager == null)
        {
            Debug.LogWarning("[GarageManager] Cannot start delivery because GamePhaseManager is missing.");
            return;
        }

        if (TrafficViolationManager.Instance != null)
            TrafficViolationManager.Instance.ResetViolations();

        if (DeliveryScoringManager.Instance != null)
            DeliveryScoringManager.Instance.StartRun();

        Debug.Log("[GarageManager] Switching to DeliveryNight");
        phaseManager.SetDeliveryNight();

        Debug.Log("[GarageManager] After SetDeliveryNight");

        if (routeManager != null)
        {
            Debug.Log("[GarageManager] Calling routeManager.BeginDeliveryNight()");
            routeManager.BeginDeliveryNight();
            Debug.Log("[GarageManager] routeManager.BeginDeliveryNight() finished");
        }
        else
        {
            Debug.LogWarning("[GarageManager] DeliveryDayRouteManager is not assigned.");
        }
    }

    public bool TryBuyUpgrade(TruckUpgradeData.UpgradeType type)
    {
        if (!garageOpen || truckUpgradeData == null || playerCurrency == null)
            return false;

        if (truckUpgradeData.IsMaxLevel(type))
        {
            ShowPopup("Max Level Reached");
            RefreshGarageUI();
            return false;
        }

        int cost = truckUpgradeData.GetUpgradeCost(type);

        if (!playerCurrency.Spend(cost))
        {
            ShowPopup("Insufficient Funds");
            RefreshGarageUI();
            return false;
        }

        bool upgraded = truckUpgradeData.TryUpgrade(type);

        if (!upgraded)
        {
            playerCurrency.AddMoney(cost);
            RefreshGarageUI();
            return false;
        }

        RefreshGarageUI();
        return true;
    }

    public void RefreshGarageUI()
    {
        if (fundsText != null && playerCurrency != null)
            fundsText.text = $"Funds: ${playerCurrency.CurrentMoney}";

        if (upgradePanels != null)
        {
            for (int i = 0; i < upgradePanels.Length; i++)
            {
                if (upgradePanels[i] != null)
                    upgradePanels[i].Refresh();
            }
        }
    }

    public void ShowPopup(string message)
    {
        if (popupMessage != null)
            popupMessage.ShowMessage(message);
    }
}