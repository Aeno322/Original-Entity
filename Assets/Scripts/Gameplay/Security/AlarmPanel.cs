using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Control panel to arm/disarm the alarm, optionally protected by a code.</summary>
[DisallowMultipleComponent]
public sealed class AlarmPanel : MonoBehaviour, IInteractable
{
    [SerializeField] private AlarmSystem alarm;
    [SerializeField] private AccessLock accessLock;
    [SerializeField] private string displayName = "Panel de alarma";

    public string DisplayName => displayName;

    public bool CanInteract(InteractionContext context) => alarm != null;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        if (alarm == null)
            return Array.Empty<InteractionAction>();
        if (alarm.IsActive)
            return new[] { new InteractionAction(InteractionType.Deactivate, "Silenciar alarma", "E") };
        return new[]
        {
            new InteractionAction(InteractionType.Activate,
                alarm.IsArmed ? "Desarmar alarma" : "Armar alarma", "E")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (alarm == null)
            return false;

        if (accessLock != null && accessLock.IsLocked)
        {
            bool authorized = accessLock.CanAutoUnlock(context?.Inventory, out _);
            if (!authorized)
            {
                GameplayEvents.RequestUi(GameplayPanel.CodePanel, displayName,
                    "Introduce el código del panel",
                    new CodeEntryRequest
                    {
                        Lock = accessLock,
                        Door = null,
                        Title = displayName,
                        NumericOnly = true,
                        OnSuccess = _ => HandleControl()
                    });
                return true;
            }
            accessLock.Unlock("credencial de panel");
        }

        HandleControl();
        return true;
    }

    private void HandleControl()
    {
        if (alarm.IsActive)
        {
            alarm.Deactivate();
            alarm.SetArmed(false);
        }
        else if (alarm.IsArmed)
            alarm.SetArmed(false);
        else
            alarm.SetArmed(true);
    }
}}
