using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Interaction adapter that exposes grab/drop on any physical object.</summary>
[DisallowMultipleComponent]
public sealed class GrabbableInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private PhysicalObject physical;
    [SerializeField] private string displayName = "Objeto";
    [SerializeField] private bool allowGrab = true;

    private Rigidbody _body;

    public string DisplayName => displayName;

    private void Awake()
    {
        _body = GetComponent<Rigidbody>();
        if (physical == null)
            physical = GetComponent<PhysicalObject>();
    }

    public bool CanInteract(InteractionContext context) => _body != null && allowGrab;

    public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        GrabController grab = context?.Actor != null ? context.Actor.GetComponent<GrabController>() : null;
        bool holdingThis = grab != null && grab.Held == _body;
        return new[]
        {
            holdingThis
                ? new InteractionAction(InteractionType.Drop, "Soltar", "E")
                : new InteractionAction(InteractionType.Drag, "Agarrar / arrastrar", "E",
                    physical == null || physical.IsGrabbable,
                    physical != null && !physical.IsGrabbable ? "Demasiado pesado" : null)
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (context?.Actor == null || _body == null)
            return false;

        GrabController grab = context.Actor.GetComponent<GrabController>();
        if (grab == null)
            grab = context.Actor.AddComponent<GrabController>();

        if (grab.IsHolding)
        {
            grab.Release();
            return true;
        }

        return grab.TryGrab(_body);
    }
}}
