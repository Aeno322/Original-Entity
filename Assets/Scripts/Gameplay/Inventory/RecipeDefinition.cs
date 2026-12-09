using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
[CreateAssetMenu(menuName = "Bodycam/Crafting Recipe", fileName = "Recipe")]
public sealed class RecipeDefinition : ScriptableObject
{
    private static readonly List<RecipeDefinition> Registry = new List<RecipeDefinition>();

    [SerializeField] private string recipeId;
    [SerializeField] private ItemDefinition itemA;
    [SerializeField] private ItemDefinition itemB;
    [SerializeField] private ItemDefinition output;
    [SerializeField, Min(1)] private int outputQuantity = 1;
    [SerializeField] private bool consumeA = true;
    [SerializeField] private bool consumeB = true;
    [TextArea(2, 4)] [SerializeField] private string successMessage = "Combinación completada";

    public string RecipeId => string.IsNullOrWhiteSpace(recipeId) ? name : recipeId;
    public ItemDefinition ItemA => itemA;
    public ItemDefinition ItemB => itemB;
    public ItemDefinition Output => output;
    public int OutputQuantity => Mathf.Max(1, outputQuantity);
    public bool ConsumeA => consumeA;
    public bool ConsumeB => consumeB;
    public string SuccessMessage => successMessage;

    private void OnEnable()
    {
        if (!Registry.Contains(this))
            Registry.Add(this);
    }

    private void OnDisable() => Registry.Remove(this);

    public bool Matches(ItemDefinition a, ItemDefinition b)
    {
        if (a == null || b == null)
            return false;
        return (a == itemA && b == itemB) || (a == itemB && b == itemA);
    }

    public static IReadOnlyList<RecipeDefinition> All => Registry;

    public static RecipeDefinition Find(ItemDefinition a, ItemDefinition b)
    {
        for (int i = 0; i < Registry.Count; i++)
        {
            if (Registry[i] != null && Registry[i].Matches(a, b))
                return Registry[i];
        }
        return null;
    }

    public void Configure(ItemDefinition a, ItemDefinition b, ItemDefinition result,
        bool useA = true, bool useB = true)
    {
        itemA = a;
        itemB = b;
        output = result;
        consumeA = useA;
        consumeB = useB;
    }
}}
