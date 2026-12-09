using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Base sensor: power dependency, configurable range, cooldown, auto reset and
/// detection hook. Subclasses decide what "detected" means.
/// </summary>
[DisallowMultipleComponent]
public abstract class SensorBase : MonoBehaviour, ISaveable
{
    [Header("Identity")]
    [SerializeField] protected string sensorId;
    [SerializeField] protected string displayName = "Sensor";

    [Header("Power")]
    [SerializeField] protected string circuitId = "security";
    [SerializeField] protected bool requiresPower = true;
    [SerializeField] protected bool powered;

    [Header("Detection")]
    [SerializeField, Min(0f)] protected float range = 5f;
    [SerializeField] protected LayerMask detectionMask = ~0;
    [SerializeField] protected bool requireLineOfSight;
    [SerializeField, Min(0.02f)] protected float scanInterval = 0.15f;
    [SerializeField, Min(0f)] protected float triggerCooldown = 2f;
    [SerializeField, Min(0f)] protected float autoResetDelay;

    [Header("State")]
    [SerializeField] protected bool sensorEnabled = true;
    [SerializeField] protected bool startsPowered;

    protected bool _detected;
    protected float _lastTriggerTime = -100f;
    protected float _lastScanTime;
    private UniqueId _uniqueId;

    public string SensorId => string.IsNullOrWhiteSpace(sensorId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : sensorId;
    public string DisplayName => displayName;
    public bool IsPowered => powered;
    public bool IsDetected => _detected;
    public bool IsEnabled => sensorEnabled;
    public string SaveId => "sensor:" + SensorId;

    public event Action<SensorBase> Triggered;
    public event Action<SensorBase> Reset;

    protected virtual void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        powered = !requiresPower || startsPowered;
    }

    protected virtual void OnEnable()
    {
        SaveManager.Register(this);
        GameplayEvents.CircuitPowerChanged += OnCircuitPower;
    }

    protected virtual void OnDisable()
    {
        SaveManager.Unregister(this);
        GameplayEvents.CircuitPowerChanged -= OnCircuitPower;
    }

    protected virtual void Start()
    {
        if (requiresPower && PowerManager.Instance != null)
            powered = PowerManager.Instance.IsCircuitPowered(circuitId);
        else
            powered = !requiresPower || startsPowered;
    }

    protected virtual void Update()
    {
        if (Time.time - _lastScanTime < scanInterval)
            return;
        _lastScanTime = Time.time;

        bool now = sensorEnabled && powered && EvaluateSensor();
        if (now)
        {
            _detected = true;
            if (Time.time - _lastTriggerTime >= triggerCooldown)
            {
                _lastTriggerTime = Time.time;
                OnDetected();
            }
            if (autoResetDelay > 0f)
            {
                CancelInvoke(nameof(ResetDetection));
                Invoke(nameof(ResetDetection), autoResetDelay);
            }
        }
        else if (autoResetDelay <= 0f && _detected)
        {
            ResetDetection();
        }
    }

    protected abstract bool EvaluateSensor();

    protected virtual void OnDetected()
    {
        Triggered?.Invoke(this);
        GameplayEvents.RaiseSensor(SensorId);
        GameplayEvents.RaiseNoise(transform.position, 0.5f, gameObject);
    }

    protected void ResetDetection()
    {
        if (!_detected)
            return;
        _detected = false;
        Reset?.Invoke(this);
    }

    public void SetEnabled(bool value)
    {
        sensorEnabled = value;
        if (!value)
            ResetDetection();
    }

    public void SetPowered(bool value)
    {
        if (powered == value)
            return;
        powered = value;
        if (!powered)
            ResetDetection();
    }

    private void OnCircuitPower(string id, bool state)
    {
        if (id == circuitId)
            SetPowered(state);
    }

    protected PlayerMovement FindPlayerInRange(out float distance)
    {
        PlayerContext player = PlayerContext.Instance;
        distance = float.MaxValue;
        if (player == null || !player.gameObject.activeInHierarchy)
            return null;

        Vector3 target = player.transform.position + Vector3.up;
        distance = Vector3.Distance(transform.position, target);
        if (distance > range)
            return null;

        if (requireLineOfSight)
        {
            Vector3 origin = transform.position + Vector3.up * 0.2f;
            if (Physics.Raycast(origin, (target - origin).normalized, out RaycastHit hit,
                    distance, detectionMask, QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(player.transform) && hit.transform != player.transform)
                    return null;
            }
        }

        return player.GetComponent<PlayerMovement>();
    }

    public virtual string CaptureState() => JsonUtility.ToJson(new State { enabled = sensorEnabled });
    public virtual void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state != null)
            sensorEnabled = state.enabled;
    }

    [Serializable]
    protected sealed class State
    {
        public bool enabled;
    }
}}
