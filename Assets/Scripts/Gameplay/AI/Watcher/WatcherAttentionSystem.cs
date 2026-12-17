using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Persistent attention meter with 3-zone gaze behavior, peripheral cap, and gradual decay.</summary>
    [DisallowMultipleComponent]
    public sealed class WatcherAttentionSystem : MonoBehaviour
    {
        [SerializeField] private WatcherProfile profile;
        [SerializeField] private WatcherPerception perception;

        private float _attention;
        private float _continuousObservation;
        private float _totalObservation;
        private float _timeSinceObserved = float.PositiveInfinity;
        private WatcherAttentionBand _band;

        public float AttentionLevel => _attention;
        public float ContinuousObservationTime => _continuousObservation;
        public float TotalObservationTime => _totalObservation;
        public float TimeSinceObserved => _timeSinceObserved;
        public WatcherAttentionBand Band => _band;

        public event Action<float> AttentionChanged;
        public event Action<WatcherAttentionBand> BandChanged;

        public void Configure(WatcherProfile newProfile, WatcherPerception watcherPerception)
        {
            profile = newProfile;
            perception = watcherPerception;
        }

        public void Tick(float deltaTime, float distance, float aggression)
        {
            if (perception == null || deltaTime <= 0f) return;

            WatcherGazeZone zone = perception.EffectiveGazeZone;
            float increase = profile != null ? profile.AttentionIncreaseRate : 0.12f;
            float decrease = profile != null ? profile.AttentionDecreaseRate : 0.055f;

            switch (zone)
            {
                case WatcherGazeZone.DirectStare:
                {
                    _timeSinceObserved = 0f;
                    _continuousObservation += deltaTime;
                    _totalObservation += deltaTime;
                    float min = profile != null ? profile.MinimumObservationDistance : 1.25f;
                    float max = profile != null ? profile.MaximumObservationDistance : 24f;
                    float proximity = Mathf.Lerp(1f, 1.65f, 1f - Mathf.InverseLerp(min, max, distance));
                    float persistence = 1f + Mathf.Clamp01(_continuousObservation / 8f) * 0.35f;
                    float threat = 1f + Mathf.Clamp01(aggression) * 0.2f;
                    float flashlightBonus = perception.IsFlashlightIlluminatingWatcher
                        ? (profile != null ? profile.FlashlightBeamAttentionMultiplier : 1.25f)
                        : 1f;
                    SetAttention(_attention + increase * proximity * persistence * threat * flashlightBonus * deltaTime);
                    break;
                }
                case WatcherGazeZone.Peripheral:
                {
                    _timeSinceObserved = 0f;
                    _continuousObservation += deltaTime * 0.25f;
                    _totalObservation += deltaTime * 0.25f;
                    float cap = profile != null ? profile.PeripheralAttentionCap : 0.38f;
                    float peripheralRate = profile != null ? profile.PeripheralAttentionRate : 0.035f;
                    float peripheralDecay = profile != null ? profile.PeripheralAttentionDecayRate : 0.02f;
                    if (_attention < cap)
                        SetAttention(Mathf.Min(cap, _attention + peripheralRate * deltaTime));
                    else if (_attention > cap)
                        SetAttention(Mathf.Max(cap, _attention - peripheralDecay * deltaTime));
                    break;
                }
                default:
                {
                    _timeSinceObserved += deltaTime;
                    // Decay is continuous, so a one-frame vision interruption does not erase attention.
                    _continuousObservation = Mathf.Max(0f, _continuousObservation - deltaTime * 0.5f);
                    SetAttention(_attention - decrease * deltaTime);
                    break;
                }
            }

            UpdateBand();
        }

        public void ResetAttention()
        {
            _continuousObservation = 0f;
            _totalObservation = 0f;
            _timeSinceObserved = float.PositiveInfinity;
            SetAttention(0f);
            UpdateBand();
        }

        private void SetAttention(float value)
        {
            float next = Mathf.Clamp01(value);
            if (Mathf.Approximately(next, _attention)) return;
            _attention = next;
            AttentionChanged?.Invoke(_attention);
        }

        private void UpdateBand()
        {
            float medium = profile != null ? profile.AttentionMediumThreshold : 0.4f;
            float high = profile != null ? profile.AttentionHighThreshold : 0.7f;
            float critical = profile != null ? profile.AttentionCriticalThreshold : 0.9f;
            WatcherAttentionBand next = _attention >= critical ? WatcherAttentionBand.Critical :
                _attention >= high ? WatcherAttentionBand.High :
                _attention >= medium ? WatcherAttentionBand.Medium : WatcherAttentionBand.Low;
            if (next == _band) return;
            _band = next;
            BandChanged?.Invoke(_band);
        }
    }
}
