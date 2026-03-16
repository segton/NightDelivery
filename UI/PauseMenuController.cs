using UnityEngine;
using UnityEngine.SceneManagement;

public class PauseMenuController : MonoBehaviour
{
    [Header("Panels")]
    [SerializeField] private GameObject pauseRoot;
    [SerializeField] private GameObject mainPanel;
    [SerializeField] private GameObject settingsPanel;

    [Header("Settings UI")]
    [SerializeField] private AudioSettingsUI audioSettingsUI;

    [Header("Input")]
    [SerializeField] private KeyCode toggleKey = KeyCode.Escape;

    [Header("Availability")]
    [SerializeField] private bool requireDeliveryNightPhase = true;

    [Header("Scene")]
    [SerializeField] private string mainMenuSceneName = "MainMenu";

    private GamePhaseManager phaseManager;
    private bool isPaused;

    public bool IsPaused => isPaused;

    private void Awake()
    {
        phaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (pauseRoot != null)
            pauseRoot.SetActive(false);

        if (mainPanel != null)
            mainPanel.SetActive(true);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    private void OnEnable()
    {
        GamePhaseManager.OnPhaseChanged += HandlePhaseChanged;
    }

    private void OnDisable()
    {
        GamePhaseManager.OnPhaseChanged -= HandlePhaseChanged;

        if (isPaused)
            ResumeGame();
    }

    private void Update()
    {
        if (Input.GetKeyDown(toggleKey))
        {
            if (isPaused)
            {
                if (settingsPanel != null && settingsPanel.activeSelf)
                    OpenMainPanel();
                else
                    ResumeGame();
            }
            else if (CanOpenPauseMenu())
            {
                PauseGame();
            }
        }
    }

    private void HandlePhaseChanged(GamePhaseManager.GamePhase phase)
    {
        phaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (isPaused && !CanOpenPauseMenu())
            ResumeGame();
    }

    private bool CanOpenPauseMenu()
    {
        if (!gameObject.scene.isLoaded)
            return false;

        if (!requireDeliveryNightPhase)
            return true;

        if (phaseManager == null)
            phaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (phaseManager == null)
            return true;

        return phaseManager.IsDeliveryNight;
    }
    public void QuitGame()
    {
        Time.timeScale = 1f;

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.ResumeMusicFromMenu();

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
    Application.Quit();
#endif
    }
    public void PauseGame()
    {
        if (isPaused)
            return;

        isPaused = true;

        if (pauseRoot != null)
            pauseRoot.SetActive(true);

        OpenMainPanel();

        Time.timeScale = 0f;

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.PauseMusicForMenu();

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    public void ResumeGame()
    {
        if (!isPaused)
            return;

        isPaused = false;

        if (pauseRoot != null)
            pauseRoot.SetActive(false);

        Time.timeScale = 1f;

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.ResumeMusicFromMenu();

        if (phaseManager == null)
            phaseManager = FindFirstObjectByType<GamePhaseManager>();

        if (phaseManager != null && phaseManager.IsDeliveryNight)
        {
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
        else
        {
            Cursor.lockState = CursorLockMode.None;
            Cursor.visible = true;
        }
    }

    public void OpenSettingsPanel()
    {
        if (mainPanel != null)
            mainPanel.SetActive(false);

        if (settingsPanel != null)
            settingsPanel.SetActive(true);

        if (audioSettingsUI != null)
            audioSettingsUI.RefreshFromAudioManager();
    }

    public void OpenMainPanel()
    {
        if (mainPanel != null)
            mainPanel.SetActive(true);

        if (settingsPanel != null)
            settingsPanel.SetActive(false);
    }

    public void ReturnFromSettings()
    {
        OpenMainPanel();
    }

    public void GoToMainMenu()
    {
        Time.timeScale = 1f;

        if (GameAudioManager.Instance != null)
            GameAudioManager.Instance.ResumeMusicFromMenu();

        if (CursorStateManager.Instance != null)
            CursorStateManager.Instance.ForceShowCursor();
        else
        {
            Cursor.visible = true;
            Cursor.lockState = CursorLockMode.None;
        }
        SceneManager.LoadScene(mainMenuSceneName);
    }
}