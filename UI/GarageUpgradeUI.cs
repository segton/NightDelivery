using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class GarageUpgradeUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GarageManager garageManager;
    [SerializeField] private TruckUpgradeData.UpgradeType upgradeType;

    [Header("UI")]
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private TMP_Text levelText;
    [SerializeField] private TMP_Text costText;
    [SerializeField] private Slider levelSlider;
    [SerializeField] private Button upgradeButton;

    [Header("Labels")]
    [SerializeField] private string displayName = "Upgrade";

    private void Start()
    {
        Refresh();
    }

    public void OnClickUpgrade()
    {
        if (garageManager == null)
            return;

        bool success = garageManager.TryBuyUpgrade(upgradeType);
        Refresh();
    }

    public void Refresh()
    {
        if (garageManager == null || garageManager.UpgradeData == null || garageManager.Currency == null)
            return;

        TruckUpgradeData data = garageManager.UpgradeData;

        int currentLevel = data.GetCurrentLevel(upgradeType);
        int maxLevel = data.GetMaxLevel(upgradeType);
        bool isMax = data.IsMaxLevel(upgradeType);

        if (titleText != null)
            titleText.text = displayName;

        if (levelText != null)
            levelText.text = $"Lvl: {currentLevel}/{maxLevel}";

        if (costText != null)
        {
            costText.text = isMax
                ? "MAX"
                : $"Cost: ${data.GetUpgradeCost(upgradeType)}";
        }

        if (levelSlider != null)
        {
            levelSlider.minValue = 0;
            levelSlider.maxValue = maxLevel;
            levelSlider.value = currentLevel;
        }

        if (upgradeButton != null)
            upgradeButton.interactable = !isMax;
    }
}