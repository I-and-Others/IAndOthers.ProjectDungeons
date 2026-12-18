using UnityEngine;
using Unity.Cinemachine;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Camera Settings")]
    [SerializeField] private CinemachineCamera virtualCamera;
    [SerializeField] private float cameraDistance = 15f;
    [SerializeField] private float minDistance = 6.5f;
    [SerializeField] private float maxDistance = 38f;
    [SerializeField] private float cameraAngle = 40f;
    [SerializeField] private float minAngle = 24f;
    [SerializeField] private float maxAngle = 64f;
    [SerializeField] private float cameraYaw = 22f;
    [SerializeField] private float smoothTime = 0.25f;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 20f;
    [SerializeField] private float followSpeed = 6f;
    [SerializeField] private float orbitSpeed = 82f;
    [SerializeField] private float dragYawSensitivity = 0.28f;
    [SerializeField] private float dragPitchSensitivity = 0.20f;
    [SerializeField] private float orbitSmoothSpeed = 12f;

    private Vector2 moveInput;
    private Transform cameraTarget;
    private Vector3 baseTargetPosition;
    private Vector3 shakeOffset;
    private bool isFollowingCharacter = true;
    private CinemachinePositionComposer positionComposer;
    private bool isShaking;

    private float targetDistance;
    private float targetYaw;
    private float targetAngle;
    private bool isDraggingOrbit;
    private bool isPanDragging;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
            return;
        }

        targetDistance = Mathf.Clamp(cameraDistance, minDistance, maxDistance);
        targetYaw = cameraYaw;
        targetAngle = Mathf.Clamp(cameraAngle, minAngle, maxAngle);

        if (virtualCamera != null)
            ConfigureVirtualCamera();
    }

    private void ConfigureVirtualCamera()
    {
        positionComposer = virtualCamera.GetComponent<CinemachinePositionComposer>();
        if (positionComposer != null)
        {
            cameraDistance = Mathf.Clamp(cameraDistance, minDistance, maxDistance);
            targetDistance = cameraDistance;
            positionComposer.CameraDistance = cameraDistance;
            positionComposer.Damping = new Vector3(smoothTime, smoothTime, smoothTime);
        }

        virtualCamera.transform.rotation = Quaternion.Euler(cameraAngle, cameraYaw, 0f);

        if (cameraTarget == null)
        {
            var targetObj = new GameObject("CameraTarget");
            cameraTarget = targetObj.transform;
            baseTargetPosition = Vector3.zero;
            virtualCamera.Follow = cameraTarget;
        }
    }

    private void Update()
    {
        HandleZoomAndOrbit();
        UpdateCameraPosition();
    }

    /// <summary>Public smooth yaw orbit helper for HUD rotate buttons.</summary>
    public void OrbitBy(float degrees)
    {
        targetYaw += degrees;
    }

    /// <summary>Resets camera tilt/yaw to the default 3/4 tactical framing.</summary>
    public void ResetOrbit()
    {
        targetYaw = 22f;
        targetAngle = 40f;
        targetDistance = 15f;
    }

    private void HandleZoomAndOrbit()
    {
        float dt = Time.unscaledDeltaTime;
        bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

        // Scroll wheel zoom
        if (Mouse.current != null && !pointerOverUi)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                float step = Mathf.Lerp(1.1f, 2.8f, Mathf.InverseLerp(minDistance, maxDistance, targetDistance));
                targetDistance = Mathf.Clamp(targetDistance - Mathf.Sign(scroll) * step, minDistance, maxDistance);
            }
        }

        // Right-mouse drag OR Middle-mouse drag -> smooth 360° Yaw + Pitch orbit
        if (Mouse.current != null)
        {
            bool rightHeld = Mouse.current.rightButton.isPressed;
            bool middleHeld = Mouse.current.middleButton.isPressed;
            bool rightDown = Mouse.current.rightButton.wasPressedThisFrame;
            bool middleDown = Mouse.current.middleButton.wasPressedThisFrame;

            if ((rightDown || middleDown) && !pointerOverUi)
                isDraggingOrbit = true;
            if (!rightHeld && !middleHeld)
                isDraggingOrbit = false;

            if (isDraggingOrbit)
            {
                Vector2 delta = Mouse.current.delta.ReadValue();
                if (delta.sqrMagnitude > 0.01f)
                {
                    targetYaw += delta.x * dragYawSensitivity;
                    targetAngle = Mathf.Clamp(targetAngle - delta.y * dragPitchSensitivity, minAngle, maxAngle);
                }
            }

            // Shift + Left drag pan option stays inactive so normal click isn't intercepted
            isPanDragging = false;
        }

        // Q/E keyboard orbit + R reset
        if (Keyboard.current != null)
        {
            float yawDelta = 0f;
            if (Keyboard.current.qKey.isPressed) yawDelta -= 1f;
            if (Keyboard.current.eKey.isPressed) yawDelta += 1f;
            if (Mathf.Abs(yawDelta) > 0.01f)
                targetYaw += yawDelta * orbitSpeed * dt;

            if (Keyboard.current.rKey.wasPressedThisFrame)
                ResetOrbit();
        }

        // Smooth damping
        float lerpT = 1f - Mathf.Exp(-orbitSmoothSpeed * dt);
        cameraYaw = Mathf.Lerp(cameraYaw, targetYaw, lerpT);
        cameraAngle = Mathf.Lerp(cameraAngle, targetAngle, lerpT);
        cameraDistance = Mathf.Lerp(cameraDistance, targetDistance, lerpT);

        if (virtualCamera != null)
            virtualCamera.transform.rotation = Quaternion.Euler(cameraAngle, cameraYaw, 0f);
        if (positionComposer != null)
            positionComposer.CameraDistance = cameraDistance;
    }

    private void UpdateCameraPosition()
    {
        if (cameraTarget == null) return;

        // Read direct keyboard WASD / Arrows fallback so panning always responds smoothly
        Vector2 activeMove = moveInput;
        if (Keyboard.current != null && activeMove.sqrMagnitude < 0.01f)
        {
            float x = 0f, y = 0f;
            if (Keyboard.current.aKey.isPressed || Keyboard.current.leftArrowKey.isPressed) x -= 1f;
            if (Keyboard.current.dKey.isPressed || Keyboard.current.rightArrowKey.isPressed) x += 1f;
            if (Keyboard.current.sKey.isPressed || Keyboard.current.downArrowKey.isPressed) y -= 1f;
            if (Keyboard.current.wKey.isPressed || Keyboard.current.upArrowKey.isPressed) y += 1f;
            if (x != 0f || y != 0f)
            {
                activeMove = new Vector2(x, y).normalized;
                isFollowingCharacter = false;
            }
        }

        if (isFollowingCharacter && GameManager.Instance != null && GameManager.Instance.GetActiveCharacter() != null)
        {
            Vector3 desired = GameManager.Instance.GetActiveCharacter().transform.position;
            baseTargetPosition = Vector3.Lerp(baseTargetPosition, desired, Time.deltaTime * followSpeed);
        }
        else if (!isPanDragging)
        {
            Quaternion yawRot = Quaternion.Euler(0f, cameraYaw, 0f);
            Vector3 moveDir = yawRot * new Vector3(activeMove.x, 0f, activeMove.y);
            float panScale = Mathf.Lerp(0.85f, 1.8f, Mathf.InverseLerp(minDistance, maxDistance, cameraDistance));
            baseTargetPosition += moveDir * (moveSpeed * panScale * Time.unscaledDeltaTime);

            float bound = 28f;
            var wg = Object.FindAnyObjectByType<WorldGenerator>();
            if (wg != null) bound = Mathf.Max(20f, wg.mapRadius * wg.hexSize * 1.75f);
            baseTargetPosition.x = Mathf.Clamp(baseTargetPosition.x, -bound, bound);
            baseTargetPosition.z = Mathf.Clamp(baseTargetPosition.z, -bound, bound);
        }

        cameraTarget.position = baseTargetPosition + shakeOffset;
    }

    public void OnMove(InputValue value)
    {
        moveInput = value.Get<Vector2>();
        if (moveInput != Vector2.zero)
            isFollowingCharacter = false;
    }

    public void OnCharacterMoved(Character character)
    {
        if (GameManager.Instance != null && character == GameManager.Instance.GetActiveCharacter() && moveInput == Vector2.zero)
            isFollowingCharacter = true;
    }

    /// <summary>Additive tactical camera shake (hits, crits, explosions) that coexists with follow.</summary>
    public void Shake(float intensity, float duration = 0.22f)
    {
        if (!Application.isPlaying) return;
        if (isShaking) StopCoroutine(nameof(ShakeRoutine));
        StartCoroutine(ShakeRoutine(intensity, duration));
    }

    private bool isHitstopActive;

    /// <summary>Brief tactical hitstop freeze-frame on crits, kills, and armor breaks.</summary>
    public void TriggerHitstop(float duration = 0.045f)
    {
        if (!Application.isPlaying || isHitstopActive) return;
        StartCoroutine(HitstopRoutine(Mathf.Clamp(duration, 0.02f, 0.08f)));
    }

    private System.Collections.IEnumerator HitstopRoutine(float duration)
    {
        isHitstopActive = true;
        float prevScale = Time.timeScale;
        Time.timeScale = 0.08f;
        yield return new WaitForSecondsRealtime(duration);
        Time.timeScale = prevScale > 0.1f ? prevScale : 1f;
        isHitstopActive = false;
    }

    private System.Collections.IEnumerator ShakeRoutine(float intensity, float duration)
    {
        isShaking = true;
        float elapsed = 0f;

        while (elapsed < duration)
        {
            elapsed += Time.unscaledDeltaTime;
            float decay = 1f - Mathf.Clamp01(elapsed / duration);
            float eased = decay * decay;
            Vector2 offset = Random.insideUnitCircle * (intensity * eased);
            shakeOffset = new Vector3(offset.x, offset.y * 0.35f, offset.y);
            yield return null;
        }

        shakeOffset = Vector3.zero;
        isShaking = false;
    }

    private void OnCharactersSpawned(List<Character> characters)
    {
        if (characters != null && characters.Count > 0)
            FocusOnCharacter(characters[0].transform);
    }

    private void OnTurnStart()
    {
        if (GameManager.Instance == null) return;
        Character activeCharacter = GameManager.Instance.GetActiveCharacter();
        if (activeCharacter != null)
            FocusOnCharacter(activeCharacter.transform);
    }

    public void FocusOnCharacter(Transform character)
    {
        if (character == null || cameraTarget == null) return;
        isFollowingCharacter = true;
        baseTargetPosition = character.position;
        cameraTarget.position = baseTargetPosition + shakeOffset;
    }

    private void Start()
    {
        if (WorldSettingManager.Instance != null)
            WorldSettingManager.Instance.onCharactersSpawned.AddListener(OnCharactersSpawned);

        if (GameManager.Instance != null)
            GameManager.Instance.onTurnStart.AddListener(OnTurnStart);
    }

    private void OnDestroy()
    {
        if (WorldSettingManager.Instance != null)
            WorldSettingManager.Instance.onCharactersSpawned.RemoveListener(OnCharactersSpawned);

        if (GameManager.Instance != null)
            GameManager.Instance.onTurnStart.RemoveListener(OnTurnStart);
    }
}
