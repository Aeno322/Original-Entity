using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Crate/container interaction that transfers items between world storage and inventory.</summary>
[DisallowMultipleComponent]
public sealed class ContainerInteractable : MonoBehaviour, IInteractable
{
    [SerializeField] private string displayName = "Contenedor";
    [SerializeField] private StorageContainer storage;
    [SerializeField] private Transform lid;
    [SerializeField] private float lidOpenAngle = 95f;
    [SerializeField] private float lidSpeed = 180f;

    private bool _open;
    private Quaternion _closed;
    private Quaternion _opened;

    public string DisplayName => displayName;
    public StorageContainer Storage => storage;

    private void Awake()
    {
        if (storage == null)
            storage = GetComponent<StorageContainer>();
        if (lid != null)
        {
            _closed = lid.localRotation;
            _opened = _closed * Quaternion.Euler(-lidOpenAngle, 0f, 0f);
        }
    }

    private void Update()
    {
        if (lid != null)
            lid.localRotation = Quaternion.RotateTowards(lid.localRotation, _open ? _opened : _closed,
                lidSpeed * Time.deltaTime);
    }

    public bool CanInteract(InteractionContext context) => true;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[]
        {
            new InteractionAction(_open ? InteractionType.Close : InteractionType.Open,
                _open ? "Cerrar contenedor" : "Abrir contenedor", "E")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        _open = !_open;
        GameplayEvents.RaiseNoise(transform.position, 0.4f, gameObject);
        if (_open && storage != null)
            GameplayEvents.RequestUi(GameplayPanel.Inventory, displayName, "Contenido", storage);
        return true;
    }
}}
