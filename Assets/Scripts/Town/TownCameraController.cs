using ProjectDungeons.RPG;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;

namespace ProjectDungeons.Town
{
    /// <summary>
    /// Smooth cinematic orbit camera for the Town Sanctuary & Main Menu diorama.
    /// Gently turntables on the Main Menu and supports Q/E, right/middle drag yaw+pitch,
    /// and scroll zoom inside the Sanctuary Hub.
    /// </summary>
    public class TownCameraController : MonoBehaviour
    {
        [SerializeField] private Vector3 focusPoint = new Vector3(0.4f, 0.7f, 0.6f);
        [SerializeField] private float distance = 21f;
        [SerializeField] private float minDistance = 11f;
        [SerializeField] private float maxDistance = 32f;
        [SerializeField] private float yaw = -24f;
        [SerializeField] private float pitch = 32f;
        [SerializeField] private float minPitch = 18f;
        [SerializeField] private float maxPitch = 56f;
        [SerializeField] private float menuAutoOrbitSpeed = 4.2f;
        [SerializeField] private float smoothSpeed = 8f;

        private float targetYaw;
        private float targetPitch;
        private float targetDistance;
        private bool isDragging;
        private float lastUserInputTime = -10f;

        private void Awake()
        {
            targetYaw = yaw;
            targetPitch = pitch;
            targetDistance = distance;
            ApplyTransform();
        }

        private void Update()
        {
            float dt = Time.unscaledDeltaTime;
            bool inMenu = GameState.HasInstance && GameState.Instance.showMainMenu;
            bool pointerOverUi = EventSystem.current != null && EventSystem.current.IsPointerOverGameObject();

            if (Mouse.current != null)
            {
                if (!pointerOverUi)
                {
                    float scroll = Mouse.current.scroll.ReadValue().y;
                    if (Mathf.Abs(scroll) > 0.01f)
                    {
                        targetDistance = Mathf.Clamp(targetDistance - Mathf.Sign(scroll) * 1.4f, minDistance, maxDistance);
                        lastUserInputTime = Time.unscaledTime;
                    }
                }

                bool down = Mouse.current.rightButton.wasPressedThisFrame || Mouse.current.middleButton.wasPressedThisFrame;
                bool held = Mouse.current.rightButton.isPressed || Mouse.current.middleButton.isPressed;
                if (down && !pointerOverUi) isDragging = true;
                if (!held) isDragging = false;

                if (isDragging)
                {
                    Vector2 delta = Mouse.current.delta.ReadValue();
                    if (delta.sqrMagnitude > 0.01f)
                    {
                        targetYaw += delta.x * 0.28f;
                        targetPitch = Mathf.Clamp(targetPitch - delta.y * 0.20f, minPitch, maxPitch);
                        lastUserInputTime = Time.unscaledTime;
                    }
                }
            }

            if (Keyboard.current != null)
            {
                float dir = 0f;
                if (Keyboard.current.qKey.isPressed || Keyboard.current.aKey.isPressed) dir -= 1f;
                if (Keyboard.current.eKey.isPressed || Keyboard.current.dKey.isPressed) dir += 1f;
                if (Mathf.Abs(dir) > 0.01f)
                {
                    targetYaw += dir * 65f * dt;
                    lastUserInputTime = Time.unscaledTime;
                }
            }

            // Gentle living turntable on Main Menu (or after idle in Sanctuary)
            if (inMenu && !isDragging && (Time.unscaledTime - lastUserInputTime > 3f))
                targetYaw += menuAutoOrbitSpeed * dt;

            float t = 1f - Mathf.Exp(-smoothSpeed * dt);
            yaw = Mathf.Lerp(yaw, targetYaw, t);
            pitch = Mathf.Lerp(pitch, targetPitch, t);
            distance = Mathf.Lerp(distance, targetDistance, t);
            ApplyTransform();
        }

        private void ApplyTransform()
        {
            Quaternion rot = Quaternion.Euler(pitch, yaw, 0f);
            Vector3 offset = rot * new Vector3(0f, 0f, -distance);
            transform.position = focusPoint + offset;
            transform.rotation = rot;
        }
    }
}
