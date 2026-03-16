using UnityEngine;

public static class TrafficRuleBook
{
    public static int TotalViolations { get; private set; }

    public static void ResetAll()
    {
        TotalViolations = 0;
        Debug.Log("[TrafficRuleBook] Reset. TotalViolations=0");
    }

    public static void AddViolation(string reason, GameObject offender = null)
    {
        TotalViolations++;
        string who = offender ? offender.name : "Unknown";
        Debug.Log($"[TrafficRuleBook] VIOLATION +1 ({reason}) by {who}. TotalViolations={TotalViolations}");
    }
}