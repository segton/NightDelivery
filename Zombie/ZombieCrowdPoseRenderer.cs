using UnityEngine;
using UnityEngine.Rendering;

[RequireComponent(typeof(MeshFilter))]
[RequireComponent(typeof(MeshRenderer))]
public class ZombieCrowdPoseRenderer : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private ZombieFlowAgent flowAgent;
    [SerializeField] private MeshFilter meshFilter;
    [SerializeField] private MeshRenderer meshRenderer;

    [Header("Baked Pose Meshes")]
    [SerializeField] private Mesh idlePose;
    [SerializeField] private Mesh runPoseA;
    [SerializeField] private Mesh runPoseB;
    [SerializeField] private Mesh runPoseC;

    [Header("Animation")]
    [SerializeField] private float idleSpeedThreshold = 0.15f;
    [SerializeField] private float runCycleRate = 7f;
    [SerializeField] private bool randomizeStartPhase = true;

    [Header("Visual Alignment")]
    [SerializeField] private Vector3 localPositionOffset = Vector3.zero;
    [SerializeField] private Vector3 localRotationOffset = Vector3.zero;
    [SerializeField] private Vector3 localScaleMultiplier = Vector3.one;

    [Header("LOD")]
    [SerializeField] private Transform distanceReference;
    [SerializeField] private float disableBeyondDistance = 80f;
    [SerializeField] private bool disableShadowsAtDistance = true;
    [SerializeField] private float shadowDisableDistance = 25f;

    private float animTimer;
    private float phaseOffset;
    private Mesh lastAssignedMesh;

    private void Reset()
    {
        meshFilter = GetComponent<MeshFilter>();
        meshRenderer = GetComponent<MeshRenderer>();

        if (flowAgent == null)
            flowAgent = GetComponentInParent<ZombieFlowAgent>();
    }

    private void Awake()
    {
        if (meshFilter == null) meshFilter = GetComponent<MeshFilter>();
        if (meshRenderer == null) meshRenderer = GetComponent<MeshRenderer>();

        if (flowAgent == null)
            flowAgent = GetComponentInParent<ZombieFlowAgent>();

        if (randomizeStartPhase)
            phaseOffset = Random.Range(0f, 10f);

        ApplyVisualOffsets();
    }

    private void Start()
    {
        if (distanceReference == null && Camera.main != null)
            distanceReference = Camera.main.transform;

        AssignMesh(idlePose != null ? idlePose : runPoseA);
        ApplyVisualOffsets();
    }

    private void LateUpdate()
    {
        if (flowAgent == null || meshFilter == null)
            return;

        ApplyVisualOffsets();
        UpdateDistanceLOD();
        UpdatePose();
    }

    private void ApplyVisualOffsets()
    {
        transform.localPosition = localPositionOffset;
        transform.localRotation = Quaternion.Euler(localRotationOffset);
        transform.localScale = localScaleMultiplier;
    }

    private void UpdateDistanceLOD()
    {
        if (distanceReference == null || meshRenderer == null)
            return;

        float dist = Vector3.Distance(transform.position, distanceReference.position);

        bool visible = dist <= disableBeyondDistance;
        if (meshRenderer.enabled != visible)
            meshRenderer.enabled = visible;

        if (!visible)
            return;

        if (disableShadowsAtDistance)
        {
            meshRenderer.shadowCastingMode =
                dist > shadowDisableDistance ? ShadowCastingMode.Off : ShadowCastingMode.On;
        }
    }

    private void UpdatePose()
    {
        if (meshRenderer != null && !meshRenderer.enabled)
            return;

        float speed = flowAgent != null ? flowAgent.CurrentSpeed : 0f;

        if (speed <= idleSpeedThreshold || runPoseA == null || runPoseB == null)
        {
            AssignMesh(idlePose != null ? idlePose : runPoseA);
            return;
        }

        animTimer += Time.deltaTime * runCycleRate;
        float t = animTimer + phaseOffset;

        Mesh nextMesh;

        if (runPoseC != null)
        {
            int frame = Mathf.FloorToInt(t % 4f);
            switch (frame)
            {
                case 0: nextMesh = runPoseA; break;
                case 1: nextMesh = runPoseB; break;
                case 2: nextMesh = runPoseC; break;
                default: nextMesh = runPoseB; break;
            }
        }
        else
        {
            int frame = Mathf.FloorToInt(t % 2f);
            nextMesh = frame == 0 ? runPoseA : runPoseB;
        }

        AssignMesh(nextMesh);
    }

    private void AssignMesh(Mesh newMesh)
    {
        if (newMesh == null || newMesh == lastAssignedMesh)
            return;

        meshFilter.sharedMesh = newMesh;
        lastAssignedMesh = newMesh;
    }

    public void SetDistanceReference(Transform target)
    {
        distanceReference = target;
    }

    public void SetVisualOffsets(Vector3 posOffset, Vector3 rotOffset, Vector3 scaleMultiplier)
    {
        localPositionOffset = posOffset;
        localRotationOffset = rotOffset;
        localScaleMultiplier = scaleMultiplier;
        ApplyVisualOffsets();
    }
}