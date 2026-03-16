using UnityEngine;

public class DrivingTestScore : MonoBehaviour
{
    public static DrivingTestScore Instance { get; private set; }

    [Header("Score")]
    [SerializeField] private int startScore = 100;
    public int CurrentScore { get; private set; }

    public int RedLightViolations { get; private set; }

    void Awake()
    {
        if (Instance && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        CurrentScore = startScore;
    }

    public void RegisterRedLightViolation(int penalty, TrafficLightJunctionController junction, int groupIndex, TrafficLightState state)
    {
        RedLightViolations++;
        CurrentScore = Mathf.Max(0, CurrentScore - Mathf.Abs(penalty));
    }

    public void FinishTestAndGameOver()
    {
        Debug.Log($"[DrivingTestScore] FINISHED. Score={CurrentScore}, RedLightViolations={RedLightViolations}");
        // TODO: show end screen UI, freeze input, etc.
        Time.timeScale = 0f;
    }
}