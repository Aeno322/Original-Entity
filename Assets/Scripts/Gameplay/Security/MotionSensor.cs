using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Detects the player moving above a speed threshold within range.</summary>
[DisallowMultipleComponent]
public sealed class MotionSensor : SensorBase
{
    [SerializeField, Min(0f)] private float minimumSpeed = 0.4f;
    [SerializeField] private bool ignoreCrouchedPlayer = true;

    protected override bool EvaluateSensor()
    {
        PlayerMovement movement = FindPlayerInRange(out _);
        if (movement == null)
            return false;
        if (ignoreCrouchedPlayer)
        {
            PlayerCrouch crouch = movement.GetComponent<PlayerCrouch>();
            if (crouch != null && crouch.IsCrouching)
                return false;
        }
        return movement.PlanarSpeed >= minimumSpeed;
    }
}}
