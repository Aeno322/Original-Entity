using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Player
{
    /// <summary>
    /// Look controller. Owns yaw/pitch rotation of the CameraPivot only; the
    /// player's body never rotates with the camera. Bodycam effects are added by
    /// BodycamController on the child camera, so only one system moves the view.
    /// </summary>
    [DefaultExecutionOrder(-60)]
    [DisallowMultipleComponent]
    public sealed class PlayerCamera : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Transform cameraPivot;

        [Header("Mouse")]
        [Tooltip("Degrees of rotation per pixel of mouse movement.")]
        [SerializeField, Min(0.001f)] private float mouseSensitivity = 0.1f;
        [SerializeField] private bool invertVerticalAxis;

        [Header("Joystick")]
        [Tooltip("Degrees per second at full stick deflection.")]
        [SerializeField, Min(0.1f)] private float joystickSensitivity = 160f;
        [SerializeField, Range(0f, 0.95f)] private float joystickDeadZone = 0.15f;
        [Tooltip("Input magnitude response. X = raw 0..1, Y = output 0..1.")]
        [SerializeField] private AnimationCurve joystickResponse = AnimationCurve.EaseInOut(0f, 0f, 1f, 1f);
        [SerializeField, Min(0f)] private float joystickSmoothing = 0.045f;

        [Header("Pitch Limits")]
        [SerializeField] private float minPitch = -85f;
        [SerializeField] private float maxPitch = 85f;

        [Header("Cursor")]
        [SerializeField] private bool lockCursorOnStart = true;
        [SerializeField] private bool allowEscapeToUnlock = true;
        [SerializeField] private bool clickToRelock = true;

        private float _yaw;
        private float _pitch;
        private Vector2 _smoothedStick;
        private Vector2 _stickVelocity;
        private bool _cursorLocked;

        /// <summary>Current yaw in degrees.</summary>
        public float Yaw => _yaw;

        /// <summary>Current pitch in degrees.</summary>
        public float Pitch => _pitch;

        /// <summary>Signed yaw change applied this frame (degrees).</summary>
        public float YawDelta { get; private set; }

        /// <summary>Signed pitch change applied this frame (degrees).</summary>
        public float PitchDelta { get; private set; }

        /// <summary>Angular look delta applied this frame, in degrees.</summary>
        public Vector2 LastLookDelta { get; private set; }

        private void Awake()
        {
            ResolveReferences();

            if (cameraPivot != null)
            {
                Vector3 euler = cameraPivot.localEulerAngles;
                _pitch = NormalizeAngle(euler.x);
                _yaw = euler.y;
            }

            if (lockCursorOnStart)
                SetCursorLocked(true);
        }

        private void OnEnable()
        {
            if (lockCursorOnStart)
                SetCursorLocked(true);
        }

        private void OnDisable()
        {
            SetCursorLocked(false);
        }

        private void LateUpdate()
        {
            HandleCursorShortcuts();

            if (input == null || !input.InputEnabled || (lockCursorOnStart && !_cursorLocked))
            {
                YawDelta = 0f;
                PitchDelta = 0f;
                LastLookDelta = Vector2.zero;
                return;
            }

            Vector2 rawLook = input.LookInput;
            Vector2 angularDelta;

            if (input.LookIsPointer)
            {
                // Mouse input is already a per-frame pixel delta; apply it directly
                // so aiming remains one-to-one responsive.
                _smoothedStick = Vector2.zero;
                _stickVelocity = Vector2.zero;
                angularDelta = rawLook * mouseSensitivity;
            }
            else
            {
                Vector2 stick = ApplyJoystickResponse(rawLook);
                _smoothedStick = Vector2.SmoothDamp(
                    _smoothedStick, stick, ref _stickVelocity, joystickSmoothing,
                    Mathf.Infinity, Time.deltaTime);
                angularDelta = _smoothedStick * (joystickSensitivity * Time.deltaTime);
            }

            if (invertVerticalAxis)
                angularDelta.y = -angularDelta.y;

            float yawDelta = angularDelta.x;
            float pitchDelta = -angularDelta.y;

            _yaw = NormalizeAngle(_yaw + yawDelta);
            _pitch = Mathf.Clamp(_pitch + pitchDelta, minPitch, maxPitch);

            if (cameraPivot != null)
                cameraPivot.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);

            YawDelta = yawDelta;
            PitchDelta = pitchDelta;
            LastLookDelta = angularDelta;
        }

        /// <summary>Re-locks the cursor (useful for a future pause menu).</summary>
        public void LockCursor()
        {
            SetCursorLocked(true);
        }

        /// <summary>Unlocks the cursor (useful for a future pause menu).</summary>
        public void UnlockCursor()
        {
            SetCursorLocked(false);
        }

        private Vector2 ApplyJoystickResponse(Vector2 raw)
        {
            float magnitude = raw.magnitude;
            if (magnitude <= joystickDeadZone || magnitude <= 0.0001f)
                return Vector2.zero;

            float normalized = Mathf.InverseLerp(joystickDeadZone, 1f, Mathf.Min(magnitude, 1f));
            float response = joystickResponse != null
                ? joystickResponse.Evaluate(normalized)
                : normalized;

            return raw / magnitude * Mathf.Clamp01(response);
        }

        private void HandleCursorShortcuts()
        {
            if (!lockCursorOnStart)
                return;

            // While a modal interface owns the cursor (computer, inventory, etc.)
            // click-to-relock must not steal the pointer from the UI.
            if (input != null && (input.HasControlLock("UI") || input.HasControlLock("Paused")))
                return;

            if (allowEscapeToUnlock && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
                SetCursorLocked(false);

            if (!_cursorLocked && clickToRelock && Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame)
                SetCursorLocked(true);
        }

        private void SetCursorLocked(bool locked)
        {
            _cursorLocked = locked;
            Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !locked;
        }

        private void ResolveReferences()
        {
            if (input == null)
                input = GetComponentInParent<PlayerInputHandler>();
            if (cameraPivot == null)
                cameraPivot = transform;
        }

        private static float NormalizeAngle(float angle)
        {
            angle %= 360f;
            if (angle > 180f)
                angle -= 360f;
            else if (angle < -180f)
                angle += 360f;
            return angle;
        }

        private void OnValidate()
        {
            mouseSensitivity = Mathf.Max(0.001f, mouseSensitivity);
            joystickSensitivity = Mathf.Max(0.1f, joystickSensitivity);
            joystickDeadZone = Mathf.Clamp(joystickDeadZone, 0f, 0.95f);
            joystickSmoothing = Mathf.Max(0f, joystickSmoothing);
            if (minPitch > maxPitch)
                minPitch = maxPitch;
        }
    }
}
