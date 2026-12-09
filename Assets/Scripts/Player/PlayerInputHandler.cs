using System.Collections.Generic;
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
        private const string InteractActionName = "Interact";
        private const string DropActionName = "Drop";
        private const string InventoryActionName = "Inventory";
        private const string UseActionName = "Use";
        private const string ReloadActionName = "Reload";
        private const string PauseActionName = "Pause";
        private const string ZoomActionName = "Zoom";
        private const string EquipNextActionName = "EquipNext";
        private const string AltInteractActionName = "AltInteract";

        [Header("Input Actions")]
        [Tooltip("Action asset that contains the Player action map. Assign PlayerControls.inputactions.")]
        [SerializeField] private InputActionAsset inputActions;

        [Tooltip("Name of the action map inside the action asset.")]
        [SerializeField] private string actionMapName = "Player";

        private readonly HashSet<string> _controlLocks = new HashSet<string>();

        private InputActionMap _actionMap;
        private InputAction _moveAction;
        private InputAction _lookAction;
        private InputAction _jumpAction;
        private InputAction _sprintAction;
        private InputAction _crouchAction;
        private InputAction _interactAction;
        private InputAction _dropAction;
        private InputAction _inventoryAction;
        private InputAction _useAction;
        private InputAction _reloadAction;
        private InputAction _pauseAction;
        private InputAction _zoomAction;
        private InputAction _equipNextAction;
        private InputAction _altInteractAction;

        private bool _jumpPressed;
        private bool _crouchPressed;
        private bool _interactPressed;
        private bool _dropPressed;
        private bool _inventoryPressed;
        private bool _usePressed;
        private bool _reloadPressed;
        private bool _pausePressed;
        private bool _equipNextPressed;
        private bool _altInteractPressed;
        private int _equipSlotPressed;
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

        /// <summary>Raw scroll/zoom axis, consumed every frame.</summary>
        public float ZoomInput { get; private set; }

        /// <summary>True when the current look value comes from a mouse/pointer device.</summary>
        public bool LookIsPointer => _lookIsPointer;

        /// <summary>False while input is intentionally blocked (pause, cutscene, UI, etc.).</summary>
        public bool InputEnabled => _inputEnabled && _controlLocks.Count == 0 && _actionMap != null;

        /// <summary>True once every core action has been resolved correctly.</summary>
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
            if (_lookAction == null)
                return;

            // Look and zoom are still sampled while movement is locked so modal
            // systems (examination, terminals) can consume them without reading devices.
            LookInput = _lookAction.ReadValue<Vector2>();
            InputControl activeLookControl = _lookAction.activeControl;
            _lookIsPointer = activeLookControl == null || activeLookControl.device is Pointer;

            if (_zoomAction != null)
                ZoomInput = _zoomAction.ReadValue<float>();

            if (!InputEnabled)
            {
                MoveInput = Vector2.zero;
                SprintHeld = false;
                CrouchHeld = false;
                return;
            }

            MoveInput = Vector2.ClampMagnitude(_moveAction.ReadValue<Vector2>(), 1f);
            SprintHeld = _sprintAction.IsPressed();
            CrouchHeld = _crouchAction.IsPressed();
        }

        public bool ConsumeJumpPressed() => Consume(ref _jumpPressed);
        public bool ConsumeCrouchPressed() => Consume(ref _crouchPressed);
        public bool ConsumeInteractPressed() => Consume(ref _interactPressed);
        public bool ConsumeDropPressed() => Consume(ref _dropPressed);
        public bool ConsumeInventoryPressed() => Consume(ref _inventoryPressed);
        public bool ConsumeUsePressed() => Consume(ref _usePressed);
        public bool ConsumeReloadPressed() => Consume(ref _reloadPressed);
        public bool ConsumePausePressed() => Consume(ref _pausePressed);
        public bool ConsumeEquipNextPressed() => Consume(ref _equipNextPressed);
        public bool ConsumeAltInteractPressed() => Consume(ref _altInteractPressed);

        /// <summary>Returns the pressed equip slot (1..4) or 0.</summary>
        public int ConsumeEquipSlotPressed()
        {
            int slot = _equipSlotPressed;
            _equipSlotPressed = 0;
            return slot;
        }

        private static bool Consume(ref bool flag)
        {
            if (!flag)
                return false;
            flag = false;
            return true;
        }

        /// <summary>Enables or blocks all player input and clears held state.</summary>
        public void SetInputEnabled(bool enabled)
        {
            _inputEnabled = enabled;
            if (!enabled)
                ResetState();
        }

        /// <summary>
        /// Adds or removes a named control lock. Multiple systems (UI, examination,
        /// hiding) can block movement independently without overwriting each other.
        /// </summary>
        public void SetControlLock(string key, bool locked)
        {
            if (string.IsNullOrEmpty(key))
                return;

            if (locked)
                _controlLocks.Add(key);
            else
                _controlLocks.Remove(key);

            if (_controlLocks.Count > 0)
                ResetState();
        }

        public bool HasControlLock(string key) => !string.IsNullOrEmpty(key) && _controlLocks.Contains(key);

        public void ClearControlLocks()
        {
            _controlLocks.Clear();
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

            _moveAction = Find(MoveActionName);
            _lookAction = Find(LookActionName);
            _jumpAction = Find(JumpActionName);
            _sprintAction = Find(SprintActionName);
            _crouchAction = Find(CrouchActionName);
            _interactAction = Find(InteractActionName);
            _dropAction = Find(DropActionName);
            _inventoryAction = Find(InventoryActionName);
            _useAction = Find(UseActionName);
            _reloadAction = Find(ReloadActionName);
            _pauseAction = Find(PauseActionName);
            _zoomAction = Find(ZoomActionName);
            _equipNextAction = Find(EquipNextActionName);
            _altInteractAction = Find(AltInteractActionName);

            if (!IsInitialized)
            {
                Debug.LogError("[PlayerInputHandler] One or more player actions are missing from the action map.", this);
                return;
            }

            _jumpAction.started += OnJumpStarted;
            _crouchAction.started += OnCrouchStarted;
            if (_interactAction != null) _interactAction.started += OnInteract;
            if (_dropAction != null) _dropAction.started += OnDrop;
            if (_inventoryAction != null) _inventoryAction.started += OnInventory;
            if (_useAction != null) _useAction.started += OnUse;
            if (_reloadAction != null) _reloadAction.started += OnReload;
            if (_pauseAction != null) _pauseAction.started += OnPause;
            if (_equipNextAction != null) _equipNextAction.started += OnEquipNext;
            if (_altInteractAction != null) _altInteractAction.started += OnAltInteract;

            for (int i = 1; i <= 4; i++)
            {
                InputAction slot = Find("EquipSlot" + i);
                if (slot != null)
                    slot.started += OnEquipSlot;
            }
        }

        private InputAction Find(string name) => _actionMap.FindAction(name, throwIfNotFound: false);

        private void UnsubscribeEvents()
        {
            if (_jumpAction != null)
                _jumpAction.started -= OnJumpStarted;
            if (_crouchAction != null)
                _crouchAction.started -= OnCrouchStarted;
            if (_interactAction != null)
                _interactAction.started -= OnInteract;
            if (_dropAction != null)
                _dropAction.started -= OnDrop;
            if (_inventoryAction != null)
                _inventoryAction.started -= OnInventory;
            if (_useAction != null)
                _useAction.started -= OnUse;
            if (_reloadAction != null)
                _reloadAction.started -= OnReload;
            if (_pauseAction != null)
                _pauseAction.started -= OnPause;
            if (_equipNextAction != null)
                _equipNextAction.started -= OnEquipNext;
            if (_altInteractAction != null)
                _altInteractAction.started -= OnAltInteract;

            // Slot bindings are subscribed once per resolve only, and the map is
            // rebuilt on resolve; clearing the map below releases them.
            for (int i = 1; i <= 4; i++)
            {
                InputAction slot = _actionMap != null ? _actionMap.FindAction("EquipSlot" + i, false) : null;
                if (slot != null)
                    slot.started -= OnEquipSlot;
            }
        }

        private void OnEquipSlot(InputAction.CallbackContext context)
        {
            if (!InputEnabled)
                return;

            string name = context.action.name;
            if (name.Length == "EquipSlot".Length + 1 &&
                int.TryParse(name.Substring("EquipSlot".Length), out int slot))
                _equipSlotPressed = slot;
        }

        private void OnJumpStarted(InputAction.CallbackContext context) { if (InputEnabled) _jumpPressed = true; }
        private void OnCrouchStarted(InputAction.CallbackContext context) { if (InputEnabled) _crouchPressed = true; }
        private void OnInteract(InputAction.CallbackContext context) { if (InputEnabled) _interactPressed = true; }
        private void OnDrop(InputAction.CallbackContext context) { if (InputEnabled) _dropPressed = true; }
        private void OnInventory(InputAction.CallbackContext context) { if (InputEnabled) _inventoryPressed = true; }
        private void OnUse(InputAction.CallbackContext context) { if (InputEnabled) _usePressed = true; }
        private void OnReload(InputAction.CallbackContext context) { if (InputEnabled) _reloadPressed = true; }
        private void OnPause(InputAction.CallbackContext context) { if (InputEnabled) _pausePressed = true; }
        private void OnEquipNext(InputAction.CallbackContext context) { if (InputEnabled) _equipNextPressed = true; }
        private void OnAltInteract(InputAction.CallbackContext context) { if (InputEnabled) _altInteractPressed = true; }

        private void ResetPerFrameState()
        {
            MoveInput = Vector2.zero;
            LookInput = Vector2.zero;
            SprintHeld = false;
            CrouchHeld = false;
            ZoomInput = 0f;
            _lookIsPointer = true;
        }

        private void ResetState()
        {
            ResetPerFrameState();
            _jumpPressed = false;
            _crouchPressed = false;
            _interactPressed = false;
            _dropPressed = false;
            _inventoryPressed = false;
            _usePressed = false;
            _reloadPressed = false;
            _pausePressed = false;
            _equipNextPressed = false;
            _altInteractPressed = false;
            _equipSlotPressed = 0;
        }
    }
}
