using System;
using UnityEngine;
using UnityEngine.Rendering;

public class GamePhaseManager : MonoBehaviour
{
    public enum GamePhase
    {
        GarageDay,
        DeliveryNight
    }

    [SerializeField] private GarageTurntableController garageTurntable;

    [SerializeField] private GameObject[] garageDayObjects;
    [SerializeField] private GameObject[] deliveryNightObjects;

    [Header("Current Phase")]
    [SerializeField] private GamePhase currentPhase = GamePhase.GarageDay;
    [SerializeField] private bool applyOnStart = true;

    [Header("Testing")]
    [SerializeField] private bool enableTestToggle = true;
    [SerializeField] private KeyCode toggleKey = KeyCode.T;
    [SerializeField] private float toggleCooldown = 0.2f;

    [Header("Skyboxes")]
    [SerializeField] private Material daySkybox;
    [SerializeField] private Material nightSkybox;

    [Header("Directional Light")]
    [SerializeField] private Light mainDirectionalLight;
    [SerializeField] private Color dayLightColor = Color.white;
    [SerializeField] private float dayLightIntensity = 1.2f;
    [SerializeField] private Color nightLightColor = new Color(0.45f, 0.5f, 0.8f);
    [SerializeField] private float nightLightIntensity = 0.25f;

    [Header("Ambient Lighting")]
    [SerializeField] private AmbientMode ambientMode = AmbientMode.Flat;
    [SerializeField] private Color dayAmbientLight = new Color(0.75f, 0.75f, 0.75f);
    [SerializeField] private Color nightAmbientLight = new Color(0.12f, 0.14f, 0.2f);

    [Header("Fog")]
    [SerializeField] private bool useFog = true;
    [SerializeField] private Color dayFogColor = new Color(0.8f, 0.85f, 0.9f);
    [SerializeField] private float dayFogDensity = 0.002f;
    [SerializeField] private Color nightFogColor = new Color(0.05f, 0.06f, 0.08f);
    [SerializeField] private float nightFogDensity = 0.01f;



    [Header("Vehicle")]
    [SerializeField] private Transform playerVehicle;
    [SerializeField] private Rigidbody vehicleRigidbody;
    [SerializeField] private TruckController truckController;
    [SerializeField] private Transform garageSpawnPoint;
    [SerializeField] private Transform deliverySpawnPoint;

    [Header("Managers")]
    [SerializeField] private GarageManager garageManager;
    [SerializeField] private CameraModeSwitcher cameraModeSwitcher;

    public static event Action<GamePhase> OnPhaseChanged;
    public bool ShouldMuteZombieAudio => IsGarageDay;

    private bool isTransitioning;
    private float lastToggleTime = -999f;


    public GamePhase CurrentPhase => currentPhase;
    public bool IsGarageDay => currentPhase == GamePhase.GarageDay;
    public bool IsDeliveryNight => currentPhase == GamePhase.DeliveryNight;

    private void Awake()
    {
        if (playerVehicle != null && vehicleRigidbody == null)
            vehicleRigidbody = playerVehicle.GetComponent<Rigidbody>();

        if (playerVehicle != null && truckController == null)
            truckController = playerVehicle.GetComponent<TruckController>();
    }

    private void Start()
    {
        if (applyOnStart)
            ApplyPhase();
    }

    private void Update()
    {
        if (!enableTestToggle || isTransitioning)
            return;

        if (Time.unscaledTime - lastToggleTime < toggleCooldown)
            return;

        if (Input.GetKeyDown(toggleKey))
        {
            lastToggleTime = Time.unscaledTime;
            TogglePhase();
        }
    }

    [ContextMenu("Set Garage Day")]
    public void SetGarageDay()
    {
        if (currentPhase == GamePhase.GarageDay) return;
        currentPhase = GamePhase.GarageDay;
        ApplyPhase();
    }

    [ContextMenu("Set Delivery Night")]
    public void SetDeliveryNight()
    {
        Debug.Log("[GamePhaseManager] SetDeliveryNight called");

        if (currentPhase == GamePhase.DeliveryNight)
        {
            Debug.Log("[GamePhaseManager] Already in DeliveryNight");
            return;
        }

        currentPhase = GamePhase.DeliveryNight;
        ApplyPhase();

        Debug.Log("[GamePhaseManager] SetDeliveryNight finished");
    }

