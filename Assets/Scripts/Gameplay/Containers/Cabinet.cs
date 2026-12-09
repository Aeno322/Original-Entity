using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Double-door cabinet that can expose storage and a hiding place.</summary>
[DisallowMultipleComponent]
public sealed class Cabinet : MonoBehaviour, IInteractable, ISaveable
{
    [SerializeField] private string displayName = "Armario";
    [SerializeField] private Transform leftDoor;
    [SerializeField] private Transform rightDoor;
    [SerializeField] private float openAngle = 100f;
    [SerializeField, Min(0.1f)] private float speed = 160f;
    [SerializeField] private bool startsOpen;
    [SerializeField] private StorageContainer storage;
    [SerializeField] private HidingSpot hidingSpot;

    private Quaternion _leftClosed;
    private Quaternion _rightClosed;
    private Quaternion _leftOpen;
    private Quaternion _rightOpen;
    private bool _open;
    private UniqueId _uniqueId;

    public string DisplayName => displayName;
    public bool IsOpen => _open;
    public StorageContainer Storage => storage;
    public HidingSpot HidingSpot => hidingSpot;
    public string SaveId => _uniqueId != null ? "cabinet:" + _uniqueId.Id : "cabinet:" + name;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (storage == null)
            storage = GetComponentInChildren<StorageContainer>();
        if (hidingSpot == null)
            hidingSpot = GetComponentInChildren<HidingSpot>();
        if (leftDoor != null)
        {
            _leftClosed = leftDoor.localRotation;
            _leftOpen = _leftClosed * Quaternion.Euler(0f, -openAngle, 0f);
        }
        if (rightDoor != null)
        {
            _rightClosed = rightDoor.localRotation;
            _rightOpen = _rightClosed * Quaternion.Euler(0f, openAngle, 0f);
        }
        _open = startsOpen;
        ApplyInstant(_open);
    }

    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    private void Update()
    {
        Quaternion leftTarget = _open ? _leftOpen : _leftClosed;
        Quaternion rightTarget = _open ? _rightOpen : _rightClosed;
        if (leftDoor != null)
            leftDoor.localRotation = Quaternion.RotateTowards(leftDoor.localRotation, leftTarget, speed * Time.deltaTime);
        if (rightDoor != null)
            rightDoor.localRotation = Quaternion.RotateTowards(rightDoor.localRotation, rightTarget, speed * Time.deltaTime);
    }

    public bool CanInteract(InteractionContext context) => true;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[]
        {
            new InteractionAction(_open ? InteractionType.Close : InteractionType.Open,
                _open ? "Cerrar armario" : "Abrir armario", "E"),
            new InteractionAction(InteractionType.Extract, "Registrar contenido", "X",
                _open && storage != null)
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (type == InteractionType.Extract)
        {
            if (storage != null)
                GameplayEvents.RequestUi(GameplayPanel.Inventory, displayName, "Contenido", storage);
            return true;
        }

        _open = !_open;
        GameplayEvents.RaiseNoise(transform.position, 0.5f, gameObject);
        if (_open && storage != null && storage.Contents.Count > 0)
        {
            GameplayEvents.RequestUi(GameplayPanel.Inventory, displayName, "Contenido del armario", storage);
        }
        return true;
    }

    private void ApplyInstant(bool open)
    {
        if (leftDoor != null)
            leftDoor.localRotation = open ? _leftOpen : _leftClosed;
        if (rightDoor != null)
            rightDoor.localRotation = open ? _rightOpen : _rightClosed;
    }

    public string CaptureState() => JsonUtility.ToJson(new State { open = _open });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        _open = state.open;
        ApplyInstant(_open);
    }

    [Serializable]
    private sealed class State
    {
        public bool open;
    }
}}
