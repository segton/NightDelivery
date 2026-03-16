using UnityEngine;

public class GarageTurntableController : MonoBehaviour
{
    private enum TurntableState
    {
        Auto,
        Dragging,
        Momentum
    }

    [Header("Target")]
    [SerializeField] private Transform targetToRotate;

    [Header("Drag Area")]
    [Tooltip("Drag must begin inside this UI RectTransform. Outside clicks do nothing.")]
    [SerializeField] private RectTransform dragArea;

    [Header("Auto Rotation")]
    [SerializeField] private bool autoRotate = true;
    [SerializeField] private float autoRotateSpeed = 60f;
    [SerializeField] private float autoRotateSmoothness = 8f;
    [SerializeField] private float autoResumeDelay = 0.4f;

    [Header("Drag")]
    [SerializeField] private float dragSensitivity = 0.15f;
    [SerializeField] private bool invertDrag = false;
    [SerializeField] private float minDragPixels = 1.5f;

    [Header("Momentum")]
    [SerializeField] private bool enableMomentum = true;
    [SerializeField] private float releaseMomentumMultiplier = 1.0f;
    [SerializeField] private float maxMomentumSpeed = 120f;
    [SerializeField] private float momentumFriction = 180f;
    [SerializeField] private float momentumEndThreshold = 3f;

    private TurntableState currentState = TurntableState.Auto;

    private bool pointerStartedInValidArea;
    private float lastPointerX;
    private float lastPointerTime;

    private float currentAngularVelocity;
    private float targetAngularVelocity;

    private float releaseVelocity;
    private float autoResumeTime;

    private void Awake()
    {
        if (targetToRotate == null)
            targetToRotate = transform;
    }

    private void OnEnable()
    {
        ResetState();
    }

    private void Update()
    {
        HandleMouseInput();
        HandleTouchInput();
        UpdateRotation();
    }

    private void HandleMouseInput()
    {
        if (Input.GetMouseButtonDown(0))
        {
            pointerStartedInValidArea = PointerIsAllowed(Input.mousePosition);
            if (!pointerStartedInValidArea)
                return;

            currentState = TurntableState.Dragging;
            lastPointerX = Input.mousePosition.x;
            lastPointerTime = Time.unscaledTime;
            releaseVelocity = 0f;
        }

        if (Input.GetMouseButton(0))
        {
            if (currentState != TurntableState.Dragging || !pointerStartedInValidArea)
                return;

            float now = Time.unscaledTime;
            float currentX = Input.mousePosition.x;

            float deltaX = currentX - lastPointerX;
            float deltaTime = Mathf.Max(0.016f, now - lastPointerTime);

            lastPointerX = currentX;
            lastPointerTime = now;

            ApplyDrag(deltaX, deltaTime);
        }

        if (Input.GetMouseButtonUp(0))
        {
            if (!pointerStartedInValidArea)
                return;

            EndDrag();
            pointerStartedInValidArea = false;
        }
    }

    private void HandleTouchInput()
    {
        if (Input.touchCount == 0)
            return;

        Touch touch = Input.GetTouch(0);

        switch (touch.phase)
        {
            case TouchPhase.Began:
                pointerStartedInValidArea = PointerIsAllowed(touch.position);
                if (!pointerStartedInValidArea)
                    return;

                currentState = TurntableState.Dragging;
                lastPointerX = touch.position.x;
                lastPointerTime = Time.unscaledTime;
                releaseVelocity = 0f;
                break;

            case TouchPhase.Moved:
                if (currentState != TurntableState.Dragging || !pointerStartedInValidArea)
                    return;

                float now = Time.unscaledTime;
                float currentX = touch.position.x;

                float deltaX = currentX - lastPointerX;
                float deltaTime = Mathf.Max(0.016f, now - lastPointerTime);

                lastPointerX = currentX;
                lastPointerTime = now;

                ApplyDrag(deltaX, deltaTime);
                break;

            case TouchPhase.Ended:
            case TouchPhase.Canceled:
                if (!pointerStartedInValidArea)
                    return;

                EndDrag();
                pointerStartedInValidArea = false;
                break;
        }
    }

    private void ApplyDrag(float deltaX, float deltaTime)
    {
        if (Mathf.Abs(deltaX) < minDragPixels)
            return;

        float direction = invertDrag ? 1f : -1f;

        float dragDegrees = deltaX * dragSensitivity * direction;
        targetToRotate.Rotate(0f, dragDegrees, 0f, Space.World);

        // Store release velocity only while actively dragging
        float rawVelocity = dragDegrees / deltaTime;
        releaseVelocity = Mathf.Clamp(rawVelocity, -maxMomentumSpeed, maxMomentumSpeed);

        currentAngularVelocity = 0f;
        targetAngularVelocity = 0f;
    }

    private void EndDrag()
    {
        if (enableMomentum && Mathf.Abs(releaseVelocity) > 0.01f)
        {
            currentState = TurntableState.Momentum;
            currentAngularVelocity = releaseVelocity * releaseMomentumMultiplier;
            currentAngularVelocity = Mathf.Clamp(currentAngularVelocity, -maxMomentumSpeed, maxMomentumSpeed);
        }
        else
        {
            currentState = TurntableState.Auto;
            autoResumeTime = Time.unscaledTime + autoResumeDelay;
        }
    }

    private void UpdateRotation()
    {
        float dt = Time.deltaTime;

        switch (currentState)
        {
            case TurntableState.Auto:
                UpdateAutoRotation(dt);
                break;

            case TurntableState.Dragging:
                // Drag directly rotates in ApplyDrag, no auto or momentum here
                break;

            case TurntableState.Momentum:
                UpdateMomentum(dt);
                break;
        }
    }

    private void UpdateAutoRotation(float dt)
    {
        float desiredSpeed = 0f;

        if (autoRotate && Time.unscaledTime >= autoResumeTime)
            desiredSpeed = autoRotateSpeed;

        currentAngularVelocity = Mathf.Lerp(
            currentAngularVelocity,
            desiredSpeed,
            1f - Mathf.Exp(-autoRotateSmoothness * dt)
        );

        if (Mathf.Abs(currentAngularVelocity) > 0.001f)
            targetToRotate.Rotate(0f, currentAngularVelocity * dt, 0f, Space.World);
    }

    private void UpdateMomentum(float dt)
    {
        targetToRotate.Rotate(0f, currentAngularVelocity * dt, 0f, Space.World);

        currentAngularVelocity = Mathf.MoveTowards(
            currentAngularVelocity,
            0f,
            momentumFriction * dt
        );

        if (Mathf.Abs(currentAngularVelocity) <= momentumEndThreshold)
        {
            currentAngularVelocity = 0f;
            currentState = TurntableState.Auto;
            autoResumeTime = Time.unscaledTime + autoResumeDelay;
        }
    }

    private bool PointerIsAllowed(Vector2 screenPosition)
    {
        if (dragArea == null)
            return true;

        return RectTransformUtility.RectangleContainsScreenPoint(dragArea, screenPosition, null);
    }

    public void SetTurntableActive(bool active)
    {
        enabled = active;

        if (active)
            ResetState();
        else
        {
            currentAngularVelocity = 0f;
            targetAngularVelocity = 0f;
            releaseVelocity = 0f;
        }
    }

    private void ResetState()
    {
        pointerStartedInValidArea = false;
        releaseVelocity = 0f;
        autoResumeTime = 0f;
        currentState = TurntableState.Auto;
        currentAngularVelocity = autoRotate ? autoRotateSpeed : 0f;
        targetAngularVelocity = currentAngularVelocity;
    }
}