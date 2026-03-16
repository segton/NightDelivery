using Unity.Entities;
using UnityEngine;

public class MirrorManager : MonoBehaviour
{
    [System.Serializable]
    public class MirrorEntry
    {
        public string name;
        public Camera mirrorCamera;
        public Renderer mirrorSurface;

        [Min(1)] public int updateEveryNFrames = 1;
        public float invisibleDisableDelay = 0.2f;
        public bool alwaysRender = false;

        [HideInInspector] public int frameOffset;
        [HideInInspector] public float lastVisibleTime;
        [HideInInspector] public bool isActive;
    }

    [Header("References")]
    [SerializeField] private Camera mainCamera;
    [SerializeField] private MirrorEntry[] mirrors;

    [Header("Global")]
    [SerializeField] private bool mirrorsEnabled = true;

    [Header("ECS Sync")]
    [SerializeField] private bool completeEcsJobsBeforeMirrorRender = true;

    private Plane[] frustumPlanes;

    private void Awake()
    {
        if (!mainCamera) mainCamera = Camera.main;

        for (int i = 0; i < mirrors.Length; i++)
        {
            mirrors[i].frameOffset = i;

            if (mirrors[i].mirrorCamera)
            {
                mirrors[i].mirrorCamera.enabled = false;
            }
        }
    }

    private void LateUpdate()
    {
        if (!mainCamera || mirrors == null)
            return;

        // Important for Entities Graphics + manual Camera.Render()
        if (completeEcsJobsBeforeMirrorRender)
        {
            World world = World.DefaultGameObjectInjectionWorld;
            if (world != null && world.IsCreated)
            {
                world.EntityManager.CompleteAllTrackedJobs();
            }
        }

        frustumPlanes = GeometryUtility.CalculateFrustumPlanes(mainCamera);

        for (int i = 0; i < mirrors.Length; i++)
        {
            MirrorEntry m = mirrors[i];
            if (m == null || m.mirrorCamera == null)
                continue;

            if (!mirrorsEnabled)
            {
                SetMirrorCameraState(m, false);
                continue;
            }

            bool visible = m.alwaysRender || IsMirrorVisible(m);

            if (visible)
                m.lastVisibleTime = Time.unscaledTime;

            bool keepAlive = (Time.unscaledTime - m.lastVisibleTime) <= m.invisibleDisableDelay;

            SetMirrorCameraState(m, keepAlive);

            if (keepAlive && ShouldRenderThisFrame(m))
            {
                if (completeEcsJobsBeforeMirrorRender)
                {
                    World world = World.DefaultGameObjectInjectionWorld;
                    if (world != null && world.IsCreated)
                    {
                        world.EntityManager.CompleteAllTrackedJobs();
                    }
                }

                m.mirrorCamera.Render();
            }
        }
    }

    private bool IsMirrorVisible(MirrorEntry mirror)
    {
        if (!mirror.mirrorSurface) return true;
        return GeometryUtility.TestPlanesAABB(frustumPlanes, mirror.mirrorSurface.bounds);
    }

    private bool ShouldRenderThisFrame(MirrorEntry mirror)
    {
        return ((Time.frameCount + mirror.frameOffset) % Mathf.Max(1, mirror.updateEveryNFrames)) == 0;
    }

    private void SetMirrorCameraState(MirrorEntry mirror, bool active)
    {
        if (mirror.isActive == active)
            return;

        mirror.isActive = active;
        mirror.mirrorCamera.gameObject.SetActive(active);
    }

    public void SetMirrorsEnabled(bool enabled)
    {
        mirrorsEnabled = enabled;

        if (!enabled)
        {
            for (int i = 0; i < mirrors.Length; i++)
            {
                if (mirrors[i] != null)
                    SetMirrorCameraState(mirrors[i], false);
            }
        }
    }
}