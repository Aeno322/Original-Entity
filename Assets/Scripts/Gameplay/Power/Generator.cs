using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Generator source with on/off state, capacity and simple failure/restore.
/// </summary>
[DisallowMultipleComponent]
public sealed class Generator : PowerSource, IInteractable
{
    [Header("Generator")]
    [SerializeField, Min(1f)] private float outputWatts = 2500f;
    [SerializeField] private bool running;
    [SerializeField] private bool broken;
    [SerializeField, Min(0f)] private float startDelay = 1.2f;

    private float _startedAt = -1f;
    private UniqueId _uniqueId;

    public override bool IsOnline => running && !broken && Time.time >= _startedAt;
    public override float AvailableCapacity => IsOnline ? outputWatts : 0f;
    public bool IsRunning => running;
    public bool IsBroken => broken;
    public string DisplayName => "Generador";

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (string.IsNullOrWhiteSpace(sourceId))
            sourceId = "generator";
    }

    private void Update()
    {
        if (running && !broken && _startedAt > 0f && Time.time >= _startedAt)
        {
            _startedAt = -1f;
            NotifyChanged();
            GameplayEvents.Message("Generador en marcha");
        }
    }

    public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[]
        {
            new InteractionAction(running ? InteractionType.Deactivate : InteractionType.Activate,
                running ? "Apagar generador" : "Encender generador", "E", !broken,
                broken ? "Averiado" : null)
        };
    }

    public bool CanInteract(InteractionContext context) => true;

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (broken)
        {
            GameplayEvents.Message("El generador está averiado");
            return false;
        }

        if (running)
            StopGenerator();
        else
            StartGenerator();
        return true;
    }

    public void StartGenerator()
    {
        if (running || broken)
            return;
        running = true;
        _startedAt = Time.time + startDelay;
        GameplayEvents.Message("Arrancando generador...");
        GameplayEvents.RaiseNoise(transform.position, 1.5f, gameObject);
    }

    public void StopGenerator()
    {
        if (!running)
            return;
        running = false;
        NotifyChanged();
        GameplayEvents.Message("Generador detenido");
    }

    public void SetBroken(bool value)
    {
        broken = value;
        if (broken)
            running = false;
        NotifyChanged();
    }

    public void Restore() => SetBroken(false);
}}
