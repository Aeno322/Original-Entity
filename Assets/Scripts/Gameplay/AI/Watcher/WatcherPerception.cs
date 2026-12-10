using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Throttled, occlusion-aware perception for ENTITY 01.</summary>
    [DisallowMultipleComponent]
    public sealed class WatcherPerception : MonoBehaviour
    {
        [SerializeField] private Transform eye;
        [SerializeField] private WatcherProfile profile;
        [SerializeField] private LayerMask obstacleMask = ~0;

        private readonly RaycastHit[] _hits = new RaycastHit[16];
        private float _nextScan;
        private float _nextAttentionScan;
        private float _lastSeenTime = -1000f;
        private float _nextNoiseExpiry;
        private bool _hasMemory;
        private bool _heardNoise;
        private Vector3 _lastKnownPosition;
        private Vector3 _noisePosition;
        private float _noiseLoudness;
        private bool _visible;
        private bool _playerLooking;
        private float _visibilityFactor = 1f;
        private PlayerContext _lightsOwner;
        private Light[] _playerLights = Array.Empty<Light>();
        private Light[] _sceneLights = Array.Empty<Light>();

        public bool PlayerVisible => _visible;
        public bool PlayerLookingAtWatcher => _playerLooking;
        public bool HasMemory => _hasMemory;
        public Vector3 LastKnownPosition => _lastKnownPosition;
        public bool HasHeardNoise => _heardNoise;
        public Vector3 NoisePosition => _noisePosition;
        public float NoiseLoudness => _noiseLoudness;
        public float TimeSinceSeen => Time.time - _lastSeenTime;
        public float VisibilityFactor => _visibilityFactor;
        public Transform Eye => eye != null ? eye : transform;

        public void Configure(WatcherProfile newProfile) => profile = newProfile;

        private void Awake()
        {
            if (eye == null) eye = transform;
            _sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Include);
        }

        private void OnEnable() => GameplayEvents.NoiseEmitted += OnNoise;
        private void OnDisable() => GameplayEvents.NoiseEmitted -= OnNoise;

        private void Update()
        {
            float interval = profile != null ? profile.PerceptionScanInterval : 0.12f;
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + Mathf.Max(0.05f, interval);
            PlayerContext player = PlayerContext.Instance;
            _visible = CanSeePlayer(player);
            UpdateObservation(player);
            if (_heardNoise && Time.time >= _nextNoiseExpiry) _heardNoise = false;
        }

        private void UpdateObservation(PlayerContext player)
        {
            float interval = profile != null ? profile.AttentionScanInterval : 0.05f;
            if (Time.time < _nextAttentionScan) return;
            _nextAttentionScan = Time.time + Mathf.Max(0.05f, interval);
            _playerLooking = IsBeingObserved(player);
            if (_visible)
            {
                _lastSeenTime = Time.time;
                _hasMemory = true;
                _lastKnownPosition = player.transform.position;
            }
            else if (_hasMemory && TimeSinceSeen > (profile != null ? profile.LostTargetDuration : 6f))
                _hasMemory = false;
        }

        private bool CanSeePlayer(PlayerContext player)
        {
            if (player == null || !player.gameObject.activeInHierarchy || (player.Health != null && !player.Health.IsAlive))
                return false;
            if (player.Hiding != null && player.Hiding.IsHidden && player.Hiding.VisibilityFactor <= 0.001f)
                return false;

            Vector3 origin = Eye.position;
            Vector3 target = PlayerTarget(player);
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            float range = profile != null ? Mathf.Min(profile.VisionRange, profile.DetectionRange) : 14f;
            if (distance < 0.01f || distance > range) return false;
            float angle = Vector3.Angle(Eye.forward, delta);
            if (angle > (profile != null ? profile.VisionAngle : 100f) * 0.5f) return false;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            int count = Physics.RaycastNonAlloc(origin, delta / distance, _hits, distance, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(_hits, 0, count, RayHitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;
                if (hit == transform || hit.IsChildOf(transform)) continue;
                if (hit == player.transform || hit.IsChildOf(player.transform))
                {
                    _visibilityFactor = GetPlayerLightingFactor(player);
                    if (player.Hiding != null && player.Hiding.IsHidden)
                        _visibilityFactor *= player.Hiding.VisibilityFactor;
                    return distance <= (profile != null ? profile.DetectionRange : range) * Mathf.Max(0.25f, _visibilityFactor);
                }
                return false;
            }
            return false;
        }

        private bool IsBeingObserved(PlayerContext player)
        {
            Camera camera = player != null ? player.Camera : null;
            if (camera == null) return false;
            Vector3 point = Eye.position;
            Vector3 delta = point - camera.transform.position;
            float distance = delta.magnitude;
            float min = profile != null ? profile.MinimumObservationDistance : 1.25f;
            float max = profile != null ? profile.MaximumObservationDistance : 24f;
            if (distance < min || distance > max) return false;
            Vector3 direction = delta / distance;
            if (Vector3.Dot(camera.transform.forward, direction) < Mathf.Cos((profile != null ? profile.VisionAngle : 100f) * 0.5f * Mathf.Deg2Rad))
                return false;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            int count = Physics.RaycastNonAlloc(camera.transform.position, direction, _hits, distance + 0.05f, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(_hits, 0, count, RayHitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;
                if (hit == player.transform || hit.IsChildOf(player.transform)) continue;
                return hit == transform || hit.IsChildOf(transform);
            }
            return false;
        }

        private float GetPlayerLightingFactor(PlayerContext player)
        {
            float ambient = RenderSettings.ambientIntensity;
            float bright = profile != null ? profile.BrightEnvironmentThreshold : 0.35f;
            float baseline = ambient < bright ? (profile != null ? profile.DarknessVisibilityMultiplier : 0.8f) : 1f;
            if (_lightsOwner != player)
            {
                _lightsOwner = player;
                _playerLights = player.GetComponentsInChildren<Light>(true);
            }
            Vector3 point = player.transform.position + Vector3.up;
            for (int source = 0; source < 2; source++)
            {
                Light[] lights = source == 0 ? _playerLights : _sceneLights;
                for (int i = 0; i < lights.Length; i++)
                {
                    Light light = lights[i];
                    if (light == null || !light.enabled || !light.gameObject.activeInHierarchy || light.type == LightType.Directional) continue;
                    Vector3 ray = point - light.transform.position;
                    float dist = ray.magnitude;
                    if (dist > light.range || (light.type == LightType.Spot && Vector3.Angle(light.transform.forward, ray) > light.spotAngle * 0.5f)) continue;
                    float attenuation = 1f - dist / Mathf.Max(0.01f, light.range);
                    if (light.intensity * attenuation < bright) continue;
                    if (Physics.Raycast(light.transform.position, ray.normalized, out RaycastHit obstruction, dist,
                            profile != null ? profile.ObstacleMask : obstacleMask, QueryTriggerInteraction.Ignore) &&
                        obstruction.transform != player.transform && !obstruction.transform.IsChildOf(player.transform)) continue;
                    return profile != null ? profile.LightVisibilityMultiplier : 1.2f;
                }
            }
            return baseline;
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Source != null && (noise.Source.transform == transform || noise.Source.transform.IsChildOf(transform))) return;
            PlayerContext player = PlayerContext.Instance;
            if (player == null) return;
            if (player.Hiding != null && player.Hiding.IsHidden && noise.Source == player.gameObject) return;
            float loudness = Mathf.Max(0f, noise.Loudness);
            float minimum = profile != null ? profile.MinimumNoiseLoudness : 0.15f;
            float radius = (profile != null ? profile.NoiseInvestigationRadius : 12f) * Mathf.Clamp(loudness, 0.1f, 2f);
            if (loudness < minimum || Vector3.Distance(transform.position, noise.Position) > radius) return;
            _heardNoise = true;
            _noisePosition = noise.Position;
            _noiseLoudness = loudness;
            _nextNoiseExpiry = Time.time + 5f;
            _hasMemory = true;
            _lastKnownPosition = noise.Position;
        }

        public void ConsumeNoise() => _heardNoise = false;
        public void Remember(Vector3 position) { _lastKnownPosition = position; _lastSeenTime = Time.time; _hasMemory = true; }
        private static Vector3 PlayerTarget(PlayerContext player) => player.Camera != null ? player.Camera.transform.position : player.transform.position + Vector3.up * 1.2f;

        private sealed class RayHitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly RayHitComparer Instance = new RayHitComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }
    }
}
