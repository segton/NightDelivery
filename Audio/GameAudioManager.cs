using System;
using UnityEngine;
using UnityEngine.Audio;
using UnityEngine.SceneManagement;

public class GameAudioManager : MonoBehaviour
{
    public static GameAudioManager Instance { get; private set; }

    public const string MasterPrefKey = "MasterVolume";
    public const string MusicPrefKey = "MusicVolume";
    public const string SfxPrefKey = "SFXVolume";

    public static event Action<float> OnMasterVolumeChanged;
    public static event Action<float> OnMusicVolumeChanged;
    public static event Action<float> OnSfxVolumeChanged;

    [Header("Mixer")]
    [SerializeField] private AudioMixer mixer;
    [SerializeField] private string masterVolumeParam = "MasterVolume";
    [SerializeField] private string musicVolumeParam = "MusicVolume";
    [SerializeField] private string sfxVolumeParam = "SFXVolume";

    [Header("Music")]
    [SerializeField] private AudioSource musicSource;
    [SerializeField] private AudioClip garageMusic;
    [SerializeField] private AudioClip deliveryNightMusic;
    [SerializeField] private float musicFadeSpeed = 1.75f;

    private float masterVolume = 1f;
    private float musicVolume = 1f;
    private float sfxVolume = 1f;

    private AudioClip targetClip;
    private bool initialized;
    private bool musicPausedByMenu;

    public float MasterVolume => masterVolume;
    public float MusicVolume => musicVolume;
    public float SfxVolume => sfxVolume;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        LoadVolumes();
        ApplyAllMixerVolumes();

        if (musicSource != null)
        {
            musicSource.playOnAwake = false;
            musicSource.loop = true;
            musicSource.ignoreListenerPause = true;
        }

        SceneManager.sceneLoaded += OnSceneLoaded;
        initialized = true;
    }

    private void Start()
    {
        PlayGarageMusic();
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Update()
    {
        UpdateMusicTransition();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshPhaseMusicFromScene();
    }

    public void SetMasterVolume01(float value)
    {
        masterVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MasterPrefKey, masterVolume);
        ApplyMixerVolume(masterVolumeParam, masterVolume);
        PlayerPrefs.Save();
        OnMasterVolumeChanged?.Invoke(masterVolume);
    }

    public void SetMusicVolume01(float value)
    {
        musicVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(MusicPrefKey, musicVolume);
        ApplyMixerVolume(musicVolumeParam, musicVolume);
        PlayerPrefs.Save();
        OnMusicVolumeChanged?.Invoke(musicVolume);
    }

    public void SetSfxVolume01(float value)
    {
        sfxVolume = Mathf.Clamp01(value);
        PlayerPrefs.SetFloat(SfxPrefKey, sfxVolume);
        ApplyMixerVolume(sfxVolumeParam, sfxVolume);
        PlayerPrefs.Save();
        OnSfxVolumeChanged?.Invoke(sfxVolume);
    }

    public void PlayGarageMusic()
    {
        targetClip = garageMusic;
    }

    public void PlayDeliveryNightMusic()
    {
        targetClip = deliveryNightMusic;
    }

    public void PauseMusicForMenu()
    {
        musicPausedByMenu = true;

        if (musicSource != null && musicSource.isPlaying)
            musicSource.Pause();
    }

    public void ResumeMusicFromMenu()
    {
        musicPausedByMenu = false;

        if (musicSource != null && musicSource.clip != null)
            musicSource.UnPause();
    }

    public void RefreshPhaseMusicFromScene()
    {
        GamePhaseManager phaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (phaseManager == null)
        {
            PlayGarageMusic();
            return;
        }

        if (phaseManager.IsGarageDay)
            PlayGarageMusic();
        else
            PlayDeliveryNightMusic();
    }

    private void LoadVolumes()
    {
        masterVolume = PlayerPrefs.GetFloat(MasterPrefKey, 1f);
        musicVolume = PlayerPrefs.GetFloat(MusicPrefKey, 1f);
        sfxVolume = PlayerPrefs.GetFloat(SfxPrefKey, 1f);
    }

    private void ApplyAllMixerVolumes()
    {
        ApplyMixerVolume(masterVolumeParam, masterVolume);
        ApplyMixerVolume(musicVolumeParam, musicVolume);
        ApplyMixerVolume(sfxVolumeParam, sfxVolume);
    }

    private void ApplyMixerVolume(string paramName, float value01)
    {
        if (mixer == null || string.IsNullOrWhiteSpace(paramName))
            return;

        float dB = Linear01ToDb(value01);
        mixer.SetFloat(paramName, dB);
    }

    private static float Linear01ToDb(float value01)
    {
        if (value01 <= 0.0001f)
            return -80f;

        return Mathf.Log10(value01) * 20f;
    }

    private void UpdateMusicTransition()
    {
        if (!initialized || musicSource == null || musicPausedByMenu)
            return;

        if (targetClip == null)
        {
            if (musicSource.isPlaying)
            {
                musicSource.volume = Mathf.MoveTowards(
                    musicSource.volume,
                    0f,
                    musicFadeSpeed * Time.unscaledDeltaTime);

                if (musicSource.volume <= 0.001f)
                    musicSource.Stop();
            }

            return;
        }

        if (musicSource.clip != targetClip)
        {
            if (musicSource.isPlaying && musicSource.volume > 0.001f)
            {
                musicSource.volume = Mathf.MoveTowards(
                    musicSource.volume,
                    0f,
                    musicFadeSpeed * Time.unscaledDeltaTime);

                if (musicSource.volume > 0.001f)
                    return;

                musicSource.Stop();
            }

            musicSource.clip = targetClip;
            musicSource.volume = 0f;
            musicSource.Play();
        }

        musicSource.volume = Mathf.MoveTowards(
            musicSource.volume,
            1f,
            musicFadeSpeed * Time.unscaledDeltaTime);
    }
}