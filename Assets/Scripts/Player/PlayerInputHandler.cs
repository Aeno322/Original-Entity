using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Player
{
    /// <summary>
    /// Single entry point for every gameplay input used by the player controller.
    /// Other components never read devices directly, which keeps rebinding, gamepad
    /// support and future UI/pause handling in one place.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class PlayerInputHandler : MonoBehaviour
    {
        private const string MoveActionName = "Move";
        private const string LookActionName = "Look";
        private const string JumpActionName = "Jump";
        private const string SprintActionName = "Sprint";
        private const string CrouchActionName = "Crouch";

        [Header("Input Actions")]
        [Tooltip("Action asset that contains the Player action map. Assign PlayerControls.inputactions.")]
        [SerializeField] private InputActionAsset inputActions;

        [Tooltip("Name of the action map inside the action asset.")]
        [SerializeField] private string actionMapName = "Player";

        private InputActionMap _actionMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;

        private bool _jumpPressed;
        private bool _crouchPressed;
        private bool _inputEnabled = true;
        private bool _lookIsPointer = true;

        /// <summary>Normalized 2D movement input (x = strafe, y = forward).</summary>
        public Vector2 MoveInput { get; private set; }

        /// <summary>Raw look input. Mouse deltas are pixels, gamepad values are stick axes.</summary>
        public Vector2 LookInput { get; private set; }

        /// <summary>True while the sprint binding is held.</summary>
        public bool SprintHeld { get; private set; }

        /// <summary>True while the crouch binding is held.</summary>
        public bool CrouchHeld { get; private set; }

        /// <summary>True when the current look value comes from a mouse/pointer device.</summary>
        public bool LookIsPointer => _lookIsPointer;

        /// <summary>False while input is intentionally blocked (pause, cutscene, etc.).</summary>
        public bool InputEnabled => _inputEnabled && _actionMap != null;

        /// <summary>True once every action has been resolved correctly.</summary>
        public bool IsInitialized => _actionMap != null && _moveAction != null && _lookAction != null
                                     && _jumpAction != null && _sprintAction != null && _crouchAction != null;

        private void Awake()
        {
            ResolveActions();
        }

        private void OnEnable()
        {
            if (_actionMap == null)
                ResolveActions();

            _actionMap?.Enable();
        }

        private void OnDisable()
        {
            _actionMap?.Disable();
            ResetState();
        }

        private void OnDestroy()
        {
            UnsubscribeEvents();
        }

        private void Update()
        {
            if (!InputEnabled)
            {
                ResetPerFrameState();
                return;
            }

            MoveInput = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
            LookInput = _lookAction.ReadValue<Vector2>();
            SprintHeld = _sprintAction.IsPressed();
            CrouchHeld = _crouchAction.IsPressed();

            // A mouse produces pixel deltas, a stick produces a held axis. PlayerCamera
            // needs to know which model to use so sensitivity and dead zones stay correct.
            InputControl activeLookControl = _lookAction.activeControl;
            _lookIsPointer = activeLookControl == null || activeLookControl.device is Pointer;
        }

        /// <summary>Consumes a jump press exactly once.</summary>
        public bool ConsumeJumpPressed()
        {
            if (!_jumpPressed)
                return false;

            _jumpPressed = false;
            return true;
        }

        /// <summary>Consumes a crouch press exactly once (used by toggle-crouch mode).</summary>
        public bool ConsumeCrouchPressed()
        {
            if (!_crouchPressed)
                return false;

            _crouchPressed = false;
            return true;
        }

        /// <summary>Enables or blocks all player input and clears held state.</summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled)
                ResetState();
        }

        private void ResolveActions()
        {
            UnsubscribeEvents();
            ResetState();
            _actionMap = null;

            if (inputActions == null)
            {
                Debug.LogError("[PlayerInputHandler] Input Actions asset is not assigned.", this);
                return;
            }

            _actionMap = inputActions.FindActionMap(actionMapName, throwIfNotFound: false);
            if (_actionMap == null)
            {
                Debug.LogError($"[PlayerInputHandler] Action map '{actionMapName}' was not found.", this);
                return;
            }

            _moveAction = _actionMap.FindAction(MoveActionName, throwIfNotFound: false);
            _lookAction = _actionMap.FindAction(LookActionName, throwIfNotFound: false);
            _jumpAction = _actionMap.FindAction(JumpActionName, throwIfNotFound: false);
            _sprintAction = _actionMap.FindAction(SprintActionName, throwIfNotFound: false);
            _crouchAction = _actionMap.FindAction(CrouchActionName, throwIfNotFound: false);

            if (!IsInitialized)
            {
                Debug.LogError("[PlayerInputHandler] One or more player actions are missing from the action map.", this);
                return;
            }

            _jumpAction.started += OnJumpStarted;
            _crouchAction.started += OnCrouchStarted;
        }

        private void UnsubscribeEvents()
        {
            if (_jumpAction != null)
                _jumpAction.started -= OnJumpStarted;

            if (_crouchAction != null)
                _crouchAction.started -= OnCrouchStarted;
        }

        private void OnJumpStarted(InputAction.CallbackContext context)
        {
            if (_inputEnabled)
                _jumpPressed = true;
        }

        private void OnCrouchStarted(InputAction.CallbackContext context)
        {
            if (_inputEnabled)
                _crouchPressed = true;
        }

        private void ResetPerFrameState()
        {
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            SprintHeld = false;
            CrouchHeld = false;
            _lookIsPointer = true;
        }

        private void ResetState()
        {
            ResetPerFrameState();
            _jumpPressed = false;
            _crouchPressed = false;
        }
    }
}
