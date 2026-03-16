using UnityEngine;
using Unity.Cinemachine;

public class CinemachineZoom : MonoBehaviour
{
    [Header("Target")]
    [SerializeField] private CinemachineCamera vcam;

    [Header("Zoom Settings")]
    [SerializeField] private float zoomSpeed = 5f;
    [SerializeField] private float minDistance = 5f;
    [SerializeField] private float maxDistance = 18f;

    [Header("Optional Smoothing")]
    [SerializeField] private float zoomLerpSpeed = 10f;

    private CinemachineOrbitalFollow orbital;
    private float targetRadius;

    private void Awake()
    {
        if (vcam == null)
            vcam = GetComponent<CinemachineCamera>();

        if (vcam == null)
        {
            Debug.LogError("[CinemachineZoom] No CinemachineCamera assigned or found.");
            enabled = false;
            return;
        }

        orbital = vcam.GetCinemachineComponent(CinemachineCore.Stage.Body) as CinemachineOrbitalFollow;

        if (orbital == null)
        {
            Debug.LogError("[CinemachineZoom] No CinemachineOrbitalFollow found in the Body stage.");
            enabled = false;
            return;
        }

        targetRadius = Mathf.Clamp(orbital.Radius, minDistance, maxDistance);
        orbital.Radius = targetRadius;
    }

    private void Update()
    {
        float scroll = Input.GetAxis("Mouse ScrollWheel");
        if (Mathf.Abs(scroll) > 0.0001f)
        {
            targetRadius -= scroll * zoomSpeed;
            targetRadius = Mathf.Clamp(targetRadius, minDistance, maxDistance);
        }

        orbital.Radius = Mathf.Lerp(
            orbital.Radius,
            targetRadius,
            1f - Mathf.Exp(-zoomLerpSpeed * Time.deltaTime)
        );
    }
}