using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Flashlight with battery drain, flicker, a real URP spot light and a clear
/// no-battery state. The light is aligned to the view because the device is
/// equipped under the player camera; it casts shadows so it never bleeds through
/// walls.
/// </summary>
[DisallowMultipleComponent]
public sealed class Flashlight : PortableDevice
{
    [Header("Light")]
    [SerializeField] private Light spotLight;
    [SerializeField, Min(0f)] private float lightIntensity = 5.5f;
    [SerializeField, Min(1f)] private float lightRange = 14f;
    [SerializeField, Range(15f, 90f)] private float lightAngle = 55f;
    [SerializeField, Range(0f, 89f)] private float innerSpotAngle = 30f;
    [SerializeField, Min(0f)] private float lowBatteryFlicker = 0.6f;
    [SerializeField, Min(0.01f)] private float transitionDuration = 0.18f;
    [SerializeField] private bool castShadows = true;
    [SerializeField] private bool alignLightToView = true;
    [SerializeField] private AudioClip toggleClip;

    private float _seed;
    private float _currentIntensity;
    private AudioSource _audioSource;
    private bool _readyForAudio;
    private Camera _viewCamera;

    protected override void Awake()
    {
        _seed = Random.Range(0f, 100f);
        _audioSource = GetComponent<AudioSource>();
        if (_audioSource == null)
            _audioSource = gameObject.AddComponent<AudioSource>();
        _audioSource.spatialBlend = 1f;
        _audioSource.playOnAwake = false;

        if (spotLight == null)
            spotLight = GetComponentInChildren<Light>(true);
        if (spotLight == null)
            spotLight = CreateSpotLight();

        ApplyLightConfiguration();
        if (toggleClip == null)
            toggleClip = Resources.Load<AudioClip>("Audio/flashlight");

        base.Awake();
        _readyForAudio = true;
    }

    private void LateUpdate()
    {
        if (!alignLightToView || spotLight == null)
            return;

        if (_viewCamera == null)
            _viewCamera = GetComponentInParent<Camera>();

        if (_viewCamera != null)
        {
            // The light normally lives under the camera already. Only force the
            // world rotation when a prop/parent has detached it, which keeps the
            // light beam exactly on the crosshair.
            if (!spotLight.transform.IsChildOf(_viewCamera.transform))
                spotLight.transform.rotation = _viewCamera.transform.rotation;
        }
    }

    protected override void Update()
    {
        base.Update();
        if (spotLight != null)
        {
            float flicker = 0f;
            if (_on && BatteryNormalized < 0.25f)
                flicker = (Mathf.PerlinNoise(_seed, Time.time * 11f) * 2f - 1f) * lowBatteryFlicker;
            float target = _on ? Mathf.Max(0f, lightIntensity + flicker) : 0f;
            float intensityStep = Mathf.Max(0.01f, lightIntensity) * Time.deltaTime /
                                  Mathf.Max(0.01f, transitionDuration);
            _currentIntensity = Mathf.MoveTowards(_currentIntensity, target, intensityStep);
            spotLight.intensity = _currentIntensity;
            spotLight.enabled = _on || _currentIntensity > 0.01f;
        }
    }

    protected override void ApplyState(bool on)
    {
        if (spotLight != null)
        {
            spotLight.gameObject.SetActive(true);
            ApplyLightConfiguration();
            spotLight.enabled = on || _currentIntensity > 0.01f;
        }
        if (_readyForAudio && toggleClip != null && _audioSource != null)
        {
            _audioSource.pitch = on ? 1f : 0.84f;
            _audioSource.PlayOneShot(toggleClip, 0.65f);
        }
        GameplayEvents.RaiseDevicePower(deviceName, on);
    }

    private void ApplyLightConfiguration()
    {
        if (spotLight == null)
            return;

        spotLight.type = LightType.Spot;
        spotLight.range = lightRange;
        spotLight.spotAngle = lightAngle;
        spotLight.innerSpotAngle = Mathf.Clamp(innerSpotAngle, 1f, lightAngle - 1f);
        spotLight.intensity = _currentIntensity;
        spotLight.color = new Color(1f, 0.96f, 0.88f);
        spotLight.shadows = castShadows ? LightShadows.Soft : LightShadows.None;
        spotLight.shadowStrength = 0.9f;
        spotLight.shadowBias = 0.03f;
        spotLight.shadowNormalBias = 0.25f;
        spotLight.renderMode = LightRenderMode.Auto;
        spotLight.cullingMask = ~0;
    }

    private Light CreateSpotLight()
    {
        GameObject lightObject = new GameObject("FlashlightSpot");
        lightObject.transform.SetParent(transform, false);
        lightObject.transform.localPosition = new Vector3(0f, -0.08f, 0.3f);
        lightObject.transform.localRotation = Quaternion.identity;
        Light light = lightObject.AddComponent<Light>();
        light.type = LightType.Spot;
        return light;
    }

    public void Configure(Light light, float maxBatteryCharge)
    {
        spotLight = light;
        _currentIntensity = 0f;
        maxBattery = Mathf.Max(1f, maxBatteryCharge);
        battery = maxBattery;
        ApplyLightConfiguration();
        _on = false;
        ApplyState(false);
    }

    public void ConfigureAudio(AudioClip clip) => toggleClip = clip;

    public void ConfigureLight(float intensity, float range, float angle, bool shadows)
    {
        lightIntensity = Mathf.Max(0f, intensity);
        lightRange = Mathf.Max(1f, range);
        lightAngle = Mathf.Clamp(angle, 15f, 90f);
        castShadows = shadows;
        ApplyLightConfiguration();
    }
}}
