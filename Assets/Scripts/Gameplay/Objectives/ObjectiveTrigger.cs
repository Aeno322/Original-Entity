using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Component that completes an objective when a world event occurs.</summary>
[DisallowMultipleComponent]
public sealed class ObjectiveTrigger : MonoBehaviour
{
    [SerializeField] private ObjectiveManager manager;
    [SerializeField] private string objectiveId;
    [SerializeField] private bool triggerOnStart;
    [SerializeField] private string requiredItemId;
    [SerializeField] private bool consumeItem;

    private void Start()
    {
        if (manager == null)
            manager = FindFirstObjectByType<ObjectiveManager>();
        if (triggerOnStart)
            Trigger();
    }

    public void Trigger()
    {
        if (manager == null || string.IsNullOrWhiteSpace(objectiveId))
            return;

        if (!string.IsNullOrWhiteSpace(requiredItemId))
        {
            PlayerContext player = PlayerContext.Instance;
            if (player?.Inventory == null || !player.Inventory.Has(requiredItemId))
            {
                GameplayEvents.Message("Falta el objeto requerido");
                return;
            }
            if (consumeItem)
                player.Inventory.Remove(requiredItemId);
        }

        manager.Complete(objectiveId);
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerContext>() != null)
            Trigger();
    }
}}
