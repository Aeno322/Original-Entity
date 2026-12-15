using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// World representation of an item. The same component powers hand-placed
    /// pickups and items dropped by the inventory; collected state is persistent.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ItemPickup : MonoBehaviour, IInteractable, ISaveable
    {
        [SerializeField] private ItemDefinition definition;
        [SerializeField, Min(1)] private int quantity = 1;
        [SerializeField] private bool destroyWhenCollected = true;
        [SerializeField] private bool markExaminedOnPickup;

        private readonly List<InteractionAction> _actions = new List<InteractionAction>(3);
        private Collider[] _colliders;
        private Renderer[] _renderers;
        private Light[] _lights;
        private Rigidbody _rigidbody;
        private UniqueId _uniqueId;
        private bool _collected;

        public ItemDefinition Definition => definition;
        public int Quantity => quantity;
        public bool IsCollected => _collected;
        public string DisplayName => definition != null ? definition.DisplayName : name;
        public string SaveId => _uniqueId != null ? "pickup:" + _uniqueId.Id : "pickup:" + name;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _colliders = GetComponentsInChildren<Collider>(true);
            _renderers = GetComponentsInChildren<Renderer>(true);
            _lights = GetComponentsInChildren<Light>(true);
            _rigidbody = GetComponent<Rigidbody>();
        }

        private void OnEnable() => SaveManager.Register(this);
        private void OnDisable() => SaveManager.Unregister(this);

        public void Configure(ItemDefinition itemDefinition, int amount = 1)
        {
            definition = itemDefinition;
            quantity = Mathf.Max(1, amount);
            _collected = false;
            _lights = GetComponentsInChildren<Light>(true);
            SetWorldVisible(true);
        }

        public bool CanInteract(InteractionContext context) => !_collected && definition != null;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            _actions.Clear();
            if (_collected || definition == null)
                return _actions;

            if (definition.CanPickUp)
            {
                bool hasRoom = context?.Inventory == null || context.Inventory.CanAdd(definition, quantity);
                _actions.Add(new InteractionAction(InteractionType.PickUp, definition.PickupVerb, "E", hasRoom,
                    hasRoom ? null : "Inventario lleno"));
            }

            if (definition.CanExamine)
                _actions.Add(new InteractionAction(InteractionType.Examine, definition.ExamineVerb, "E"));

            return _actions;
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            if (_collected || definition == null || context == null)
                return false;

            switch (type)
            {
                case InteractionType.PickUp:
                    return TryPickUp(context);
                case InteractionType.Examine:
                    return TryExamine(context);
                default:
                    return false;
            }
        }

        private bool TryPickUp(InteractionContext context)
        {
            if (context.Inventory == null)
                return false;
            if (!context.Inventory.TryAdd(definition, quantity))
                return false;

            _collected = true;
            SetWorldVisible(false);
            if (_rigidbody != null)
            {
                _rigidbody.isKinematic = true;
                _rigidbody.detectCollisions = false;
            }

            GameplayEvents.RaiseNoise(transform.position, 0.3f, gameObject);
            if (markExaminedOnPickup)
                GameplayEvents.RaiseItemExamined(definition.ItemId, definition.DisplayName);

            // Objects stay in the scene but invisible so their persistence component
            // remains registered and can be restored after loading a save.
            return true;
        }

        private bool TryExamine(InteractionContext context)
        {
            PlayerContext player = PlayerContext.Instance;
            if (player == null)
                return false;

            ExaminationController examiner = player.GetComponent<ExaminationController>();
            if (examiner == null)
                examiner = player.gameObject.AddComponent<ExaminationController>();

            examiner.Begin(definition, gameObject);
            GameplayEvents.RaiseItemExamined(definition.ItemId, definition.DisplayName);
            return true;
        }

        private void SetWorldVisible(bool visible)
        {
            if (_colliders != null)
            {
                for (int i = 0; i < _colliders.Length; i++)
                {
                    if (_colliders[i] != null && _colliders[i] != GetComponent<CharacterController>())
                        _colliders[i].enabled = visible;
                }
            }

            if (_renderers != null)
            {
                for (int i = 0; i < _renderers.Length; i++)
                {
                    if (_renderers[i] != null)
                        _renderers[i].enabled = visible;
                }
            }

            if (_lights != null)
            {
                for (int i = 0; i < _lights.Length; i++)
                {
                    if (_lights[i] != null)
                        _lights[i].enabled = visible;
                }
            }
        }

        public string CaptureState() => JsonUtility.ToJson(new State { collected = _collected });

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            _collected = state != null && state.collected;
            SetWorldVisible(!_collected);
        }

        [System.Serializable]
        private sealed class State
        {
            public bool collected;
        }
    }
}
