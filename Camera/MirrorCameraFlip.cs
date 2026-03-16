using UnityEngine;
using UnityEngine.Rendering;

[ExecuteAlways]
[RequireComponent(typeof(Camera))]
public class MirrorCameraFlip : MonoBehaviour
{
    [SerializeField] private bool flipHorizontally = true;

    private Camera cam;

    private Matrix4x4 originalProjection;
    private bool originalOrtho;
    private bool hadOriginal;

    void OnEnable()
    {
        cam = GetComponent<Camera>();
        RenderPipelineManager.beginCameraRendering += BeginCameraRendering;
        RenderPipelineManager.endCameraRendering += EndCameraRendering;
    }

    void OnDisable()
    {
        RenderPipelineManager.beginCameraRendering -= BeginCameraRendering;
        RenderPipelineManager.endCameraRendering -= EndCameraRendering;

        GL.invertCulling = false;

        if (cam && hadOriginal)
        {
            cam.orthographic = originalOrtho;
            cam.projectionMatrix = originalProjection;
        }
    }

    private void BeginCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (!flipHorizontally) return;
        if (!cam || renderingCamera != cam) return;

        // Save current state
        originalOrtho = cam.orthographic;
        originalProjection = cam.projectionMatrix;
        hadOriginal = true;

        // IMPORTANT: rebuild a clean perspective projection for this frame
        // so we don't accumulate/lock a weird matrix.
        cam.orthographic = false;       // keep perspective
        cam.ResetProjectionMatrix();    // rebuild from FOV/aspect/near/far

        var p = cam.projectionMatrix;
        p.m00 *= -1f;                   // horizontal flip
        cam.projectionMatrix = p;

        GL.invertCulling = true;        // fix winding
    }

    private void EndCameraRendering(ScriptableRenderContext context, Camera renderingCamera)
    {
        if (!flipHorizontally) return;
        if (!cam || renderingCamera != cam) return;

        GL.invertCulling = false;

        // Restore to exactly what it was before
        cam.orthographic = originalOrtho;
        cam.projectionMatrix = originalProjection;
    }
}