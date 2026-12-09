using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Generic light controller: supports intensity, colour, off state, flicker,
/// sensor activation and power cuts. One component drives any number of Light
/// references, so new fixtures are configured from the Inspector.
/// </summary>
[DisallowMultipleComponent]
public sealed class PoweredLight : PoweredDevice
{
    [Header("Lights")]
    [SerializeField] private Light[] targetLights;
    [SerializeField] private LightProfile profile;

    [Header("Flicker")]
    [SerializeField] private bool enableFlicker = true;
    [SerializeField] private bool invertWhenPowered;

    [Header("Sensor Activation")]
    [Tooltip("When set, the light only turns on for sensorTriggerDuration after this sensor fires.")]
    [SerializeField] private string sensorId;
    [SerializeField] private bool useSensorActivation;
    [SerializeField, Min(0.1f)] private float sensorTriggerDuration = 6f;

    private float _sensorUntil = -1f;
    private float _flickerSeed;
    private float _poweredAt;

    protected override void Awake()
    {
        base.Awake();
        _flickerSeed = Random.Range(0f, 100f);
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        GameplayEvents.SensorTriggered += OnSensorTriggered;
        ApplyVisual(force: true);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        GameplayEvents.SensorTriggered -= OnSensorTriggered;
    }

    private void Update()
    {
        if (!enableFlicker)
            return;
        ApplyVisual(force: false);
    }

    protected override void OnPowerChanged(bool powered, bool stateChanged)
    {
        if (stateChanged)
            _poweredAt = Time.time;
        ApplyVisual(force: true);
    }

    private void OnSensorTriggered(string id)
    {
        if (useSensorActivation && id == sensorId)
            _sensorUntil = Time.time + sensorTriggerDuration;
    }

    private void ApplyVisual(bool force)
    {
        if (targetLights == null)
            return;

        bool requestedOn = _powered;
        if (invertWhenPowered)
            requestedOn = !requestedOn;

        bool sensorOn = !useSensorActivation || Time.time < _sensorUntil;
        bool on = requestedOn && sensorOn;

        float intensityOn = profile != null ? profile.OnIntensity : 2f;
        float intensityOff = profile != null ? profile.OffIntensity : 0f;
        Color colorOn = profile != null ? profile.OnColor : Color.white;
        Color colorOff = profile != null ? profile.OffColor : Color.black;

        float flicker = 0f;
        bool shouldFlicker = enableFlicker &&
                             (profile == null || profile.FlickerWhenPowered || on);
        if (shouldFlicker)
        {
            float speed = profile != null ? profile.FlickerSpeed : 9f;
            float amount = profile != null ? profile.FlickerIntensity : 0.3f;
            float noise = Mathf.PerlinNoise(_flickerSeed, Time.time * speed) * 2f - 1f;
            float powerOn = Time.time - _poweredAt < 0.35f ? 0.5f : 0f;
            flicker = (noise * 0.6f + powerOn) * amount;
        }

        for (int i = 0; i < targetLights.Length; i++)
        {
            Light target = targetLights[i];
            if (target == null)
                continue;
            target.enabled = on;
            target.color = on ? colorOn : colorOff;
            target.intensity = on ? Mathf.Max(0.01f, intensityOn + flicker) : intensityOff;
        }
    }

    public void Configure(Light[] lights, LightProfile lightProfile, string circuit)
    {
        targetLights = lights;
        profile = lightProfile;
        circuitId = circuit;
    }
}}
