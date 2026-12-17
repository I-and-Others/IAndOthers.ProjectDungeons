using UnityEngine;
using Unity.Cinemachine;
using System.Collections.Generic;
using UnityEngine.InputSystem;

public class CameraController : MonoBehaviour
{
    public static CameraController Instance { get; private set; }

    [Header("Camera Settings")]
    [SerializeField] private CinemachineCamera virtualCamera;
    [SerializeField] private float cameraDistance = 11f;
    [SerializeField] private float cameraAngle = 37f;
    [SerializeField] private float cameraYaw = 18f;
    [SerializeField] private float smoothTime = 0.35f;

    [Header("Movement Settings")]
    [SerializeField] private float moveSpeed = 18f;
    [SerializeField] private float followSpeed = 6f;
    [SerializeField] private float orbitSpeed = 65f;

    private Vector2 moveInput;
    private Transform cameraTarget;
    private Vector3 baseTargetPosition;
    private Vector3 shakeOffset;
    private bool isFollowingCharacter = true;
    private CinemachinePositionComposer positionComposer;
    private bool isShaking;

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

        if (virtualCamera != null)
            ConfigureVirtualCamera();
    }

    private void ConfigureVirtualCamera()
    {
        positionComposer = virtualCamera.GetComponent<CinemachinePositionComposer>();
        if (positionComposer != null)
        {
            cameraDistance = Mathf.Clamp(cameraDistance, 6.5f, 18f);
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

    private void HandleZoomAndOrbit()
    {
        if (positionComposer != null && Mouse.current != null)
        {
            float scroll = Mouse.current.scroll.ReadValue().y;
            if (Mathf.Abs(scroll) > 0.01f)
            {
                cameraDistance = Mathf.Clamp(cameraDistance - Mathf.Sign(scroll) * 1.15f, 6.5f, 18f);
                positionComposer.CameraDistance = cameraDistance;
            }
        }

        if (virtualCamera != null && Keyboard.current != null)
        {
            float yawDelta = 0f;
            if (Keyboard.current.qKey.isPressed) yawDelta -= 1f;
            if (Keyboard.current.eKey.isPressed) yawDelta += 1f;
            if (Mathf.Abs(yawDelta) > 0.01f)
            {
                cameraYaw = (cameraYaw + yawDelta * orbitSpeed * Time.unscaledDeltaTime) % 360f;
                virtualCamera.transform.rotation = Quaternion.Euler(cameraAngle, cameraYaw, 0f);
            }
        }
    }

    private void UpdateCameraPosition()
    {
        if (cameraTarget == null) return;

        if (isFollowingCharacter && GameManager.Instance != null && GameManager.Instance.GetActiveCharacter() != null)
        {
            Vector3 desired = GameManager.Instance.GetActiveCharacter().transform.position;
            baseTargetPosition = Vector3.Lerp(baseTargetPosition, desired, Time.deltaTime * followSpeed);
        }
        else
        {
            Quaternion yawRot = Quaternion.Euler(0f, cameraYaw, 0f);
            Vector3 moveDir = yawRot * new Vector3(moveInput.x, 0f, moveInput.y);
            baseTargetPosition += moveDir * (moveSpeed * Time.deltaTime);
            // Keep camera within arena bounds
            baseTargetPosition.x = Mathf.Clamp(baseTargetPosition.x, -22f, 22f);
            baseTargetPosition.z = Mathf.Clamp(baseTargetPosition.z, -22f, 22f);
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
