using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Cached references to every player-side system. Interaction, AI, UI and save
    /// systems can query this facade instead of resolving hierarchies repeatedly.
    /// </summary>
    [DefaultExecutionOrder(-150)]
    [DisallowMultipleComponent]
    public sealed class PlayerContext : MonoBehaviour
    {
        public static PlayerContext Instance { get; private set; }

        [SerializeField] private Camera playerCamera;
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Inventory inventory;
        [SerializeField] private EquipmentController equipment;
        [SerializeField] private PlayerHealth health;
        [SerializeField] private PlayerStamina stamina;
        [SerializeField] private PlayerHiding hiding;
        [SerializeField] private PlayerCamera playerCameraController;

        public Camera Camera => playerCamera;
        public PlayerCamera PlayerCamera => playerCameraController;
        public PlayerInputHandler Input => input;
        public Inventory Inventory => inventory;
        public EquipmentController Equipment => equipment;
        public PlayerHealth Health => health;
        public PlayerStamina Stamina => stamina;
        public PlayerHiding Hiding => hiding;
        public CharacterController Controller { get; private set; }

        private void Awake()
        {
            Instance = this;
            Resolve();

            // The Player assembly must not reference the Gameplay assembly, so the
            // small bridge is wired here, in the module that owns the event bus.
            PlayerStamina.GameplayEventsBridge.Message = GameplayEvents.Message;
            PlayerStamina.GameplayEventsBridge.LowStaminaShake = GameplayEvents.RequestShake;
            FootstepSystem.GameplayEventsBridge.EmitNoise = GameplayEvents.RaiseNoise;
        }

        private void OnDestroy()
        {
            if (Instance == this)
            {
                Instance = null;
                FootstepSystem.GameplayEventsBridge.EmitNoise = null;
            }
        }

        public void Resolve()
        {
            if (playerCamera == null)
                playerCamera = GetComponentInChildren<Camera>();
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (inventory == null)
                inventory = GetComponent<Inventory>();
            if (equipment == null)
                equipment = GetComponent<EquipmentController>();
            if (health == null)
                health = GetComponent<PlayerHealth>();
            if (stamina == null)
                stamina = GetComponent<PlayerStamina>();
            if (hiding == null)
                hiding = GetComponent<PlayerHiding>();
            if (Controller == null)
                Controller = GetComponent<CharacterController>();
            if (playerCameraController == null)
                playerCameraController = GetComponentInChildren<PlayerCamera>();
        }

        public void SetCursorLocked(bool locked)
        {
            if (playerCameraController == null)
                return;
            if (locked)
                playerCameraController.LockCursor();
            else
                playerCameraController.UnlockCursor();
        }

        public void Teleport(Vector3 position, Quaternion rotation)
        {
            Bodycam.Player.PlayerPhysics physics = GetComponent<Bodycam.Player.PlayerPhysics>();
            if (physics != null)
            {
                physics.Teleport(position);
                transform.rotation = rotation;
            }
            else
            {
                transform.SetPositionAndRotation(position, rotation);
            }
        }

        public void LockMovement(string reason)
        {
            if (input != null)
                input.SetControlLock(reason, true);
        }

        public void UnlockMovement(string reason)
        {
            if (input != null)
                input.SetControlLock(reason, false);
        }

        public void SetMouseLook(bool enabled)
        {
            if (input != null)
                input.SetControlLock("LookLock", !enabled);
        }
    }
}
