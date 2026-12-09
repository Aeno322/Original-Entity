using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Base class for devices fed by a circuit. It subscribes to the global circuit
/// event and exposes a single overridable reaction hook.
/// </summary>
[DisallowMultipleComponent]
public abstract class PoweredDevice : MonoBehaviour, IPowerConsumer, ISaveable
{
    [Header("Power")]
    [SerializeField] protected string circuitId = "main";
    [SerializeField] protected bool requiresPower = true;
    [SerializeField] protected bool startsPowered;
    [SerializeField] protected bool invertPower;

    protected bool _powered;
    private UniqueId _uniqueId;

    public string ConsumerId => _uniqueId != null ? _uniqueId.Id : name;
    public bool IsPowered => _powered;
    public string SaveId => "device:" + ConsumerId;
    public string CircuitId => circuitId;

    protected virtual void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        _powered = !requiresPower || startsPowered;
    }

    protected virtual void OnEnable()
    {
        SaveManager.Register(this);
        GameplayEvents.CircuitPowerChanged += OnCircuitPowerChanged;
        if (requiresPower && PowerManager.Instance != null)
            SetPowered(PowerManager.Instance.IsCircuitPowered(circuitId));
        else
            SetPowered(_powered);
    }

    protected virtual void OnDisable()
    {
        SaveManager.Unregister(this);
        GameplayEvents.CircuitPowerChanged -= OnCircuitPowerChanged;
    }

    public void SetPowered(bool powered)
    {
        bool effective = invertPower ? !powered : powered;
        if (_powered == effective)
        {
            OnPowerChanged(effective, false);
            return;
        }

        _powered = effective;
        OnPowerChanged(effective, true);
        GameplayEvents.RaiseDevicePower(ConsumerId, effective);
    }

    protected abstract void OnPowerChanged(bool powered, bool stateChanged);

    protected virtual void OnCircuitPowerChanged(string changedCircuitId, bool powered)
    {
        if (changedCircuitId == circuitId)
            SetPowered(powered);
    }

    protected void RequestDeviceState(bool powered)
    {
        SetPowered(powered);
    }

    public virtual string CaptureState() => JsonUtility.ToJson(new State { powered = _powered });

    public virtual void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state != null && !requiresPower)
            SetPowered(state.powered);
    }

    [System.Serializable]
    protected sealed class State
    {
        public bool powered;
    }
}}
