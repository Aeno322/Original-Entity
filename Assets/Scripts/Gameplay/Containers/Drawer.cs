using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Sliding drawer with travel limits, obstacle check and storage.</summary>
[DisallowMultipleComponent]
public sealed class Drawer : MonoBehaviour, IInteractable, ISaveable
{
    [SerializeField] private string displayName = "Cajón";
    [SerializeField] private Transform movingPart;
    [SerializeField] private Vector3 localAxis = Vector3.forward;
    [SerializeField, Min(0.01f)] private float travel = 0.55f;
    [SerializeField, Min(0.05f)] private float speed = 1.4f;
    [SerializeField] private bool startsOpen;
    [SerializeField] private StorageContainer storage;
    [SerializeField] private LayerMask obstacleMask = ~0;

    private Vector3 _closed;
    private Vector3 _open;
    private bool _isOpen;
    private UniqueId _uniqueId;

    public string DisplayName => displayName;
    public bool IsOpen => _isOpen;
    public StorageContainer Storage => storage;
    public string SaveId => _uniqueId != null ? "drawer:" + _uniqueId.Id : "drawer:" + name;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (movingPart == null)
            movingPart = transform;
        if (storage == null)
            storage = GetComponent<StorageContainer>();
        _closed = movingPart.localPosition;
        _open = _closed + (localAxis.sqrMagnitude > 0.001f ? localAxis.normalized : Vector3.forward) * travel;
        _isOpen = startsOpen;
        if (_isOpen)
            movingPart.localPosition = _open;
    }

    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    private void Update()
    {
        if (movingPart == null)
            return;
        Vector3 target = _isOpen ? _open : _closed;
        movingPart.localPosition = Vector3.MoveTowards(movingPart.localPosition, target, speed * Time.deltaTime);
    }

    public bool CanInteract(InteractionContext context) => true;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        if (_isOpen)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Close, "Cerrar cajón", "E"),
                new InteractionAction(InteractionType.Extract, "Registrar contenido", "X",
                    storage != null)
            };
        }
        return new[] { new InteractionAction(InteractionType.Open, "Abrir cajón", "E") };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        switch (type)
        {
            case InteractionType.Open:
                if (Physics.CheckBox(_open, Vector3.one * 0.05f, transform.rotation, obstacleMask,
                        QueryTriggerInteraction.Ignore))
                    return false;
                _isOpen = true;
                GameplayEvents.RaiseNoise(transform.position, 0.35f, gameObject);
                if (storage != null && storage.Contents.Count > 0 && context?.Actor != null)
                {
                    GameplayEvents.RequestUi(GameplayPanel.Inventory, displayName,
                        "Contenido del cajón", storage);
                }
                return true;
            case InteractionType.Close:
                _isOpen = false;
                return true;
            case InteractionType.Extract:
                if (storage != null)
                    GameplayEvents.RequestUi(GameplayPanel.Inventory, displayName, "Contenido", storage);
                return true;
            default:
                return false;
        }
    }

    public string CaptureState() => JsonUtility.ToJson(new State { open = _isOpen });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        _isOpen = state.open;
        movingPart.localPosition = _isOpen ? _open : _closed;
    }

    [Serializable]
    private sealed class State
    {
        public bool open;
    }
}}
