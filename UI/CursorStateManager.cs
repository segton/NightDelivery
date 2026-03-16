using UnityEngine;
using UnityEngine.SceneManagement;

public class CursorStateManager : MonoBehaviour
{
    public static CursorStateManager Instance;

    private PauseMenuController pauseMenu;
    private GamePhaseManager phaseManager;
    private EndScreenController endScreen;

    [Header("Menu Scenes")]
    [SerializeField] private string[] menuSceneNames = { "MainMenu", "Menu" };

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }

        Instance = this;
        DontDestroyOnLoad(gameObject);

        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    private void OnDestroy()
    {
        if (Instance == this)
            SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void Update()
    {
        UpdateCursorState();
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        RefreshReferences();
        UpdateCursorState();
    }

    private void RefreshReferences()
    {
        pauseMenu = FindFirstObjectByType<PauseMenuController>();
        phaseManager = FindFirstObjectByType<GamePhaseManager>();
        endScreen = FindFirstObjectByType<EndScreenController>();
    }

    private void UpdateCursorState()
    {
        bool showCursor = false;

        Scene currentScene = SceneManager.GetActiveScene();

        foreach (string menuScene in menuSceneNames)
        {
            if (currentScene.name == menuScene)
            {
                ApplyCursor(true);
                return;
            }
        }

        if (pauseMenu != null && pauseMenu.IsPaused)
            showCursor = true;
        else if (phaseManager != null && phaseManager.IsGarageDay)
            showCursor = true;
        else
        {
            if (endScreen == null)
                endScreen = FindFirstObjectByType<EndScreenController>();

            if (endScreen != null && endScreen.IsShowingResults)
                showCursor = true;
        }

        ApplyCursor(showCursor);
    }

    public void ForceShowCursor()
    {
        ApplyCursor(true);
    }

    public void ForceHideCursor()
    {
        ApplyCursor(false);
    }

    private void ApplyCursor(bool visible)
    {
        Cursor.visible = visible;
        Cursor.lockState = visible ? CursorLockMode.None : CursorLockMode.Locked;
    }
}