using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Detects presence regardless of movement.</summary>
[DisallowMultipleComponent]
public sealed class ProximitySensor : SensorBase
{
    protected override bool EvaluateSensor() => FindPlayerInRange(out _) != null;
}}
