using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Fuse box that validates a compatible fuse before restoring a circuit.</summary>
[DisallowMultipleComponent]
public sealed class FuseBox : MonoBehaviour, IInteractable, ISaveable
{
    [Header("Circuit")]
    [SerializeField] private PowerCircuit circuit;
    [SerializeField] private string displayName = "Caja de fusibles";

    [Header("Fuse")]
    [SerializeField] private string requiredFuseItemId = "fuse_15a";
    [SerializeField] private bool startsInstalled;
    [SerializeField] private bool consumeFuse = true;

    private bool _installed;
    private UniqueId _uniqueId;

    public bool Installed => _installed;
    public string RequiredFuseItemId => requiredFuseItemId;
    public string DisplayName => displayName;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        _installed = startsInstalled;
        if (_installed && circuit != null)
            circuit.SetActive(true);
    }

    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    public bool CanInteract(InteractionContext context) => circuit != null;

    public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        if (_installed)
            return new[] { new InteractionAction(InteractionType.Extract, "Extraer fusible", "E") };

        bool hasFuse = context?.Inventory != null && context.Inventory.Has(requiredFuseItemId);
        return new[]
        {
            new InteractionAction(InteractionType.Insert, "Insertar fusible", "E", hasFuse,
                hasFuse ? null : "Falta el fusible compatible")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (type == InteractionType.Extract)
            return ExtractFuse(context);
        return InsertFuse(context);
    }

    public bool InsertFuse(InteractionContext context)
    {
        if (_installed || context?.Inventory == null)
            return false;

        if (!context.Inventory.Has(requiredFuseItemId))
        {
            GameplayEvents.Message("Falta un fusible compatible (" + requiredFuseItemId + ")");
            GameplayEvents.RaiseCircuitPower(circuit != null ? circuit.CircuitId : "unknown", false);
            return false;
        }

        if (consumeFuse)
            context.Inventory.Remove(requiredFuseItemId);

        _installed = true;
        if (circuit != null)
        {
            circuit.SetActive(true);
            if (PowerManager.Instance != null)
                PowerManager.Instance.Recalculate();
        }
        GameplayEvents.Message("Fusible instalado. Circuito restaurado.");
        return true;
    }

    public bool ExtractFuse(InteractionContext context)
    {
        if (!_installed)
            return false;

        _installed = false;
        if (circuit != null)
            circuit.SetActive(false);

        ItemDefinition fuse = ItemDefinition.Find(requiredFuseItemId);
        if (fuse != null && context?.Inventory != null)
            context.Inventory.TryAdd(fuse, 1);

        GameplayEvents.Message("Fusible extraído. Circuito sin alimentación.");
        return true;
    }

    public void Configure(PowerCircuit powerCircuit, string fuseId, bool installed)
    {
        circuit = powerCircuit;
        requiredFuseItemId = fuseId;
        _installed = installed;
        startsInstalled = installed;
    }

    public string SaveId => _uniqueId != null ? "fusebox:" + _uniqueId.Id : "fusebox";

    public string CaptureState() => JsonUtility.ToJson(new State { installed = _installed });

    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        _installed = state.installed;
        if (circuit != null)
            circuit.SetActive(_installed);
    }

    [System.Serializable]
    private sealed class State
    {
        public bool installed;
    }
}}
