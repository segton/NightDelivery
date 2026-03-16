using UnityEngine;

public class ZombieKillTracker : MonoBehaviour
{
    public static ZombieKillTracker Instance { get; private set; }

    public int ZombiesKilledToday { get; private set; }
    public int ZombiesKilledTotal { get; private set; }

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
    }

    public void AddKill(int amount = 1)
    {
        amount = Mathf.Max(0, amount);
        ZombiesKilledToday += amount;
        ZombiesKilledTotal += amount;
    }

    public void ResetDayCount()
    {
        ZombiesKilledToday = 0;
    }
}