using UnityEngine;

public class PlayerCurrency : MonoBehaviour
{
    [SerializeField] private int startingMoney = 200;

    public int CurrentMoney { get; private set; }

    private void Awake()
    {
        CurrentMoney = startingMoney;
    }

    public bool CanAfford(int amount)
    {
        return CurrentMoney >= amount;
    }

    public bool Spend(int amount)
    {
        if (!CanAfford(amount))
            return false;

        CurrentMoney -= amount;
        return true;
    }

    public void AddMoney(int amount)
    {
        CurrentMoney += amount;
    }
}