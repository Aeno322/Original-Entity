using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Base for every energy source.</summary>
public abstract class PowerSource : MonoBehaviour
{
    [SerializeField] protected string sourceId;
    [SerializeField, Min(0f)] protected float capacityWatts = 2500f;

    public string SourceId => string.IsNullOrWhiteSpace(sourceId) ? name : sourceId;
    public virtual float CapacityWatts => capacityWatts;
    public abstract bool IsOnline { get; }
    public abstract float AvailableCapacity { get; }
    public virtual bool IsBattery => false;

    protected virtual void OnEnable() => PowerManager.RegisterSource(this);
    protected virtual void OnDisable() => PowerManager.UnregisterSource(this);

    protected void NotifyChanged()
    {
        if (PowerManager.Instance != null)
            PowerManager.Instance.Recalculate();
    }
}}
