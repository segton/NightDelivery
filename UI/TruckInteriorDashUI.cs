using UnityEngine;
using TMPro;

public class TruckInteriorDashUI : MonoBehaviour
{
    [Header("Link")]
    [SerializeField] private TruckController truck;

    [Header("Speed UI")]
    [SerializeField] private TMP_Text speedText;
    [SerializeField] private float speedSmoothTime = 0.25f;
    [SerializeField] private float speedMaxChangePerSec = 999f;

    [Header("Signal Indicators (Emission)")]
    [SerializeField] private Renderer leftIndicatorRenderer;
    [SerializeField] private Renderer rightIndicatorRenderer;

    [Tooltip("Emission color when ON (HDR color recommended).")]
    [ColorUsage(true, true)]
    [SerializeField] private Color emissionOnColor = Color.green;

    [Tooltip("Emission color when OFF (usually black).")]
    [ColorUsage(true, true)]
    [SerializeField] private Color emissionOffColor = Color.black;

    [Header("Signal Blink")]
    [SerializeField] private float blinkInterval = 0.45f;

    private float smoothedSpeed;
    private float speedVel;

    private bool lastLeftOn;
    private bool lastRightOn;
    private float blinkTimer;
    private bool blinkState;

    // We cache instances so we don't modify shared materials
    private Material leftMatInst;
    private Material rightMatInst;

    static readonly int EmissionColor = Shader.PropertyToID("_EmissionColor");

    void Awake()
    {
        if (!truck) truck = FindFirstObjectByType<TruckController>();

        // Use material instance per renderer (prevents changing all objects sharing the material)
        if (leftIndicatorRenderer) leftMatInst = leftIndicatorRenderer.material;
        if (rightIndicatorRenderer) rightMatInst = rightIndicatorRenderer.material;

        // Ensure emission keyword is enabled for standard/URP lit shaders
        ForceEmission(leftMatInst, false);
        ForceEmission(rightMatInst, false);
    }

    void Update()
    {
        if (!truck) return;

        UpdateSpeed();
        UpdateSignalsEmission();
    }

    void UpdateSpeed()
    {
        float target = Mathf.Max(0f, truck.speedKmh);

        smoothedSpeed = Mathf.SmoothDamp(
            smoothedSpeed,
            target,
            ref speedVel,
            speedSmoothTime,
            speedMaxChangePerSec,
            Time.deltaTime
        );

        if (speedText)
            speedText.text = $"{smoothedSpeed:0.0} km/h";
    }

    void UpdateSignalsEmission()
    {
        bool leftOn = truck.LeftSignalOn;
        bool rightOn = truck.RightSignalOn;

        // Reset blink when state changes (more responsive)
        if (leftOn != lastLeftOn || rightOn != lastRightOn)
        {
            blinkTimer = 0f;
            blinkState = true;
            lastLeftOn = leftOn;
            lastRightOn = rightOn;
        }

        if (!leftOn && !rightOn)
        {
            SetEmission(leftMatInst, false);
            SetEmission(rightMatInst, false);
            return;
        }

        blinkTimer += Time.deltaTime;
        if (blinkTimer >= blinkInterval)
        {
            blinkTimer = 0f;
            blinkState = !blinkState;
        }

        SetEmission(leftMatInst, leftOn && blinkState);
        SetEmission(rightMatInst, rightOn && blinkState);
    }

    void SetEmission(Material mat, bool on)
    {
        if (!mat) return;

        ForceEmission(mat, on);
        mat.SetColor(EmissionColor, on ? emissionOnColor : emissionOffColor);
    }

    void ForceEmission(Material mat, bool on)
    {
        if (!mat) return;

        // Many shaders use this keyword for emission to show up
        if (on) mat.EnableKeyword("_EMISSION");
        else mat.DisableKeyword("_EMISSION");
    }
}