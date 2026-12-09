using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Triggers when a configured door opens or closes.</summary>
[DisallowMultipleComponent]
public sealed class DoorSensor : SensorBase
{
    [SerializeField] private string monitoredDoorId;
    [SerializeField] private bool triggerOnOpen = true;
    [SerializeField] private bool triggerOnClose;

    private float _doorEventUntil = -1f;

    protected override void OnEnable()
    {
        base.OnEnable();
        GameplayEvents.DoorStateChanged += OnDoorState;
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        GameplayEvents.DoorStateChanged -= OnDoorState;
    }

    private void OnDoorState(DoorEvent evt)
    {
        if (evt.DoorId != monitoredDoorId)
            return;
        if ((evt.IsOpen && triggerOnOpen) || (!evt.IsOpen && triggerOnClose))
            _doorEventUntil = Time.time + 0.5f;
    }

    protected override bool EvaluateSensor() => Time.time <= _doorEventUntil;

    public void Configure(string doorId) => monitoredDoorId = doorId;
}}
