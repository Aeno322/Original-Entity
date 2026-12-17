using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Three-zone gaze classification for ENTITY 01 (Chapter 2 psychological dilemma).
    /// </summary>
    public enum WatcherGazeZone
    {
        NotLooking,
        Peripheral,
        DirectStare
    }

    /// <summary>Throttled, occlusion-aware perception for ENTITY 01.</summary>
    [DisallowMultipleComponent]
    public sealed class WatcherPerception : MonoBehaviour
    {
        private const float ChestFallbackHeight = 1.65f;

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
        private WatcherGazeZone _gazeZone = WatcherGazeZone.NotLooking;
        private float _visibilityFactor = 1f;
        private bool _flashlightOn;
        private bool _flashlightIlluminatingWatcher;
        private bool _closetLightLeakDetected;
        private PlayerContext _lightsOwner;
        private Light[] _playerLights = Array.Empty<Light>();
        private Light[] _sceneLights = Array.Empty<Light>();
        private PlayerContext _flashlightOwner;
        private Flashlight _cachedFlashlight;
        private bool _flashlightCacheDirty = true;

        public bool PlayerVisible => _visible;
        public WatcherGazeZone CurrentGazeZone => _gazeZone;
        public WatcherGazeZone EffectiveGazeZone =>
            _playerLooking && _gazeZone == WatcherGazeZone.NotLooking ? WatcherGazeZone.DirectStare : _gazeZone;
        public bool PlayerLookingAtWatcher => _playerLooking || _gazeZone == WatcherGazeZone.DirectStare;
        public bool HasMemory => _hasMemory;
        public Vector3 LastKnownPosition => _lastKnownPosition;
        public bool HasHeardNoise => _heardNoise;
        public Vector3 NoisePosition => _noisePosition;
        public float NoiseLoudness => _noiseLoudness;
        public float TimeSinceSeen => Time.time - _lastSeenTime;
        public float VisibilityFactor => _visibilityFactor;
        public bool IsPlayerFlashlightOn => _flashlightOn;
        public bool IsFlashlightIlluminatingWatcher => _flashlightIlluminatingWatcher;
        public bool ClosetLightLeakDetected => _closetLightLeakDetected;
        public Transform Eye => eye != null ? eye : transform;

        public void Configure(WatcherProfile newProfile) => profile = newProfile;

        private void Awake()
        {
            if (eye == null) eye = transform;
            _sceneLights = FindObjectsByType<Light>(FindObjectsInactive.Include);
        }

        private void OnEnable()
        {
            GameplayEvents.NoiseEmitted += OnNoise;
            GameplayEvents.DevicePowerChanged += OnDevicePowerChanged;
        }

        private void OnDisable()
        {
            GameplayEvents.NoiseEmitted -= OnNoise;
            GameplayEvents.DevicePowerChanged -= OnDevicePowerChanged;
        }

        private void Update()
        {
            float interval = profile != null ? profile.PerceptionScanInterval : 0.12f;
            if (Time.time < _nextScan) return;
            _nextScan = Time.time + Mathf.Max(0.05f, interval);
            PlayerContext player = PlayerContext.Instance;
            UpdateFlashlightState(player);
            if (player != null)
                _visibilityFactor = GetPlayerLightingFactor(player);
            _visible = CanSeePlayer(player);
            UpdateObservation(player);
            if (_heardNoise && Time.time >= _nextNoiseExpiry) _heardNoise = false;
        }

        private void UpdateObservation(PlayerContext player)
        {
            float interval = profile != null ? profile.AttentionScanInterval : 0.05f;
            if (Time.time < _nextAttentionScan) return;
            _nextAttentionScan = Time.time + Mathf.Max(0.05f, interval);
            _gazeZone = EvaluateGazeZone(player);
            _playerLooking = _gazeZone == WatcherGazeZone.DirectStare;
            if (_visible && player != null)
            {
                _lastSeenTime = Time.time;
                _hasMemory = true;
                _lastKnownPosition = player.transform.position;
            }
            else if (_hasMemory && TimeSinceSeen > (profile != null ? profile.LostTargetDuration : 6f))
            {
                _hasMemory = false;
            }
        }

        private void UpdateFlashlightState(PlayerContext player)
        {
            _flashlightOn = false;
            _flashlightIlluminatingWatcher = false;
            if (player == null) return;

            Flashlight flashlight = ResolvePlayerFlashlight(player);
            _flashlightOn = flashlight != null && flashlight.IsOn;
            if (!_flashlightOn) return;

            Transform beamOrigin = player.Camera != null ? player.Camera.transform : flashlight.transform;
            Vector3 target = transform.position + Vector3.up * ChestFallbackHeight;
            Vector3 toWatcher = target - beamOrigin.position;
            float dist = toWatcher.magnitude;
            float maxRange = profile != null ? profile.FlashlightBeamRange : 14f;
            float halfAngle = profile != null ? profile.FlashlightConeHalfAngle : 27.5f;
            if (dist <= 0.01f || dist > maxRange) return;
            if (Vector3.Angle(beamOrigin.forward, toWatcher) > halfAngle) return;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            if (HasUnobstructedLine(beamOrigin.position, target, player.transform, transform, mask))
                _flashlightIlluminatingWatcher = true;
        }

        private Flashlight ResolvePlayerFlashlight(PlayerContext player)
        {
            if (player == null) return null;
            if (_flashlightOwner != player)
            {
                _flashlightOwner = player;
                _cachedFlashlight = null;
                _flashlightCacheDirty = true;
            }

            if (_flashlightCacheDirty || _cachedFlashlight == null)
            {
                _flashlightCacheDirty = false;
                if (player.Equipment != null && player.Equipment.SpawnedObject != null)
                    _cachedFlashlight = player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>(true);
                if (_cachedFlashlight == null)
                    _cachedFlashlight = player.GetComponentInChildren<Flashlight>(true);
            }

            return _cachedFlashlight;
        }

        private bool CanSeePlayer(PlayerContext player)
        {
            _closetLightLeakDetected = false;
            if (player == null || !player.gameObject.activeInHierarchy || (player.Health != null && !player.Health.IsAlive))
                return false;

            if (player.Hiding != null && player.Hiding.IsHidden)
            {
                if (_flashlightOn)
                    return CheckClosetLightLeak(player);

                if (player.Hiding.VisibilityFactor <= 0.001f)
                {
                    _visibilityFactor = player.Hiding.VisibilityFactor;
                    return false;
                }
            }

            Vector3 origin = Eye.position;
            Vector3 target = PlayerTarget(player);
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            float detectionRange = profile != null ? profile.DetectionRange : 18f;
            float visionRange = profile != null ? profile.VisionRange : 14f;
            float maxCheckRange = _flashlightOn ? detectionRange : Mathf.Min(visionRange, detectionRange);
            if (distance < 0.01f || distance > maxCheckRange) return false;
            float angle = Vector3.Angle(Eye.forward, delta);
            if (angle > (profile != null ? profile.VisionAngle : 100f) * 0.5f) return false;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            bool clearLine = HasUnobstructedLine(origin, target, transform, player.transform, mask);
            if (!clearLine)
            {
                // Doorway lintel fallback: 2.22 m lintels can occlude Eye (Y=2.38 m) while chest (Y=1.65 m) sees through.
                Vector3 chestOrigin = transform.position + Vector3.up * ChestFallbackHeight;
                if ((chestOrigin - origin).sqrMagnitude > 0.04f)
                    clearLine = HasUnobstructedLine(chestOrigin, target, transform, player.transform, mask);
            }
            if (clearLine)
            {
                _visibilityFactor = GetPlayerLightingFactor(player);
                if (player.Hiding != null && player.Hiding.IsHidden)
                    _visibilityFactor *= player.Hiding.VisibilityFactor;
                float effectiveRange = _flashlightOn
                    ? detectionRange
                    : visionRange * Mathf.Max(0.25f, _visibilityFactor);
                return distance <= Mathf.Min(detectionRange, effectiveRange);
            }
            return false;
        }

        private bool CheckClosetLightLeak(PlayerContext player)
        {
            HidingSpot spot = player.Hiding != null ? player.Hiding.CurrentSpot : null;
            Vector3 closetPoint = spot != null && spot.ExitPoint != null
                ? spot.ExitPoint.position + Vector3.up * 1.1f
                : player.transform.position + Vector3.up * 1.1f;

            Vector3 origin = Eye.position;
            Vector3 delta = closetPoint - origin;
            float distance = delta.magnitude;
            float detectRange = profile != null ? profile.ClosetFlashlightDetectRange : 8f;
            if (distance > detectRange) return false;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            Transform spotRoot = spot != null ? spot.transform : player.transform;
            int count = Physics.RaycastNonAlloc(origin, delta / Mathf.Max(0.001f, distance), _hits, distance, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(_hits, 0, count, RayHitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;
                if (hit == transform || hit.IsChildOf(transform)) continue;
                if (hit == spotRoot || hit.IsChildOf(spotRoot) || hit == player.transform || hit.IsChildOf(player.transform))
                {
                    _closetLightLeakDetected = true;
                    _visibilityFactor = 0.85f;
                    return true;
                }
                return false;
            }

            _closetLightLeakDetected = true;
            _visibilityFactor = 0.85f;
            return true;
        }

        private WatcherGazeZone EvaluateGazeZone(PlayerContext player)
        {
            Camera camera = player != null ? player.Camera : null;
            if (camera == null) return WatcherGazeZone.NotLooking;

            float min = profile != null ? profile.MinimumObservationDistance : 1.25f;
            float max = profile != null ? profile.MaximumObservationDistance : 24f;
            float directHalfAngle = profile != null ? profile.DirectStareHalfAngle : 18f;
            float peripheralHalfAngle = profile != null ? profile.PeripheralHalfAngle : 55f;
            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;

            Vector3 eyeTarget = Eye.position;
            WatcherGazeZone zone = EvaluateGazePoint(camera, player.transform, eyeTarget, min, max, directHalfAngle, peripheralHalfAngle, mask);
            if (zone != WatcherGazeZone.NotLooking)
                return zone;

            // Doorway lintel fallback (2.22 m lintel can occlude the 2.38 m Eye while chest at 1.65 m is clear).
            Vector3 chestTarget = transform.position + Vector3.up * ChestFallbackHeight;
            if ((chestTarget - eyeTarget).sqrMagnitude > 0.04f)
                return EvaluateGazePoint(camera, player.transform, chestTarget, min, max, directHalfAngle, peripheralHalfAngle, mask);

            return WatcherGazeZone.NotLooking;
        }

        private WatcherGazeZone EvaluateGazePoint(
            Camera camera,
            Transform playerRoot,
            Vector3 targetPoint,
            float minDist,
            float maxDist,
            float directHalfAngle,
            float peripheralHalfAngle,
            LayerMask mask)
        {
            Vector3 delta = targetPoint - camera.transform.position;
            float distance = delta.magnitude;
            if (distance < minDist || distance > maxDist) return WatcherGazeZone.NotLooking;

            Vector3 direction = delta / distance;
            float dot = Vector3.Dot(camera.transform.forward, direction);
            float peripheralCos = Mathf.Cos(peripheralHalfAngle * Mathf.Deg2Rad);
            if (dot < peripheralCos) return WatcherGazeZone.NotLooking;

            int count = Physics.RaycastNonAlloc(camera.transform.position, direction, _hits, distance + 0.05f, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(_hits, 0, count, RayHitComparer.Instance);
            bool hitWatcher = false;
            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;
                if (hit == playerRoot || hit.IsChildOf(playerRoot)) continue;
                hitWatcher = hit == transform || hit.IsChildOf(transform);
                break;
            }

            if (!hitWatcher) return WatcherGazeZone.NotLooking;

            float directCos = Mathf.Cos(directHalfAngle * Mathf.Deg2Rad);
            return dot >= directCos ? WatcherGazeZone.DirectStare : WatcherGazeZone.Peripheral;
        }

        private bool HasUnobstructedLine(Vector3 origin, Vector3 target, Transform ignoreRoot, Transform targetRoot, LayerMask mask)
        {
            Vector3 delta = target - origin;
            float distance = delta.magnitude;
            if (distance <= 0.01f) return true;

            int count = Physics.RaycastNonAlloc(origin, delta / distance, _hits, distance, mask, QueryTriggerInteraction.Ignore);
            Array.Sort(_hits, 0, count, RayHitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                Transform hit = _hits[i].transform;
                if (ignoreRoot != null && (hit == ignoreRoot || hit.IsChildOf(ignoreRoot))) continue;
                return targetRoot != null && (hit == targetRoot || hit.IsChildOf(targetRoot));
            }
            return false;
        }

        private float GetPlayerLightingFactor(PlayerContext player)
        {
            if (_flashlightOn)
                return profile != null ? Mathf.Max(1.30f, profile.LightVisibilityMultiplier) : 1.30f;

            float ambient = RenderSettings.ambientIntensity;
            float bright = profile != null ? profile.BrightEnvironmentThreshold : 0.35f;
            float baseline = ambient < bright ? (profile != null ? profile.DarknessVisibilityMultiplier : 0.60f) : 1f;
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
                    return profile != null ? profile.LightVisibilityMultiplier : 1.30f;
                }
            }
            return baseline;
        }

        private void OnDevicePowerChanged(string deviceId, bool powered)
        {
            _flashlightCacheDirty = true;
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Source != null && (noise.Source.transform == transform || noise.Source.transform.IsChildOf(transform))) return;
            PlayerContext player = PlayerContext.Instance;
            if (player == null) return;
            float loudness = Mathf.Max(0f, noise.Loudness);
            bool playerHidden = player.Hiding != null && player.Hiding.IsHidden;
            float closetThreshold = profile != null ? profile.InspectClosetNoiseExposeThreshold : 0.30f;
            if (playerHidden && noise.Source == player.gameObject && loudness < closetThreshold) return;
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
