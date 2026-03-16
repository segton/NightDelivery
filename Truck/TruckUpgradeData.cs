using UnityEngine;

public class TruckUpgradeData : MonoBehaviour
{
    public enum UpgradeType
    {
        Engine,
        Power,
        Handling
    }

    [Header("Truck Reference")]
    [SerializeField] private TruckController truck;

    [Header("Base Truck Stats")]
    [SerializeField] private float baseMaxSpeedKmh = 45f;
    [SerializeField] private float baseMotorTorque = 1800f;
    [SerializeField] private float baseMaxSteerAngle = 25f;

    [Header("Upgrade Values Per Level")]
    [SerializeField] private float speedPerLevel = 5f;
    [SerializeField] private float torquePerLevel = 250f;
    [SerializeField] private float steerPerLevel = 2f;

    [Header("Level Caps")]
    [SerializeField] private int engineMaxLevel = 5;
    [SerializeField] private int powerMaxLevel = 5;
    [SerializeField] private int handlingMaxLevel = 5;

    [Header("Starting Costs")]
    [SerializeField] private int engineBaseCost = 50;
    [SerializeField] private int powerBaseCost = 50;
    [SerializeField] private int handlingBaseCost = 50;

    [Header("Cost Increase Per Level")]
    [SerializeField] private int engineCostIncrease = 25;
    [SerializeField] private int powerCostIncrease = 25;
    [SerializeField] private int handlingCostIncrease = 25;

    [Header("Current Levels")]
    [SerializeField] private int engineLevel = 0;
    [SerializeField] private int powerLevel = 0;
    [SerializeField] private int handlingLevel = 0;

    public int EngineLevel => engineLevel;
    public int PowerLevel => powerLevel;
    public int HandlingLevel => handlingLevel;

    private void Awake()
    {
        if (truck == null)
            truck = GetComponent<TruckController>();
    }

    private void Start()
    {
        ApplyUpgrades();
    }

    public int GetCurrentLevel(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Engine: return engineLevel;
            case UpgradeType.Power: return powerLevel;
            case UpgradeType.Handling: return handlingLevel;
            default: return 0;
        }
    }

    public int GetMaxLevel(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Engine: return engineMaxLevel;
            case UpgradeType.Power: return powerMaxLevel;
            case UpgradeType.Handling: return handlingMaxLevel;
            default: return 0;
        }
    }

    public bool IsMaxLevel(UpgradeType type)
    {
        return GetCurrentLevel(type) >= GetMaxLevel(type);
    }

    public int GetUpgradeCost(UpgradeType type)
    {
        switch (type)
        {
            case UpgradeType.Engine:
                return engineBaseCost + (engineLevel * engineCostIncrease);

            case UpgradeType.Power:
                return powerBaseCost + (powerLevel * powerCostIncrease);

            case UpgradeType.Handling:
                return handlingBaseCost + (handlingLevel * handlingCostIncrease);

            default:
                return 0;
        }
    }

    public bool TryUpgrade(UpgradeType type)
    {
        if (IsMaxLevel(type))
            return false;

        switch (type)
        {
            case UpgradeType.Engine:
                engineLevel++;
                break;

            case UpgradeType.Power:
                powerLevel++;
                break;

            case UpgradeType.Handling:
                handlingLevel++;
                break;
        }

        ApplyUpgrades();
        return true;
    }

    public void ApplyUpgrades()
    {
        if (truck == null)
        {
            Debug.LogWarning("[TruckUpgradeData] No TruckController assigned.");
            return;
        }

        truck.maxSpeedKmh = baseMaxSpeedKmh + (engineLevel * speedPerLevel);
        truck.motorTorque = baseMotorTorque + (powerLevel * torquePerLevel);
        truck.maxSteerAngle = baseMaxSteerAngle + (handlingLevel * steerPerLevel);
    }
}