using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Bodycam.Gameplay
{
/// <summary>Physical button that feeds a sequence puzzle.</summary>
[DisallowMultipleComponent]
public sealed class PuzzleButton : MonoBehaviour, IInteractable
{
    [SerializeField] private SequencePuzzle puzzle;
    [SerializeField] private string label = "A";
    [SerializeField] private string displayName = "Botón";

    public string DisplayName => displayName + " [" + label + "]";

    public bool CanInteract(InteractionContext context) => puzzle != null;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[] { new InteractionAction(InteractionType.Activate, "Pulsar", "E") };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (puzzle == null)
            return false;
        bool accepted = puzzle.Press(label);
        GameplayEvents.RaiseNoise(transform.position, 0.35f, gameObject);
        return accepted;
    }

    public void Configure(SequencePuzzle sequencePuzzle, string buttonLabel)
    {
        puzzle = sequencePuzzle;
        label = buttonLabel;
    }
}}
