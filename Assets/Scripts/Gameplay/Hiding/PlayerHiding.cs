using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Player-side hiding state. Movement is disabled but look remains available,
/// the body is anchored to the spot and AI visibility is broadcast by events.
/// </summary>
[DefaultExecutionOrder(-45)]
[DisallowMultipleComponent]
public sealed class PlayerHiding : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private PlayerContext player;
    [SerializeField] private PlayerInputHandler input;
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerJump jump;
    [SerializeField] private PlayerCrouch crouch;
    [SerializeField] private PlayerPhysics physics;
    [SerializeField] private Transform cameraPivot;

    private Vector3 _originalPosition;
    private Quaternion _originalRotation;
    private bool _hidden;
    private HidingSpot _currentSpot;

    public bool IsHidden => _hidden;
    public HidingSpot CurrentSpot => _currentSpot;
    public float VisibilityFactor => _hidden && _currentSpot != null ? _currentSpot.VisibilityFactor : 1f;

    private void Awake()
    {
        if (player == null)
            player = GetComponent<PlayerContext>();
        if (input == null)
            input = GetComponent<PlayerInputHandler>();
        if (movement == null)
            movement = GetComponent<PlayerMovement>();
        if (jump == null)
            jump = GetComponent<PlayerJump>();
        if (crouch == null)
            crouch = GetComponent<PlayerCrouch>();
        if (physics == null)
            physics = GetComponent<PlayerPhysics>();
        if (cameraPivot == null)
        {
            Camera camera = player != null ? player.Camera : GetComponentInChildren<Camera>();
            if (camera != null)
                cameraPivot = camera.transform;
        }
    }

    private void Update()
    {
        if (!_hidden)
            return;

        if (input != null && input.ConsumeInteractPressed())
        {
            Exit();
            return;
        }

        if (input != null && input.ConsumePausePressed())
            Exit();
    }

    public bool Enter(HidingSpot spot)
    {
        if (_hidden || spot == null)
            return false;
        if (!spot.TryOccupy())
        {
            GameplayEvents.Message("El escondite está ocupado");
            return false;
        }

        _originalPosition = transform.position;
        _originalRotation = transform.rotation;
        _hidden = true;
        _currentSpot = spot;

        if (movement != null) movement.enabled = false;
        if (jump != null) jump.enabled = false;
        if (crouch != null) crouch.enabled = false;
        if (physics != null)
        {
            physics.Teleport(spot.HidePosition);
            physics.SetExternalMotion(Vector3.zero);
        }
        transform.rotation = spot.HideRotation;

        GameplayEvents.RaisePlayerHidden(true);
        GameplayEvents.RaiseNoise(transform.position, 0.25f, gameObject);
        GameplayEvents.Message("Oculto. Pulsa E para salir.");
        return true;
    }

    public void Exit()
    {
        if (!_hidden)
            return;

        HidingSpot spot = _currentSpot;
        _hidden = false;
        _currentSpot = null;

        if (physics != null)
        {
            physics.ClearExternalMotion(Vector3.zero);
            Vector3 exitPosition = spot != null && spot.ExitPoint != null && !spot.AllowExitAnywhere
                ? spot.ExitPoint.position
                : _originalPosition;
            physics.Teleport(exitPosition);
        }
        transform.rotation = _originalRotation;

        if (movement != null) movement.enabled = true;
        if (jump != null) jump.enabled = true;
        if (crouch != null) crouch.enabled = true;

        spot?.Release();
        GameplayEvents.RaisePlayerHidden(false);
        GameplayEvents.Message("Has salido del escondite");
    }

    private void OnDisable()
    {
        if (_hidden)
            Exit();
    }
}}
