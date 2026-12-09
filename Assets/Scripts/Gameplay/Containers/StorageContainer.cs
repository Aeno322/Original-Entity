using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Generic storage shared by drawers, cabinets, containers and world crates.
/// Items are stored by definition id, keeping save data independent from objects.
/// </summary>
[DisallowMultipleComponent]
public sealed class StorageContainer : MonoBehaviour, ISaveable
{
    [SerializeField] private string containerName = "Contenedor";
    [SerializeField, Min(1)] private int capacity = 8;
    [SerializeField] private bool allowDeposit = true;
    [SerializeField] private bool allowWithdraw = true;
    [SerializeField] private List<StoredItem> contents = new List<StoredItem>();

    private UniqueId _uniqueId;

    public string ContainerName => containerName;
    public int Capacity => capacity;
    public IReadOnlyList<StoredItem> Contents => contents;
    public bool AllowDeposit => allowDeposit;
    public bool AllowWithdraw => allowWithdraw;
    public string SaveId => _uniqueId != null ? "container:" + _uniqueId.Id : "container:" + name;

    public event Action Changed;

    private void Awake() => _uniqueId = GetComponent<UniqueId>();
    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    public bool Add(ItemDefinition definition, int quantity = 1)
    {
        if (definition == null || quantity <= 0 || !allowDeposit)
            return false;

        int index = contents.FindIndex(c => c.itemId == definition.ItemId);
        if (index >= 0)
        {
            contents[index].quantity += quantity;
            Changed?.Invoke();
            return true;
        }

        if (contents.Count >= capacity)
            return false;
        contents.Add(new StoredItem { itemId = definition.ItemId, quantity = quantity });
        Changed?.Invoke();
        return true;
    }

    public bool Remove(string itemId, int quantity = 1)
    {
        if (!allowWithdraw || quantity <= 0)
            return false;

        for (int i = 0; i < contents.Count; i++)
        {
            if (contents[i].itemId != itemId)
                continue;
            int removed = Mathf.Min(quantity, contents[i].quantity);
            contents[i].quantity -= removed;
            if (contents[i].quantity <= 0)
                contents.RemoveAt(i);
            Changed?.Invoke();
            return removed > 0;
        }
        return false;
    }

    public bool TryWithdrawToInventory(Inventory inventory, int index)
    {
        if (inventory == null || index < 0 || index >= contents.Count || !allowWithdraw)
            return false;

        StoredItem stored = contents[index];
        ItemDefinition definition = ItemDefinition.Find(stored.itemId);
        if (definition == null)
            return false;
        if (!inventory.CanAdd(definition, stored.quantity))
            return false;

        inventory.TryAdd(definition, stored.quantity);
        contents.RemoveAt(index);
        Changed?.Invoke();
        return true;
    }

    public bool TryDepositFromInventory(Inventory inventory, ItemInstance item)
    {
        if (inventory == null || item == null || item.Definition == null || !allowDeposit)
            return false;

        if (!Add(item.Definition, item.Quantity))
            return false;
        inventory.Remove(item.ItemId, item.Quantity);
        return true;
    }

    public void Configure(string label, int slots, List<StoredItem> initial)
    {
        containerName = label;
        capacity = Mathf.Max(1, slots);
        contents = initial ?? new List<StoredItem>();
    }

    public string CaptureState() => JsonUtility.ToJson(new State { items = contents });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        contents = state?.items ?? new List<StoredItem>();
    }

    [Serializable]
    private sealed class State
    {
        public List<StoredItem> items;
    }
}}
