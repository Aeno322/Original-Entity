using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    public enum ItemCategory
    {
        Key,
        Card,
        Tool,
        Device,
        Consumable,
        Document,
        Objective,
        Special
    }

    /// <summary>
    /// Data-only item definition. All item types share this asset so inventory,
    /// pickups, equipment, save data and crafting never need bespoke scripts.
    /// </summary>
    [CreateAssetMenu(menuName = "Bodycam/Item Definition", fileName = "ItemDefinition")]
    public sealed class ItemDefinition : ScriptableObject
    {
        private static readonly Dictionary<string, ItemDefinition> Registry = new Dictionary<string, ItemDefinition>();

        [Header("Identity")]
        [SerializeField] private string itemId;
        [SerializeField] private string displayName = "Item";
        [TextArea(2, 6)]
        [SerializeField] private string description;
        [SerializeField] private Sprite icon;

        [Header("Classification")]
        [SerializeField] private ItemCategory category = ItemCategory.Special;
        [Tooltip("Minimum electronic access level granted by this credential.")]
        [SerializeField, Range(0, 5)] private int authorizationLevel;
        [SerializeField, Min(0f)] private float weight = 0.5f;
        [SerializeField, Min(0f)] private float size = 1f;

        [Header("Stacking")]
        [SerializeField] private bool stackable;
        [SerializeField, Min(1)] private int maxStack = 1;

        [Header("Capabilities")]
        [SerializeField] private bool canPickUp = true;
        [SerializeField] private bool canDrop = true;
        [SerializeField] private bool canExamine = true;
        [SerializeField] private bool canUse;
        [SerializeField] private bool canCombine = true;

        [Header("Prefabs")]
        [Tooltip("Optional visual/physical prefab used when the item is dropped or examined.")]
        [SerializeField] private GameObject worldPrefab;
        [Tooltip("Optional prefab spawned in hand when equipped. Must implement IUsableItem for Use.")]
        [SerializeField] private GameObject equippedPrefab;

        [Header("Interaction")]
        [SerializeField] private string pickupVerb = "Recoger";
        [SerializeField] private string examineVerb = "Examinar";

        public string ItemId => string.IsNullOrWhiteSpace(itemId) ? name : itemId;
        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public string Description => description;
        public Sprite Icon => icon;
        public ItemCategory Category => category;
        public int AuthorizationLevel => Mathf.Clamp(authorizationLevel, 0, 5);
        public float Weight => weight;
        public float Size => size;
        public bool Stackable => stackable;
        public int MaxStack => Mathf.Max(1, maxStack);
        public bool CanPickUp => canPickUp;
        public bool CanDrop => canDrop;
        public bool CanExamine => canExamine;
        public bool CanUse => canUse;
        public bool CanCombine => canCombine;
        public GameObject WorldPrefab => worldPrefab;
        public GameObject EquippedPrefab => equippedPrefab;
        public string PickupVerb => pickupVerb;
        public string ExamineVerb => examineVerb;

        private void OnEnable() => Register();

        private void OnDisable() => Unregister();

        private void Register()
        {
            if (!string.IsNullOrWhiteSpace(ItemId))
                Registry[ItemId] = this;
        }

        private void Unregister()
        {
            if (Registry.TryGetValue(ItemId, out ItemDefinition value) && value == this)
                Registry.Remove(ItemId);
        }

        /// <summary>Re-registers the asset after its id was changed at runtime.</summary>
        public void RefreshRegistration()
        {
            Unregister();
            Register();
        }

        public static ItemDefinition Find(string id)
        {
            if (string.IsNullOrWhiteSpace(id))
                return null;
            if (Registry.TryGetValue(id, out ItemDefinition definition))
                return definition;

            // Fallback for assets that have not been enabled yet (e.g. first import).
            ItemDefinition[] all = Resources.FindObjectsOfTypeAll<ItemDefinition>();
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i] != null && all[i].ItemId == id)
                {
                    Registry[id] = all[i];
                    return all[i];
                }
            }
            return null;
        }

        public static IReadOnlyCollection<ItemDefinition> All => Registry.Values;

        public void Configure(string id, string label)
        {
            Unregister();
            itemId = id;
            displayName = label;
            Register();
        }

        /// <summary>
        /// Full runtime configuration used by the level bootstrapper so new
        /// keys/cards/tools can be added without authoring assets in the editor.
        /// </summary>
        public void Configure(string id, string label, string itemDescription, ItemCategory itemCategory,
            int authorization, Sprite itemIcon, float itemWeight = 0.5f, bool usable = false,
            GameObject equipmentPrefab = null)
        {
            Unregister();
            itemId = id;
            displayName = label;
            description = itemDescription ?? string.Empty;
            category = itemCategory;
            authorizationLevel = Mathf.Clamp(authorization, 0, 5);
            icon = itemIcon;
            weight = Mathf.Max(0f, itemWeight);
            canUse = usable;
            canPickUp = true;
            canDrop = true;
            canExamine = true;
            equippedPrefab = equipmentPrefab;
            Register();
        }

        public void ConfigureIcon(Sprite value) => icon = value;
    }

    [Serializable]
    public sealed class ItemInstance
    {
        [SerializeField] private ItemDefinition definition;
        [SerializeField] private int quantity = 1;

        public ItemDefinition Definition => definition;
        public int Quantity => quantity;
        public string ItemId => definition != null ? definition.ItemId : string.Empty;
        public string DisplayName => definition != null ? definition.DisplayName : "Unknown";
        public bool IsEmpty => definition == null || quantity <= 0;

        public ItemInstance(ItemDefinition definition, int quantity = 1)
        {
            this.definition = definition;
            this.quantity = Mathf.Max(1, quantity);
        }

        public void Add(int amount)
        {
            if (amount <= 0)
                return;
            quantity = Mathf.Min(quantity + amount, definition != null ? definition.MaxStack : quantity + amount);
        }

        public int Remove(int amount)
        {
            int removed = Mathf.Min(Mathf.Max(0, amount), quantity);
            quantity -= removed;
            return removed;
        }

        public void Clear() => quantity = 0;
    }
}
