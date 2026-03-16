using UnityEngine;
using Unity.Cinemachine;

public class CameraModeSwitcher : MonoBehaviour
{
    public enum CameraMode
    {
        Garage,
        External,
        Interior
    }

    [Header("Cameras (Virtual)")]
    [SerializeField] private CinemachineCamera garageCam;
    [SerializeField] private CinemachineCamera externalCam;
    [SerializeField] private CinemachineCamera interiorCam;

    [Header("Output Camera (real camera)")]
    [SerializeField] private Camera outputCamera;

    [Header("Culling Masks")]
    [SerializeField] private LayerMask garageCullingMask;
    [SerializeField] private LayerMask externalCullingMask;
    [SerializeField] private LayerMask interiorCullingMask;

    [Header("HUD")]
    [SerializeField] private GameObject truckHudRoot;

    [Header("Mirrors")]
    [SerializeField] private GameObject[] mirrorRoots;
    [SerializeField] private Camera[] mirrorCameras;

    [Header("Priorities")]
    [SerializeField] private int activePriority = 20;
    [SerializeField] private int inactivePriority = 5;

    public CameraMode CurrentMode { get; private set; }

    void Reset()
    {
        if (!outputCamera) outputCamera = Camera.main;
    }

    void Start()
    {
        if (!outputCamera) outputCamera = Camera.main;
        SetGarage();
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Alpha0)) SetGarage();
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetExternal();
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetInterior();
    }

    public void SetGarage()
    {
        CurrentMode = CameraMode.Garage;

        SetCameraActive(garageCam, true, activePriority);
        SetCameraActive(externalCam, false, inactivePriority);
        SetCameraActive(interiorCam, false, inactivePriority);

        if (outputCamera) outputCamera.cullingMask = garageCullingMask;

        if (truckHudRoot) truckHudRoot.SetActive(false);
        SetMirrorsActive(false);
    }

    public void SetExternal()
    {
        CurrentMode = CameraMode.External;

        SetCameraActive(garageCam, false, inactivePriority);
        SetCameraActive(externalCam, true, activePriority);
        SetCameraActive(interiorCam, false, inactivePriority);

        if (outputCamera) outputCamera.cullingMask = externalCullingMask;

        if (truckHudRoot) truckHudRoot.SetActive(true);
        SetMirrorsActive(false);
    }

    public void SetInterior()
    {
        CurrentMode = CameraMode.Interior;

        SetCameraActive(garageCam, false, inactivePriority);
        SetCameraActive(externalCam, false, inactivePriority);
        SetCameraActive(interiorCam, true, activePriority);

        if (outputCamera) outputCamera.cullingMask = interiorCullingMask;

        if (truckHudRoot) truckHudRoot.SetActive(false);
        SetMirrorsActive(true);
    }

    private void SetCameraActive(CinemachineCamera cam, bool active, int priority)
    {
        if (!cam) return;

        cam.Priority = priority;
        cam.gameObject.SetActive(active);
    }

    void SetMirrorsActive(bool active)
    {
        if (mirrorRoots != null)
        {
            for (int i = 0; i < mirrorRoots.Length; i++)
            {
                if (mirrorRoots[i]) mirrorRoots[i].SetActive(active);
            }
        }

        if (mirrorCameras != null)
        {
            for (int i = 0; i < mirrorCameras.Length; i++)
            {
                if (mirrorCameras[i]) mirrorCameras[i].enabled = active;
            }
        }
    }
}