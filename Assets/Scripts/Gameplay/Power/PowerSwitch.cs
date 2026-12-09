using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Wall switch / breaker that toggles a circuit.</summary>
[DisallowMultipleComponent]
public sealed class PowerSwitch : MonoBehaviour, IInteractable
{
    [SerializeField] private PowerCircuit circuit;
    [SerializeField] private string displayName = "Interruptor";

    public string DisplayName => displayName;

    public bool CanInteract(InteractionContext context) => circuit != null;

    public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        bool on = circuit != null && circuit.IsActive;
        return new[]
        {
            new InteractionAction(on ? InteractionType.Deactivate : InteractionType.Activate,
                on ? "Apagar circuito" : "Encender circuito", "E")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (circuit == null)
            return false;
        circuit.Toggle();
        return true;
    }

    public void Configure(PowerCircuit powerCircuit) => circuit = powerCircuit;
}}
