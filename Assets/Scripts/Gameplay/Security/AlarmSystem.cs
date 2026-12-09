using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Central alarm that reacts to any linked sensor and drives siren/strobe.</summary>
[DisallowMultipleComponent]
public sealed class AlarmSystem : MonoBehaviour, ISaveable
{
    [Header("Identity")]
    [SerializeField] private string alarmId = "alarm-main";
    [SerializeField] private string displayName = "Alarma";

    [Header("Sensors")]
    [Tooltip("Empty = react to every sensor in the scene.")]
    [SerializeField] private List<string> linkedSensorIds = new List<string>();

    [Header("Output")]
    [SerializeField] private AudioSource sirenSource;
    [SerializeField] private AudioClip sirenClip;
    [SerializeField] private Light[] strobeLights;
    [SerializeField] private Color strobeColor = new Color(1f, 0.1f, 0.05f);

    [Header("Behaviour")]
    [SerializeField] private bool armed = true;
    [SerializeField, Min(0f)] private float autoSilenceAfter;
    [SerializeField] private bool requiresPower = true;
    [SerializeField] private bool powered = true;

    private bool _active;
    private float _activeSince;
    private UniqueId _uniqueId;

    public string AlarmId => string.IsNullOrWhiteSpace(alarmId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : alarmId;
    public string DisplayName => displayName;
    public bool IsActive => _active;
    public bool IsArmed => armed;
    public bool IsPowered => powered;
    public string SaveId => "alarm:" + AlarmId;

    public event Action<bool> StateChanged;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
        if (sirenSource != null)
            sirenSource.playOnAwake = false;
    }

    private void OnEnable()
    {
        SaveManager.Register(this);
        GameplayEvents.SensorTriggered += OnSensorTriggered;
        GameplayEvents.CircuitPowerChanged += OnCircuitPower;
    }

    private void OnDisable()
    {
        SaveManager.Unregister(this);
        GameplayEvents.SensorTriggered -= OnSensorTriggered;
        GameplayEvents.CircuitPowerChanged -= OnCircuitPower;
        StopOutput();
    }

    private void Start()
    {
        if (requiresPower && PowerManager.Instance != null)
            powered = PowerManager.Instance.IsCircuitPowered("security");
    }

    private void Update()
    {
        if (!_active)
            return;
        if (autoSilenceAfter > 0f && Time.time - _activeSince >= autoSilenceAfter)
            Deactivate();

        if (strobeLights != null)
        {
            bool blink = Mathf.Repeat(Time.time * 3f, 1f) > 0.5f;
            for (int i = 0; i < strobeLights.Length; i++)
            {
                if (strobeLights[i] == null)
                    continue;
                strobeLights[i].enabled = blink;
                strobeLights[i].color = strobeColor;
                strobeLights[i].intensity = blink ? 4f : 0f;
            }
        }
    }

    private void OnSensorTriggered(string sensorId)
    {
        if (!armed || _active || !powered)
            return;
        if (linkedSensorIds.Count > 0 && !linkedSensorIds.Contains(sensorId))
            return;
        Activate(sensorId);
    }

    private void OnCircuitPower(string id, bool state)
    {
        if (requiresPower && id == "security")
        {
            powered = state;
            if (!powered && _active)
                Deactivate();
        }
    }

    public void Activate(string source = null)
    {
        if (_active)
            return;
        _active = true;
        _activeSince = Time.time;
        PlayOutput();
        StateChanged?.Invoke(true);
        GameplayEvents.RaiseAlarm(true);
        GameplayEvents.Message(displayName + " activada" + (source != null ? " (" + source + ")" : ""));
    }

    public void Deactivate()
    {
        if (!_active)
            return;
        _active = false;
        StopOutput();
        StateChanged?.Invoke(false);
        GameplayEvents.RaiseAlarm(false);
    }

    public void SetArmed(bool value)
    {
        armed = value;
        if (!armed)
            Deactivate();
    }

    public void ToggleArmed() => SetArmed(!armed);

    private void PlayOutput()
    {
        if (sirenSource != null && sirenClip != null)
        {
            sirenSource.clip = sirenClip;
            sirenSource.loop = true;
            sirenSource.spatialBlend = 1f;
            sirenSource.Play();
        }
    }

    private void StopOutput()
    {
        if (sirenSource != null)
            sirenSource.Stop();
        if (strobeLights != null)
        {
            for (int i = 0; i < strobeLights.Length; i++)
            {
                if (strobeLights[i] != null)
                    strobeLights[i].enabled = false;
            }
        }
    }

    public string CaptureState() => JsonUtility.ToJson(new State { armed = armed, active = _active });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        armed = state.armed;
        if (state.active)
            Activate();
        else
            Deactivate();
    }

    [Serializable]
    private sealed class State
    {
        public bool armed;
        public bool active;
    }
}}
