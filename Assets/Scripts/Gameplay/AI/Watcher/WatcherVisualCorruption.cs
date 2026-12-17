using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Non-destructive URP visual corruption driver for ENTITY 01 — THE WATCHER.
    /// Creates a runtime-only global Volume (priority = 10) with ChromaticAberration,
    /// Vignette (#101315), and FilmGrain overrides. Never mutates base VolumeProfile assets.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherVisualCorruption : MonoBehaviour
    {
        private static readonly Color VignetteColor = new Color(0.0627f, 0.0745f, 0.0824f, 1f); // #101315

        [Header("References")]
        [SerializeField] private WatcherController watcher;

        [Header("Smoothing")]
        [SerializeField, Min(0.1f)] private float riseSpeed = 6.0f;
        [SerializeField, Min(0.1f)] private float recoverSpeed = 3.0f;
        [SerializeField] private float volumePriority = 10f;

        private GameObject _volumeObject;
        private Volume _runtimeVolume;
        private VolumeProfile _runtimeProfile;
        private ChromaticAberration _chromaticAberration;
        private Vignette _vignette;
        private FilmGrain _filmGrain;

        private float _currentCa;
        private float _currentVignette = 0.20f;
        private float _currentVignetteSmoothness = 0.45f;
        private float _currentGrain = 0.16f;

        private float _attackSpikeTimer;
        private float _scrapePulseTimer;
        private float _nextPeriodicShake;

        public Volume RuntimeVolume => _runtimeVolume;
        public VolumeProfile RuntimeProfile => _runtimeProfile;
        public float CurrentChromaticAberration => _currentCa;
        public float CurrentVignetteIntensity => _currentVignette;
        public float CurrentVignetteSmoothness => _currentVignetteSmoothness;
        public float CurrentFilmGrainIntensity => _currentGrain;

        private void Awake()
        {
            if (watcher == null)
                watcher = GetComponent<WatcherController>();
            if (watcher == null)
                watcher = FindAnyObjectByType<WatcherController>();
            EnsureRuntimeVolume();
        }

        private void OnEnable()
        {
            if (watcher != null)
            {
                watcher.OnWatcherAttackStarted += HandleAttackStarted;
                watcher.OnWatcherPlayerCaught += HandlePlayerCaught;
            }
        }

        private void OnDisable()
        {
            if (watcher != null)
            {
                watcher.OnWatcherAttackStarted -= HandleAttackStarted;
                watcher.OnWatcherPlayerCaught -= HandlePlayerCaught;
            }
        }

        private void OnDestroy()
        {
            if (_runtimeProfile != null)
            {
                if (Application.isPlaying) Destroy(_runtimeProfile);
                else DestroyImmediate(_runtimeProfile);
                _runtimeProfile = null;
            }
            if (_volumeObject != null)
            {
                if (Application.isPlaying) Destroy(_volumeObject);
                else DestroyImmediate(_volumeObject);
                _volumeObject = null;
            }
        }

        public void Configure(WatcherController targetWatcher)
        {
            if (watcher != null)
            {
                watcher.OnWatcherAttackStarted -= HandleAttackStarted;
                watcher.OnWatcherPlayerCaught -= HandlePlayerCaught;
            }
            watcher = targetWatcher;
            if (watcher != null && isActiveAndEnabled)
            {
                watcher.OnWatcherAttackStarted += HandleAttackStarted;
                watcher.OnWatcherPlayerCaught += HandlePlayerCaught;
            }
            EnsureRuntimeVolume();
        }

        private void Update()
        {
            TickCorruption(Time.deltaTime);
        }

        /// <summary>Advances visual corruption smoothing and updates runtime URP overrides.</summary>
        public void TickCorruption(float dt)
        {
            EnsureRuntimeVolume();
            if (dt < 0f) dt = 0f;

            if (_attackSpikeTimer > 0f) _attackSpikeTimer = Mathf.Max(0f, _attackSpikeTimer - dt);
            if (_scrapePulseTimer > 0f) _scrapePulseTimer = Mathf.Max(0f, _scrapePulseTimer - dt);

            EvaluateTargets(out float targetCa, out float targetVig, out float targetSmooth, out float targetGrain,
                out float shakeTrauma, out float shakeInterval);

            if (_attackSpikeTimer > 0f)
            {
                _currentCa = 1.0f;
                _currentVignette = 0.78f;
                _currentVignetteSmoothness = 0.25f;
                _currentGrain = 0.80f;
            }
            else
            {
                _currentCa = Smooth(_currentCa, targetCa, dt);
                _currentVignette = Smooth(_currentVignette, targetVig, dt);
                _currentVignetteSmoothness = Smooth(_currentVignetteSmoothness, targetSmooth, dt);
                _currentGrain = Smooth(_currentGrain, targetGrain, dt);
            }

            ApplyToVolume();

            if (shakeTrauma > 0f && shakeInterval > 0f && Time.time >= _nextPeriodicShake)
            {
                _nextPeriodicShake = Time.time + shakeInterval;
                GameplayEvents.RequestShake(shakeTrauma);
            }
        }

        public void TriggerAttackSpike()
        {
            _attackSpikeTimer = 0.35f;
            _currentCa = 1.0f;
            _currentVignette = 0.78f;
            _currentVignetteSmoothness = 0.25f;
            _currentGrain = 0.80f;
            ApplyToVolume();
            GameplayEvents.RequestShake(0.75f);
        }

        public void TriggerClosetScrapePulse()
        {
            _scrapePulseTimer = 0.40f;
            GameplayEvents.RequestShake(0.35f);
        }

        public void TriggerFootstepShake()
        {
            if (watcher == null) return;
            if (watcher.CurrentState == WatcherState.Chasing && watcher.DistanceToPlayer <= 8f)
                GameplayEvents.RequestShake(0.06f);
        }

        private void EvaluateTargets(
            out float ca, out float vig, out float smooth, out float grain,
            out float shakeTrauma, out float shakeInterval)
        {
            ca = 0.00f;
            vig = 0.20f;
            smooth = 0.45f;
            grain = 0.16f;
            shakeTrauma = 0f;
            shakeInterval = 0f;

            if (watcher == null) return;

            WatcherState state = watcher.CurrentState;
            float att = Mathf.Clamp01(watcher.AttentionLevel);

            if (state == WatcherState.Dormant && att <= 0.001f)
                return;

            // Piecewise linear interpolation along AttentionLevel anchors from Spec Section 3.2
            if (att <= 0.15f)
            {
                float t = att / 0.15f;
                ca = Mathf.Lerp(0.00f, 0.06f, t);
                vig = Mathf.Lerp(0.20f, 0.24f, t);
                smooth = Mathf.Lerp(0.45f, 0.44f, t);
                grain = Mathf.Lerp(0.16f, 0.20f, t);
            }
            else if (att <= 0.40f)
            {
                float t = (att - 0.15f) / 0.25f;
                ca = Mathf.Lerp(0.06f, 0.18f, t);
                vig = Mathf.Lerp(0.24f, 0.32f, t);
                smooth = Mathf.Lerp(0.44f, 0.42f, t);
                grain = Mathf.Lerp(0.20f, 0.28f, t);
                if (att >= 0.35f) { shakeTrauma = 0.05f; shakeInterval = 2.5f; }
            }
            else if (att <= 0.70f)
            {
                float t = (att - 0.40f) / 0.30f;
                ca = Mathf.Lerp(0.18f, 0.45f, t);
                vig = Mathf.Lerp(0.32f, 0.46f, t);
                smooth = Mathf.Lerp(0.42f, 0.38f, t);
                grain = Mathf.Lerp(0.28f, 0.44f, t);
                shakeTrauma = 0.05f; shakeInterval = 2.5f;
            }
            else if (att <= 0.90f)
            {
                float t = (att - 0.70f) / 0.20f;
                ca = Mathf.Lerp(0.45f, 0.72f, t);
                vig = Mathf.Lerp(0.46f, 0.56f, t);
                smooth = Mathf.Lerp(0.38f, 0.35f, t);
                grain = Mathf.Lerp(0.44f, 0.56f, t);
                shakeTrauma = 0.12f; shakeInterval = 1.2f;
            }
            else
            {
                float t = (att - 0.90f) / 0.10f;
                ca = Mathf.Lerp(0.72f, 0.85f, t);
                vig = Mathf.Lerp(0.56f, 0.58f, t);
                smooth = Mathf.Lerp(0.35f, 0.34f, t);
                grain = Mathf.Lerp(0.56f, 0.60f, t);
                shakeTrauma = 0.22f; shakeInterval = 0.8f;
            }

            // State-specific floor / climax overrides
            switch (state)
            {
                case WatcherState.Exposed:
                    ca = Mathf.Max(ca, 0.45f);
                    vig = Mathf.Max(vig, 0.46f);
                    smooth = Mathf.Min(smooth, 0.38f);
                    grain = Mathf.Max(grain, 0.44f);
                    shakeTrauma = Mathf.Max(shakeTrauma, 0.12f);
                    shakeInterval = 1.2f;
                    break;
                case WatcherState.Aggressive:
                    ca = Mathf.Max(ca, 0.72f);
                    vig = Mathf.Max(vig, 0.56f);
                    smooth = Mathf.Min(smooth, 0.35f);
                    grain = Mathf.Max(grain, 0.56f);
                    shakeTrauma = Mathf.Max(shakeTrauma, 0.22f);
                    shakeInterval = 0.8f;
                    break;
                case WatcherState.Chasing:
                    ca = Mathf.Max(ca, 0.55f);
                    if (att >= 0.7f) ca = Mathf.Max(ca, 0.85f);
                    vig = Mathf.Max(vig, 0.58f);
                    smooth = Mathf.Min(smooth, 0.34f);
                    grain = Mathf.Max(grain, 0.60f);
                    shakeTrauma = Mathf.Max(shakeTrauma, 0.25f);
                    shakeInterval = 0.75f;
                    break;
                case WatcherState.InspectingCloset:
                    ca = Mathf.Max(ca, 0.35f) + (_scrapePulseTimer > 0f ? 0.15f : 0f);
                    vig = Mathf.Max(vig, 0.65f);
                    smooth = Mathf.Min(smooth, 0.32f);
                    grain = Mathf.Max(grain, 0.48f);
                    break;
            }
        }

        private float Smooth(float current, float target, float dt)
        {
            if (dt <= 0f) return current;
            float speed = target > current ? riseSpeed : recoverSpeed;
            return Mathf.Lerp(current, target, 1f - Mathf.Exp(-speed * dt));
        }

        private void EnsureRuntimeVolume()
        {
            if (_runtimeVolume != null && _runtimeProfile != null) return;

            _volumeObject = new GameObject("Watcher_VisualCorruption_RuntimeVolume");
            _volumeObject.transform.SetParent(transform, false);
            _volumeObject.hideFlags = HideFlags.DontSave;

            _runtimeVolume = _volumeObject.AddComponent<Volume>();
            _runtimeVolume.isGlobal = true;
            _runtimeVolume.priority = volumePriority;
            _runtimeVolume.weight = 0f;

            _runtimeProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            _runtimeProfile.name = "Watcher_VisualCorruption_RuntimeProfile";
            _runtimeProfile.hideFlags = HideFlags.DontSave;

            _chromaticAberration = _runtimeProfile.Add<ChromaticAberration>(true);
            _chromaticAberration.intensity.overrideState = true;
            _chromaticAberration.intensity.value = 0f;

            _vignette = _runtimeProfile.Add<Vignette>(true);
            _vignette.color.overrideState = true;
            _vignette.color.value = VignetteColor;
            _vignette.intensity.overrideState = true;
            _vignette.intensity.value = 0.20f;
            _vignette.smoothness.overrideState = true;
            _vignette.smoothness.value = 0.45f;
            _vignette.rounded.overrideState = true;
            _vignette.rounded.value = false;

            _filmGrain = _runtimeProfile.Add<FilmGrain>(true);
            _filmGrain.type.overrideState = true;
            _filmGrain.type.value = FilmGrainLookup.Thin1;
            _filmGrain.intensity.overrideState = true;
            _filmGrain.intensity.value = 0.16f;
            _filmGrain.response.overrideState = true;
            _filmGrain.response.value = 0.80f;

            _runtimeVolume.sharedProfile = _runtimeProfile;
        }

        private void ApplyToVolume()
        {
            if (_runtimeVolume != null)
            {
                bool active = watcher != null &&
                              (watcher.CurrentState != WatcherState.Dormant ||
                               _currentCa > 0.001f ||
                               _attackSpikeTimer > 0f ||
                               _scrapePulseTimer > 0f);
                float targetWeight = active ? 1f : 0f;
                _runtimeVolume.weight = Application.isPlaying
                    ? Mathf.MoveTowards(_runtimeVolume.weight, targetWeight, Time.deltaTime * 4f)
                    : targetWeight;
            }
            if (_chromaticAberration != null) _chromaticAberration.intensity.value = Mathf.Clamp01(_currentCa);
            if (_vignette != null)
            {
                _vignette.color.value = VignetteColor;
                _vignette.intensity.value = Mathf.Clamp01(_currentVignette);
                _vignette.smoothness.value = Mathf.Clamp01(_currentVignetteSmoothness);
            }
            if (_filmGrain != null) _filmGrain.intensity.value = Mathf.Clamp01(_currentGrain);
        }

        private void HandleAttackStarted(WatcherController sender) => TriggerAttackSpike();
        private void HandlePlayerCaught(WatcherController sender, PlayerContext player) => TriggerAttackSpike();
    }
}
