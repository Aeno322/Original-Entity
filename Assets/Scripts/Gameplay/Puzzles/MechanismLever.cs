using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Bodycam.Gameplay
{
/// <summary>Generic lever/button that raises a puzzle signal and can toggle a circuit or door.</summary>
[DisallowMultipleComponent]
public sealed class MechanismLever : MonoBehaviour, IInteractable
{
    [SerializeField] private string displayName = "Palanca";
    [SerializeField] private string puzzleId = "lever";
    [SerializeField] private PowerCircuit circuit;
    [SerializeField] private DoorController targetDoor;
    [SerializeField] private bool oneShot;

    private bool _used;

    public string DisplayName => displayName;

    public bool CanInteract(InteractionContext context) => !oneShot || !_used;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[] { new InteractionAction(InteractionType.Activate, "Accionar palanca", "E") };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (oneShot && _used)
            return false;
        _used = true;
        circuit?.Toggle();
        targetDoor?.Toggle();
        GameplayEvents.RaisePuzzleSolved(puzzleId);
        GameplayEvents.RaiseNoise(transform.position, 0.7f, gameObject);
        return true;
    }

    public void Configure(PowerCircuit targetCircuit, DoorController door, string id)
    {
        circuit = targetCircuit;
        targetDoor = door;
        puzzleId = id;
    }
}}