    [ContextMenu("Toggle Phase")]
    public void TogglePhase()
    {
        currentPhase = IsGarageDay ? GamePhase.DeliveryNight : GamePhase.GarageDay;
        ApplyPhase();
    }

    public void ApplyPhase()
    {
        isTransitioning = true;

        bool isDay = IsGarageDay;

        ApplyVisuals(isDay);
        ApplyObjectGroups(isDay);
        MoveVehicleToPhaseSpawn(isDay);
        ApplyVehicleState(isDay);
        ApplyTurntableState(isDay);
        ApplyCursorState(isDay);
        HandleGarageState(isDay);
        ApplyCameraState(isDay);

        OnPhaseChanged?.Invoke(currentPhase);

        if (GameAudioManager.Instance != null)
        {
            if (IsGarageDay)
                GameAudioManager.Instance.PlayGarageMusic();
            else
                GameAudioManager.Instance.PlayDeliveryNightMusic();
        }

        Debug.Log($"[GamePhaseManager] Applied phase: {currentPhase}");

        isTransitioning = false;
    }

    private void ApplyTurntableState(bool isDay)
    {
        if (garageTurntable != null)
            garageTurntable.SetTurntableActive(isDay);

        if (vehicleRigidbody != null)
            vehicleRigidbody.isKinematic = isDay;
    }
    private void ApplyVisuals(bool isDay)
    {
        if (isDay && daySkybox != null)
            RenderSettings.skybox = daySkybox;
        else if (!isDay && nightSkybox != null)
            RenderSettings.skybox = nightSkybox;

        RenderSettings.ambientMode = ambientMode;
        RenderSettings.ambientLight = isDay ? dayAmbientLight : nightAmbientLight;

        RenderSettings.fog = useFog;
        RenderSettings.fogColor = isDay ? dayFogColor : nightFogColor;
        RenderSettings.fogDensity = isDay ? dayFogDensity : nightFogDensity;

        if (mainDirectionalLight != null)
        {
            mainDirectionalLight.color = isDay ? dayLightColor : nightLightColor;
            mainDirectionalLight.intensity = isDay ? dayLightIntensity : nightLightIntensity;
        }

        DynamicGI.UpdateEnvironment();
    }

    private void ApplyObjectGroups(bool isDay)
    {
        SetObjectsActive(garageDayObjects, isDay);
        SetObjectsActive(deliveryNightObjects, !isDay);
    }

    private void SetObjectsActive(GameObject[] objects, bool active)
    {
        if (objects == null)
            return;

        for (int i = 0; i < objects.Length; i++)
        {
            if (objects[i] != null)
                objects[i].SetActive(active);
        }
    }

    private void MoveVehicleToPhaseSpawn(bool isDay)
    {
        if (playerVehicle == null)
            return;

        Transform targetSpawn = isDay ? garageSpawnPoint : deliverySpawnPoint;
        if (targetSpawn == null)
            return;

        if (vehicleRigidbody != null)
        {
            vehicleRigidbody.isKinematic = true;
            vehicleRigidbody.linearVelocity = Vector3.zero;
            vehicleRigidbody.angularVelocity = Vector3.zero;
        }

        playerVehicle.SetPositionAndRotation(targetSpawn.position, targetSpawn.rotation);

        Physics.SyncTransforms();

        if (vehicleRigidbody != null)
        {
            vehicleRigidbody.isKinematic = isDay;
            vehicleRigidbody.WakeUp();
        }
    }

    private void ApplyCursorState(bool isDay)
    {
        Cursor.lockState = isDay ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isDay;
    }
    private void ApplyVehicleState(bool isDay)
    {
        if (truckController != null)
            truckController.allowInput = !isDay;
    }

    private void HandleGarageState(bool isDay)
    {
        if (garageManager == null)
            return;

        if (isDay)
            garageManager.OpenGarage();
        else
            garageManager.CloseGarageAndLockCursor();
    }

    private void ApplyCameraState(bool isDay)
    {
        if (cameraModeSwitcher == null)
            return;

        if (isDay)
            cameraModeSwitcher.SetGarage();
        else
            cameraModeSwitcher.SetExternal();
    }
}