using UnityEngine;

public class PauseMenuButtons : MonoBehaviour
{
    [SerializeField] private PauseMenuController pauseMenu;

    public void ResumeGame()
    {
        if (pauseMenu != null)
            pauseMenu.ResumeGame();
    }

    public void OpenSettings()
    {
        if (pauseMenu != null)
            pauseMenu.OpenSettingsPanel();
    }

    public void BackToPauseMain()
    {
        if (pauseMenu != null)
            pauseMenu.ReturnFromSettings();
    }

    public void GoToMainMenu()
    {
        if (pauseMenu != null)
            pauseMenu.GoToMainMenu();
    }
}