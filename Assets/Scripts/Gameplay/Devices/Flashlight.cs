using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Flashlight with battery drain, flicker and a clear no-battery state.</summary>
[DisallowMultipleComponent]
public sealed class Flashlight : PortableDevice
{
    [Header("Light")]
    [SerializeField] private Light spotLight;
    [SerializeField, Min(0f)] private float lightIntensity = 3.2f;
    [SerializeField, Min(0f)] private float lowBatteryFlicker = 0.6f;

    private float _seed;

    protected override void Awake()
    {
        _seed = Random.Range(0f, 100f);
        if (spotLight == null)
            spotLight = GetComponentInChildren<Light>();
        if (spotLight != null)
        {
            spotLight.type = LightType.Spot;
            spotLight.range = Mathf.Max(30f, spotLight.range);
            spotLight.spotAngle = Mathf.Max(75f, spotLight.spotAngle);
            spotLight.intensity = lightIntensity;
        }
        base.Awake();
    }

    protected override void Update()
    {
        base.Update();
        if (_on && spotLight != null)
        {
            float flicker = 0f;
            if (BatteryNormalized < 0.25f)
                flicker = (Mathf.PerlinNoise(_seed, Time.time * 11f) * 2f - 1f) * lowBatteryFlicker;
            spotLight.intensity = Mathf.Max(0f, lightIntensity + flicker);
        }
    }

    protected override void ApplyState(bool on)
    {
        if (spotLight != null)
        {
            spotLight.gameObject.SetActive(true);
            spotLight.type = LightType.Spot;
            spotLight.range = Mathf.Max(30f, spotLight.range);
            spotLight.spotAngle = Mathf.Max(75f, spotLight.spotAngle);
            spotLight.enabled = on;
            spotLight.intensity = on ? lightIntensity : 0f;
        }
        GameplayEvents.RaiseDevicePower(deviceName, on);
    }

    public void Configure(Light light, float maxBatteryCharge)
    {
        spotLight = light;
        maxBattery = Mathf.Max(1f, maxBatteryCharge);
        battery = maxBattery;
        if (spotLight != null)
        {
            spotLight.type = LightType.Spot;
            spotLight.range = 30f;
            spotLight.spotAngle = 75f;
            spotLight.intensity = lightIntensity;
        }
        _on = false;
        ApplyState(false);
    }
}}
