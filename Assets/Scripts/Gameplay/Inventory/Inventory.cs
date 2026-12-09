using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Slot based inventory with configurable capacity, stacking, search and drop.
    /// Save data stores item ids and quantities, never GameObject references.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class Inventory : MonoBehaviour, ISaveable
    {
        [Serializable]
        private sealed class SavePayload
        {
            public List<SavedItem> items = new List<SavedItem>();
        }

        [Serializable]
        private sealed class SavedItem
        {
            public string id;
            public int quantity;
        }

        [Header("Capacity")]
        [SerializeField, Min(1)] private int capacity = 12;
        [SerializeField] private bool respectWeightLimit;
        [SerializeField, Min(0f)] private float maxWeight = 40f;

        [Header("Drop")]
        [SerializeField, Min(0.5f)] private float dropDistance = 1.2f;
        [SerializeField, Min(0f)] private float dropUpOffset = 0.15f;
        [SerializeField] private LayerMask dropObstacleMask = ~0;
        [SerializeField] private Transform dropOrigin;

        private readonly List<ItemInstance> _items = new List<ItemInstance>();
        private UniqueId _uniqueId;

        public event Action Changed;
        public event Action<ItemInstance> ItemAdded;
        public event Action<ItemInstance> ItemRemoved;

        public IReadOnlyList<ItemInstance> Items => _items;
        public int Capacity => capacity;
        public int UsedSlots => _items.Count;
        public bool IsFull => _items.Count >= capacity;
        public float CurrentWeight
        {
            get
            {
                float total = 0f;
                for (int i = 0; i < _items.Count; i++)
                    total += _items[i].Definition != null ? _items[i].Definition.Weight * _items[i].Quantity : 0f;
                return total;
            }
        }

        public string SaveId => _uniqueId != null ? "inventory:" + _uniqueId.Id : "inventory:player";

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (capacity < 1)
                capacity = 1;
        }

        private void OnEnable() => SaveManager.Register(this);
        private void OnDisable() => SaveManager.Unregister(this);

        public bool CanAdd(ItemDefinition definition, int quantity = 1)
        {
            if (definition == null || quantity <= 0)
                return false;

            if (respectWeightLimit && CurrentWeight + definition.Weight * quantity > maxWeight)
                return false;

            if (definition.Stackable)
            {
                for (int i = 0; i < _items.Count; i++)
                {
                    ItemInstance existing = _items[i];
                    if (existing.Definition == definition && existing.Quantity < definition.MaxStack)
                        return true;
                }
            }

            if (_items.Count < capacity)
                return true;

            return definition.Stackable && FindStackable(definition) != null;
        }

        public bool TryAdd(ItemDefinition definition, int quantity = 1, bool silent = false)
        {
            if (definition == null || quantity <= 0)
                return false;

            if (!CanAdd(definition, quantity))
            {
                if (!silent)
                    GameplayEvents.Message("Inventario lleno");
                return false;
            }

            int remaining = quantity;
            if (definition.Stackable)
            {
                while (remaining > 0)
                {
                    ItemInstance stack = FindStackable(definition);
                    if (stack == null)
                        break;
                    int amount = Mathf.Min(remaining, definition.MaxStack - stack.Quantity);
                    stack.Add(amount);
                    remaining -= amount;
                }
            }

            while (remaining > 0 && _items.Count < capacity)
            {
                int amount = definition.Stackable ? Mathf.Min(remaining, definition.MaxStack) : 1;
                _items.Add(new ItemInstance(definition, amount));
                remaining -= amount;
            }

            if (remaining > 0)
            {
                // Partial add is still a successful pickup; report the rest.
                GameplayEvents.Message("Espacio insuficiente para el resto");
            }

            Changed?.Invoke();
            ItemAdded?.Invoke(new ItemInstance(definition, quantity - remaining));
            GameplayEvents.RaiseItemPickedUp(definition.ItemId, definition.DisplayName, quantity - remaining, gameObject);
            return true;
        }

        public bool Has(string itemId, int amount = 1)
        {
            return Count(itemId) >= amount;
        }

        public bool Has(ItemDefinition definition, int amount = 1) =>
            definition != null && Has(definition.ItemId, amount);

        public int Count(string itemId)
        {
            int total = 0;
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].ItemId == itemId)
                    total += _items[i].Quantity;
            }
            return total;
        }

        public ItemInstance Find(string itemId)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].ItemId == itemId && !_items[i].IsEmpty)
                    return _items[i];
            }
            return null;
        }

        public List<ItemInstance> FindAll(ItemCategory category)
        {
            List<ItemInstance> result = new List<ItemInstance>();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Definition != null && _items[i].Definition.Category == category)
                    result.Add(_items[i]);
            }
            return result;
        }

        public bool Remove(string itemId, int amount = 1)
        {
            if (amount <= 0)
                return false;

            int remaining = amount;
            for (int i = _items.Count - 1; i >= 0 && remaining > 0; i--)
            {
                ItemInstance item = _items[i];
                if (item.ItemId != itemId)
                    continue;

                int removed = item.Remove(remaining);
                remaining -= removed;
                if (item.IsEmpty)
                    _items.RemoveAt(i);
            }

            if (remaining == amount)
                return false;

            Changed?.Invoke();
            return true;
        }

        public bool Remove(ItemInstance instance)
        {
            if (instance == null)
                return false;
            if (!_items.Remove(instance))
                return false;
            Changed?.Invoke();
            ItemRemoved?.Invoke(instance);
            return true;
        }

        public bool Drop(ItemInstance instance, Transform view)
        {
            if (instance == null || instance.Definition == null || !instance.Definition.CanDrop)
                return false;

            if (!_items.Contains(instance))
                return false;

            Vector3 origin = dropOrigin != null ? dropOrigin.position : (view != null ? view.position : transform.position);
            Vector3 forward = view != null ? view.forward : transform.forward;
            Vector3 target = origin + forward * dropDistance;
            Vector3 direction = target - origin;

            if (Physics.Raycast(origin, direction.normalized, out RaycastHit hit, direction.magnitude,
                    dropObstacleMask, QueryTriggerInteraction.Ignore))
                target = hit.point - direction.normalized * 0.08f;

            target += Vector3.up * dropUpOffset;
            SpawnWorldItem(instance.Definition, target, Quaternion.LookRotation(
                Vector3.ProjectOnPlane(forward, Vector3.up).normalized, Vector3.up));

            _items.Remove(instance);
            Changed?.Invoke();
            ItemRemoved?.Invoke(instance);
            GameplayEvents.RaiseItemDropped(instance.ItemId, instance.DisplayName, instance.Quantity, gameObject);
            return true;
        }

        public ItemDefinition SpawnWorldItem(ItemDefinition definition, Vector3 position, Quaternion rotation)
        {
            if (definition == null)
                return null;

            GameObject worldObject;
            if (definition.WorldPrefab != null)
            {
                worldObject = Instantiate(definition.WorldPrefab, position, rotation);
            }
            else
            {
                worldObject = GameObject.CreatePrimitive(PrimitiveType.Cube);
                worldObject.name = "Dropped_" + definition.DisplayName;
                worldObject.transform.SetPositionAndRotation(position, rotation);
                float scale = Mathf.Clamp(definition.Size, 0.08f, 0.5f);
                worldObject.transform.localScale = Vector3.one * scale;
            }

            ItemPickup pickup = worldObject.GetComponent<ItemPickup>();
            if (pickup == null)
                pickup = worldObject.AddComponent<ItemPickup>();
            pickup.Configure(definition, 1);
            return definition;
        }

        public void Clear()
        {
            _items.Clear();
            Changed?.Invoke();
        }

        private ItemInstance FindStackable(ItemDefinition definition)
        {
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Definition == definition && _items[i].Quantity < definition.MaxStack)
                    return _items[i];
            }
            return null;
        }

        public string CaptureState()
        {
            SavePayload payload = new SavePayload();
            for (int i = 0; i < _items.Count; i++)
            {
                if (_items[i].Definition == null)
                    continue;
                payload.items.Add(new SavedItem { id = _items[i].ItemId, quantity = _items[i].Quantity });
            }
            return JsonUtility.ToJson(payload);
        }

        public void RestoreState(string json)
        {
            _items.Clear();
            if (!string.IsNullOrWhiteSpace(json))
            {
                SavePayload payload = JsonUtility.FromJson<SavePayload>(json);
                if (payload != null && payload.items != null)
                {
                    for (int i = 0; i < payload.items.Count && _items.Count < capacity; i++)
                    {
                        SavedItem saved = payload.items[i];
                        ItemDefinition definition = ItemDefinition.Find(saved.id);
                        if (definition != null)
                            _items.Add(new ItemInstance(definition, Mathf.Max(1, saved.quantity)));
                    }
                }
            }
            Changed?.Invoke();
        }

        public void Configure(int newCapacity, bool weightLimit, float weightLimitValue)
        {
            capacity = Mathf.Max(1, newCapacity);
            respectWeightLimit = weightLimit;
            maxWeight = Mathf.Max(0f, weightLimitValue);
        }
    }
}
