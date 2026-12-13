using UnityEngine;
using UnityEngine.InputSystem;
using Bodycam.Player;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Handles the currently equipped inventory item, its in-hand prefab and the
    /// use/reload/drop input. Device behaviour lives on the equipped prefab, so new
    /// devices only need to implement IUsableItem.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EquipmentController : MonoBehaviour, ISaveable
    {
        [Header("References")]
        [SerializeField] private Inventory inventory;
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private PlayerContext playerContext;
        [SerializeField] private Transform handAnchor;

        [Header("Behaviour")]
        [SerializeField] private bool allowHotbar = true;
        [SerializeField, Min(1)] private int hotbarSlots = 4;
        [SerializeField] private bool dropOnUnequip = false;

        private ItemInstance _equipped;
        private GameObject _spawned;
        private IUsableItem _usable;
        private IReloadableDevice _reloadable;
        private GameObject _ownedFlashlightObject;
        private IUsableItem _ownedFlashlight;
        private IReloadableDevice _ownedFlashlightReloadable;
        private UniqueId _uniqueId;

        public ItemInstance Equipped => _equipped;
        public ItemDefinition EquippedDefinition => _equipped?.Definition;
        public GameObject SpawnedObject => _spawned != null ? _spawned : _ownedFlashlightObject;
        public Transform HandAnchor => handAnchor;

        public event System.Action<ItemInstance> EquippedChanged;

        public string SaveId => _uniqueId != null ? "equipment:" + _uniqueId.Id : "equipment:player";

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            Resolve();
        }

        private void OnEnable() => SaveManager.Register(this);
        private void OnDisable() => SaveManager.Unregister(this);

        private void Update()
        {
            Resolve();
            ResolveOwnedFlashlight();
            if (input == null || !input.InputEnabled)
                return;

            if (input.ConsumeEquipNextPressed())
                CycleEquipped();

            int slot = input.ConsumeEquipSlotPressed();
            if (slot > 0 && allowHotbar)
                EquipInventoryIndex(slot - 1);

            bool usePressed = input.ConsumeUsePressed();
            if (Keyboard.current != null && Keyboard.current.fKey.wasPressedThisFrame)
                usePressed = true;
            if (usePressed)
            {
                if (_ownedFlashlight != null)
                    _ownedFlashlight.UseItem(ResolvePlayer());
                else
                    UseEquipped();
            }

            bool reloadPressed = input.ConsumeReloadPressed();
            if (Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
                reloadPressed = true;
            if (reloadPressed)
            {
                if (_ownedFlashlightReloadable != null)
                    _ownedFlashlightReloadable.Reload(ResolvePlayer());
                else
                    ReloadEquipped();
            }

            if (input.ConsumeDropPressed())
                DropEquipped();
        }

        public void EquipInventoryIndex(int index)
        {
            if (inventory == null || index < 0 || index >= inventory.Items.Count || index >= hotbarSlots)
                return;
            Equip(inventory.Items[index]);
        }

        public void CycleEquipped()
        {
            if (inventory == null || inventory.Items.Count == 0)
            {
                Unequip();
                return;
            }

            int currentIndex = _equipped != null ? IndexOf(_equipped) : -1;
            for (int step = 1; step <= inventory.Items.Count; step++)
            {
                int index = (currentIndex + step) % inventory.Items.Count;
                ItemInstance candidate = inventory.Items[index];
                if (candidate.Definition != null && candidate.Definition.CanUse)
                {
                    Equip(candidate);
                    return;
                }
            }
            Unequip();
        }

        public void Equip(ItemInstance instance)
        {
            if (instance == null || instance.Definition == null)
            {
                Unequip();
                return;
            }

            if (_equipped == instance)
            {
                UseEquipped();
                return;
            }

            Unequip();
            _equipped = instance;
            SpawnEquippedPrefab(instance.Definition);
            EquippedChanged?.Invoke(_equipped);
            GameplayEvents.Message("Equipado: " + instance.DisplayName);
        }

        public void Unequip()
        {
            if (_spawned != null)
                Destroy(_spawned);
            _spawned = null;
            _usable = null;
            _reloadable = null;

            if (_equipped != null && dropOnUnequip && inventory != null)
                inventory.Drop(_equipped, handAnchor);

            _equipped = null;
            EquippedChanged?.Invoke(null);
        }

        public void UseEquipped()
        {
            if (_equipped == null || _equipped.Definition == null || !_equipped.Definition.CanUse)
                return;

            if (_usable == null)
                _usable = _spawned != null ? _spawned.GetComponentInChildren<IUsableItem>() : null;

            if (_usable == null)
            {
                GameplayEvents.Message("Este objeto no se puede usar");
                return;
            }

            _usable.UseItem(ResolvePlayer());
        }

        public bool ReloadEquipped()
        {
            if (_reloadable == null && _spawned != null)
                _reloadable = _spawned.GetComponentInChildren<IReloadableDevice>();
            return _reloadable != null && _reloadable.Reload(ResolvePlayer());
        }

        public void DropEquipped()
        {
            if (_equipped == null || inventory == null)
                return;

            ItemInstance toDrop = _equipped;
            Unequip();
            inventory.Drop(toDrop, ResolvePlayer() != null ? ResolvePlayer().Camera?.transform : handAnchor);
        }

        private void SpawnEquippedPrefab(ItemDefinition definition)
        {
            if (definition.EquippedPrefab == null || definition.ItemId == "flashlight")
                return;

            Transform anchor = handAnchor != null ? handAnchor :
                (ResolvePlayer() != null && ResolvePlayer().Camera != null ? ResolvePlayer().Camera.transform : transform);

            _spawned = Instantiate(definition.EquippedPrefab, anchor, false);
            _spawned.transform.localPosition = Vector3.zero;
            _spawned.transform.localRotation = Quaternion.identity;
            _usable = _spawned.GetComponentInChildren<IUsableItem>();
            _reloadable = _spawned.GetComponentInChildren<IReloadableDevice>();
        }

        private void ResolveOwnedFlashlight()
        {
            ItemInstance flashlightItem = inventory != null ? inventory.Find("flashlight") : null;
            if (flashlightItem == null || flashlightItem.Definition == null || flashlightItem.Definition.EquippedPrefab == null)
            {
                if (_ownedFlashlightObject != null)
                    Destroy(_ownedFlashlightObject);
                _ownedFlashlightObject = null;
                _ownedFlashlight = null;
                _ownedFlashlightReloadable = null;
                return;
            }

            if (_ownedFlashlightObject != null)
                return;

            Transform anchor = handAnchor != null ? handAnchor :
                (ResolvePlayer() != null && ResolvePlayer().Camera != null ? ResolvePlayer().Camera.transform : transform);
            _ownedFlashlightObject = Instantiate(flashlightItem.Definition.EquippedPrefab, anchor, false);
            _ownedFlashlightObject.transform.localPosition = Vector3.zero;
            _ownedFlashlightObject.transform.localRotation = Quaternion.identity;
            _ownedFlashlightObject.SetActive(true);
            _ownedFlashlight = _ownedFlashlightObject.GetComponentInChildren<IUsableItem>(true);
            _ownedFlashlightReloadable = _ownedFlashlightObject.GetComponentInChildren<IReloadableDevice>();
        }

        private int IndexOf(ItemInstance instance)
        {
            if (inventory == null)
                return -1;
            for (int i = 0; i < inventory.Items.Count; i++)
            {
                if (inventory.Items[i] == instance)
                    return i;
            }
            return -1;
        }

        private PlayerContext ResolvePlayer()
        {
            if (playerContext == null)
                playerContext = GetComponent<PlayerContext>();
            return playerContext;
        }

        private void Resolve()
        {
            if (inventory == null)
                inventory = GetComponent<Inventory>();
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (playerContext == null)
                playerContext = GetComponent<PlayerContext>();
            if (handAnchor == null)
            {
                Camera cam = playerContext != null ? playerContext.Camera : GetComponentInChildren<Camera>();
                if (cam != null)
                    handAnchor = cam.transform;
            }
        }

        public string CaptureState()
        {
            string equippedId = _equipped != null ? _equipped.ItemId : string.Empty;
            return JsonUtility.ToJson(new State { itemId = equippedId });
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            Unequip();
            if (state != null && !string.IsNullOrWhiteSpace(state.itemId) && inventory != null)
            {
                ItemInstance instance = inventory.Find(state.itemId);
                if (instance != null)
                    Equip(instance);
            }
        }

        [System.Serializable]
        private sealed class State
        {
            public string itemId;
        }
    }
}
