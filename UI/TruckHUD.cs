using TMPro;
using UnityEngine;
using static SpeedLimitZone;

public class TruckHUD : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private TruckController truck;

    [Header("Speed Limit UI")]
    [SerializeField] private GameObject speedZoneIndicator;  // parent GameObject for the indicator
    [SerializeField] private TMP_Text speedZoneText;         // text inside it (optional)

    [Header("Speed Text Colors")]
    [SerializeField] private Color normalSpeedColor = Color.white;
    [SerializeField] private Color speedingColor = Color.red;

    [Header("Speed Smoothing")]
    [SerializeField] private float displaySmoothSpeed = 6f;
    [SerializeField] private float speedUpdateInterval = 0.1f;   // 10 updates per second
    [SerializeField] private float speedDeadzone = 0.2f;         // ignore tiny changes

    [Header("UI")]
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private GameObject leftIndicator;
    [SerializeField] private GameObject rightIndicator;

    [Header("Display")]
    [SerializeField] private string speedFormat = "{0:0} km/h";
    [SerializeField] private bool blinkIndicators = true;
    [SerializeField] private float blinkInterval = 0.45f;

    private float displayedSpeed;
    private float targetSpeed;
    private float speedTimer;

    private float blinkTimer;
    private bool blinkState = true;

    private bool inZone;
    private float currentLimit;
    void Reset()
    {
        // Auto-fill if this is placed in scene with a TruckController present
        truck = FindFirstObjectByType<TruckController>();
    }

    void Start()
    {
        if (speedZoneIndicator)
            speedZoneIndicator.SetActive(false);

        if (speedText)
            speedText.color = normalSpeedColor;
    }
    void OnEnable()
    {
        SpeedLimitRuntime.OnZoneChanged += HandleZoneChanged;
        SpeedLimitRuntime.OnSpeedingChanged += HandleSpeedingChanged;
    }

    void OnDisable()
    {
        SpeedLimitRuntime.OnZoneChanged -= HandleZoneChanged;
        SpeedLimitRuntime.OnSpeedingChanged -= HandleSpeedingChanged;
    }
    private void HandleZoneChanged(bool isInZone, float limitKmh)
    {
        inZone = isInZone;
        currentLimit = limitKmh;

        if (speedZoneIndicator)
            speedZoneIndicator.SetActive(inZone);

        if (speedZoneText)
        {
            speedZoneText.text = inZone ? $"{currentLimit:0}" : "";
        }

        // When entering/leaving zone, reset speed color to normal unless speeding event says otherwise
        ApplySpeedColor(SpeedLimitRuntime.IsSpeeding);
    }

    private void HandleSpeedingChanged(bool isSpeeding)
    {
        ApplySpeedColor(isSpeeding);
    }

    private void ApplySpeedColor(bool isSpeeding)
    {
        if (!speedText) return;

        // Only show speeding color when inside a zone (optional rule)
        bool shouldWarn = inZone && isSpeeding;
        speedText.color = shouldWarn ? speedingColor : normalSpeedColor;
    }
    void Update()
    {
        if (!truck) return;

        // Speed
        if (speedText)
        {
            // Update target speed at fixed interval (prevents millisecond flicker)
            speedTimer += Time.deltaTime;
            if (speedTimer >= speedUpdateInterval)
            {
                speedTimer = 0f;

                // Deadzone to ignore tiny physics noise
                if (Mathf.Abs(truck.speedKmh - targetSpeed) > speedDeadzone)
                    targetSpeed = truck.speedKmh;
            }

            // Smooth towards target speed
            displayedSpeed = Mathf.Lerp(displayedSpeed, targetSpeed,
                1f - Mathf.Exp(-displaySmoothSpeed * Time.deltaTime));

            speedText.text = $"{displayedSpeed:0.0} km/h";
        }

        // Indicators
        bool leftOn = truck.LeftSignalOn;
        bool rightOn = truck.RightSignalOn;

        if (blinkIndicators && (leftOn || rightOn))
        {
            blinkTimer += Time.deltaTime;
            if (blinkTimer >= blinkInterval)
            {
                blinkTimer = 0f;
                blinkState = !blinkState;
            }
        }
        else
        {
            blinkTimer = 0f;
            blinkState = true;
        }

        if (leftIndicator)
            leftIndicator.SetActive(leftOn && blinkState);

        if (rightIndicator)
            rightIndicator.SetActive(rightOn && blinkState);
    }
}