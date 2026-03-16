using UnityEngine;
using UnityEngine.UI;

public class AudioSettingsUI : MonoBehaviour
{
    [SerializeField] private Slider masterSlider;
    [SerializeField] private Slider musicSlider;
    [SerializeField] private Slider sfxSlider;

    private bool suppressCallbacks;

    private void Start()
    {
        BindListeners();
        RefreshFromAudioManager();
    }

    private void OnEnable()
    {
        RefreshFromAudioManager();
    }

    private void OnDestroy()
    {
        if (masterSlider != null)
            masterSlider.onValueChanged.RemoveListener(OnMasterChanged);

        if (musicSlider != null)
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);

        if (sfxSlider != null)
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
    }

    public void RefreshFromAudioManager()
    {
        if (GameAudioManager.Instance == null)
            return;

        suppressCallbacks = true;

        if (masterSlider != null)
        {
            masterSlider.minValue = 0f;
            masterSlider.maxValue = 1f;
            masterSlider.SetValueWithoutNotify(GameAudioManager.Instance.MasterVolume);
        }

        if (musicSlider != null)
        {
            musicSlider.minValue = 0f;
            musicSlider.maxValue = 1f;
            musicSlider.SetValueWithoutNotify(GameAudioManager.Instance.MusicVolume);
        }

        if (sfxSlider != null)
        {
            sfxSlider.minValue = 0f;
            sfxSlider.maxValue = 1f;
            sfxSlider.SetValueWithoutNotify(GameAudioManager.Instance.SfxVolume);
        }

        suppressCallbacks = false;
    }

    private void BindListeners()
    {
        if (masterSlider != null)
        {
            masterSlider.onValueChanged.RemoveListener(OnMasterChanged);
            masterSlider.onValueChanged.AddListener(OnMasterChanged);
        }

        if (musicSlider != null)
        {
            musicSlider.onValueChanged.RemoveListener(OnMusicChanged);
            musicSlider.onValueChanged.AddListener(OnMusicChanged);
        }

        if (sfxSlider != null)
        {
            sfxSlider.onValueChanged.RemoveListener(OnSfxChanged);
            sfxSlider.onValueChanged.AddListener(OnSfxChanged);
        }
    }

    private void OnMasterChanged(float value)
    {
        if (suppressCallbacks || GameAudioManager.Instance == null)
            return;

        GameAudioManager.Instance.SetMasterVolume01(value);
    }

    private void OnMusicChanged(float value)
    {
        if (suppressCallbacks || GameAudioManager.Instance == null)
            return;

        GameAudioManager.Instance.SetMusicVolume01(value);
    }

    private void OnSfxChanged(float value)
    {
        if (suppressCallbacks || GameAudioManager.Instance == null)
            return;

        GameAudioManager.Instance.SetSfxVolume01(value);
    }
}