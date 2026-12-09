using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Server rack exposing service availability and connected devices.</summary>
[DisallowMultipleComponent]
public sealed class ServerRack : MonoBehaviour, IInteractable, ISaveable
{
    [SerializeField] private string serverId = "server-01";
    [SerializeField] private string displayName = "Servidor";
    [SerializeField] private bool active = true;
    [SerializeField] private bool powered;
    [SerializeField] private List<string> services = new List<string>();
    [SerializeField] private List<string> connectedDevices = new List<string>();

    private UniqueId _uniqueId;

    public string ServerId => string.IsNullOrWhiteSpace(serverId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : serverId;
    public string DisplayName => displayName;
    public bool IsActive => active && powered;
    public bool IsPowered => powered;
    public IReadOnlyList<string> Services => services;
    public string SaveId => "server:" + ServerId;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (string.IsNullOrWhiteSpace(serverId))
            serverId = "server-01";
    }

    private void OnEnable()
    {
        SaveManager.Register(this);
        GameplayEvents.CircuitPowerChanged += OnPower;
    }

    private void OnDisable()
    {
        SaveManager.Unregister(this);
        GameplayEvents.CircuitPowerChanged -= OnPower;
    }

    private void Start()
    {
        if (PowerManager.Instance != null)
            powered = PowerManager.Instance.IsCircuitPowered("main");
    }

    private void OnPower(string id, bool state) => powered = state;

    public bool CanInteract(InteractionContext context) => true;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[]
        {
            new InteractionAction(active ? InteractionType.Deactivate : InteractionType.Activate,
                active ? "Apagar servidor" : "Encender servidor", "E")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        active = !active;
        GameplayEvents.Message(displayName + (active ? ": activo" : ": apagado"));
        return true;
    }

    public bool IsServiceAvailable(string service) =>
        IsActive && services.Contains(service);

    public void DisconnectDevice(string deviceId) => connectedDevices.Remove(deviceId);
    public void ConnectDevice(string deviceId)
    {
        if (!connectedDevices.Contains(deviceId))
            connectedDevices.Add(deviceId);
    }

    public string CaptureState() => JsonUtility.ToJson(new State { active = active });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state != null)
            active = state.active;
    }

    [Serializable]
    private sealed class State
    {
        public bool active;
    }
}}
