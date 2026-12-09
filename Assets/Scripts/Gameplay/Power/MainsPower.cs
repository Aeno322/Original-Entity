using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Main grid feed. Can be cut and restored globally.</summary>
[DisallowMultipleComponent]
public sealed class MainsPower : PowerSource
{
    [SerializeField] private bool gridOnline = true;
    [SerializeField, Min(0f)] private float gridCapacity = 5000f;

    public bool GridOnline => gridOnline;
    public override bool IsOnline => gridOnline;
    public override float AvailableCapacity => gridOnline ? Mathf.Max(gridCapacity, capacityWatts) : 0f;

    private void Awake()
    {
        if (string.IsNullOrWhiteSpace(sourceId))
            sourceId = "mains";
    }

    public void SetGridOnline(bool online)
    {
        if (gridOnline == online)
            return;
        gridOnline = online;
        NotifyChanged();
        GameplayEvents.Message(online ? "Suministro principal restaurado" : "Corte de suministro principal");
    }

    public void Toggle() => SetGridOnline(!gridOnline);
}}
