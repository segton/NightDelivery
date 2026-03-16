using UnityEngine;

public class StartScreenController : MonoBehaviour
{
    [Header("UI")]
    [SerializeField] private GameObject panel;

    [Header("Optional Gameplay Objects")]
    [SerializeField] private GameObject truckController;   // player movement script object
    [SerializeField] private GameObject cameraController;  // optional camera script

    void Start()
    {
        panel.SetActive(true);

        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // disable player control while reading objectives
        if (truckController) truckController.SetActive(false);
        if (cameraController) cameraController.SetActive(false);
    }

    public void StartDriving()
    {
        panel.SetActive(false);

        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;

        if (truckController) truckController.SetActive(true);
        if (cameraController) cameraController.SetActive(true);
    }
}