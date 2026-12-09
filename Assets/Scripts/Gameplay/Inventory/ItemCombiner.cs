using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{

    /// <summary>Combines two inventory items using configurable recipes.</summary>
    [DisallowMultipleComponent]
    public sealed class ItemCombiner : MonoBehaviour
    {
        [SerializeField] private Inventory inventory;

        public bool CanCombine(ItemDefinition a, ItemDefinition b, out RecipeDefinition recipe, out string reason)
        {
            recipe = RecipeDefinition.Find(a, b);
            reason = null;
            if (a == null || b == null)
            {
                reason = "Selecciona dos objetos";
                return false;
            }
            if (a == b)
            {
                reason = "No se puede combinar un objeto consigo mismo";
                return false;
            }
            if (recipe == null)
            {
                reason = "No existe una combinación válida";
                return false;
            }
            if (inventory != null && !inventory.CanAdd(recipe.Output, recipe.OutputQuantity))
            {
                reason = "No hay espacio para el resultado";
                return false;
            }
            return true;
        }

        public bool TryCombine(ItemInstance a, ItemInstance b, out ItemDefinition result)
        {
            result = null;
            if (a == null || b == null || a.Definition == null || b.Definition == null)
                return false;

            if (!CanCombine(a.Definition, b.Definition, out RecipeDefinition recipe, out string reason))
            {
                GameplayEvents.Message(reason);
                return false;
            }

            result = recipe.Output;
            if (recipe.ConsumeA)
                inventory.Remove(a.ItemId);
            if (recipe.ConsumeB)
                inventory.Remove(b.ItemId);

            inventory.TryAdd(recipe.Output, recipe.OutputQuantity);
            GameplayEvents.Message(recipe.SuccessMessage);
            return true;
        }

        public bool TryCombine(string itemIdA, string itemIdB, out ItemDefinition result)
        {
            result = null;
            if (inventory == null)
                return false;
            ItemInstance a = inventory.Find(itemIdA);
            ItemInstance b = inventory.Find(itemIdB);
            return TryCombine(a, b, out result);
        }

        private void Awake()
        {
            if (inventory == null)
                inventory = GetComponent<Inventory>();
        }
    }
}
