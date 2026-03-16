using UnityEngine;

public class TrafficLightJunctionController : MonoBehaviour
{
    [System.Serializable]
    public class SignalGroup
    {
        public string name;
        public TrafficLightHead[] heads; // all heads in that approach/lane
    }

    [Header("Signal Groups (only one group can be Green)")]
    [SerializeField] private SignalGroup[] groups;

    [Header("Timings (seconds)")]
    [Min(0.1f)] public float greenDuration = 8f;
    [Min(0.1f)] public float yellowDuration = 2f;
    [Min(0f)] public float allRedBuffer = 0.5f;

    [Header("Green Blink Before Yellow")]
    [Min(0f)] public float greenBlinkDuration = 1.5f;
    [Min(0.1f)] public float greenBlinkRate = 2f;

    [Header("Start")]
    [SerializeField] private int startGreenGroupIndex = 0;

    [Header("Debug")]
    [SerializeField] private bool logStateChanges = false;

    public int CurrentGreenGroupIndex { get; private set; } = -1;
    public TrafficLightState CurrentJunctionState { get; private set; } = TrafficLightState.Red;

    private float timer;

    void Start()
    {
        if (groups == null || groups.Length == 0) return;

        CurrentGreenGroupIndex = Mathf.Clamp(startGreenGroupIndex, 0, groups.Length - 1);

        SetAllGroupsRed();
        SetGroupState(CurrentGreenGroupIndex, TrafficLightState.Green);
        CurrentJunctionState = TrafficLightState.Green;

        timer = 0f;

        if (logStateChanges)
            Debug.Log($"[Junction] START: Green group={CurrentGreenGroupIndex}");
    }

    void Update()
    {
        if (groups == null || groups.Length == 0) return;
        if (CurrentGreenGroupIndex < 0 || CurrentGreenGroupIndex >= groups.Length) return;

        timer += Time.deltaTime;

        if (CurrentJunctionState == TrafficLightState.Green)
        {
            float blinkStart = Mathf.Max(0f, greenDuration - greenBlinkDuration);
            bool blinking = greenBlinkDuration > 0f && timer >= blinkStart;

            ApplyGroupVisual(CurrentGreenGroupIndex, TrafficLightState.Green, blinking, timer);

            if (timer >= greenDuration)
            {
                SetAllGroupsRed();
                SetGroupState(CurrentGreenGroupIndex, TrafficLightState.Yellow);
                CurrentJunctionState = TrafficLightState.Yellow;
                timer = 0f;

                if (logStateChanges)
                    Debug.Log($"[Junction] Yellow group={CurrentGreenGroupIndex}");
            }
            return;
        }

        if (CurrentJunctionState == TrafficLightState.Yellow)
        {
            ApplyGroupVisual(CurrentGreenGroupIndex, TrafficLightState.Yellow, false, timer);

            if (timer >= yellowDuration)
            {
                SetAllGroupsRed();
                CurrentJunctionState = TrafficLightState.Red;
                timer = 0f;

                if (logStateChanges)
                    Debug.Log("[Junction] All-Red buffer");
            }
            return;
        }

        // Red buffer then next group green
        if (timer >= allRedBuffer)
        {
            CurrentGreenGroupIndex = (CurrentGreenGroupIndex + 1) % groups.Length;

            SetAllGroupsRed();
            SetGroupState(CurrentGreenGroupIndex, TrafficLightState.Green);
            CurrentJunctionState = TrafficLightState.Green;
            timer = 0f;

            if (logStateChanges)
                Debug.Log($"[Junction] Green group={CurrentGreenGroupIndex}");
        }
    }

    void SetAllGroupsRed()
    {
        for (int i = 0; i < groups.Length; i++)
            SetGroupState(i, TrafficLightState.Red);
    }

    void SetGroupState(int groupIndex, TrafficLightState state)
    {
        ApplyGroupVisual(groupIndex, state, false, 0f);
    }

    void ApplyGroupVisual(int groupIndex, TrafficLightState state, bool greenBlink, float time)
    {
        var g = groups[groupIndex];
        if (g.heads == null) return;

        for (int i = 0; i < g.heads.Length; i++)
        {
            if (g.heads[i])
                g.heads[i].SetState(state, greenBlink, greenBlinkRate, time);
        }
    }

    public bool CanGroupGo(int groupIndex)
    {
        return groupIndex == CurrentGreenGroupIndex && CurrentJunctionState == TrafficLightState.Green;
    }
}