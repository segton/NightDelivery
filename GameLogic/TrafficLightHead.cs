using UnityEngine;

public enum TrafficLightState { Red, Yellow, Green }

public class TrafficLightHead : MonoBehaviour
{
    [SerializeField] private Light redLight;
    [SerializeField] private Light yellowLight;
    [SerializeField] private Light greenLight;

    public void SetState(TrafficLightState state, bool greenBlink = false, float blinkRate = 2f, float time = 0f)
    {
        if (!redLight || !yellowLight || !greenLight) return;

        redLight.enabled = (state == TrafficLightState.Red);
        yellowLight.enabled = (state == TrafficLightState.Yellow);

        if (state == TrafficLightState.Green && greenBlink)
        {
            bool on = Mathf.FloorToInt(time * blinkRate) % 2 == 0;
            greenLight.enabled = on;
        }
        else
        {
            greenLight.enabled = (state == TrafficLightState.Green);
        }
    }

    public void AllOff()
    {
        if (redLight) redLight.enabled = false;
        if (yellowLight) yellowLight.enabled = false;
        if (greenLight) greenLight.enabled = false;
    }
}