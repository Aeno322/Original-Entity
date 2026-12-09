using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Vision cone, obstacle occlusion and hearing with memory of the last known
    /// position. Hiding spots reduce visibility to the configured factor.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AIPerception : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Transform eye;
        [SerializeField] private AIProfile profile;

        [Header("Defaults (used when no profile is assigned)")]
        [SerializeField, Min(0.5f)] private float visionRange = 12f;
        [SerializeField, Range(10f, 360f)] private float fieldOfView = 110f;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField, Min(0.05f)] private float scanInterval = 0.12f;
        [SerializeField, Min(0f)] private float hearingRange = 14f;
        [SerializeField, Min(0.1f)] private float memoryDuration = 6f;
        [SerializeField] private bool debugVision;

        private float _nextScan;
        private float _lastSeenTime = -1000f;
        private bool _targetVisible;
        private Vector3 _lastKnownPosition;
        private bool _hasMemory;
        private bool _heardNoise;
        private Vector3 _noisePosition;

        public bool TargetVisible => _targetVisible;
        public bool HasMemory => _hasMemory;
        public bool HasHeardNoise => _heardNoise;
        public Vector3 LastKnownPosition => _lastKnownPosition;
        public Vector3 NoisePosition => _noisePosition;
        public float TimeSinceSeen => Time.time - _lastSeenTime;
        public float VisionRange => profile != null ? profile.VisionRange : visionRange;
        public float HearingRange => profile != null ? profile.HearingRange : hearingRange;
        public float MemoryDuration => profile != null ? profile.MemoryDuration : memoryDuration;

        public void SetProfile(AIProfile newProfile) => profile = newProfile;

        private void Awake()
        {
            if (eye == null)
                eye = transform;
        }

        private void OnEnable() => GameplayEvents.NoiseEmitted += OnNoise;
        private void OnDisable() => GameplayEvents.NoiseEmitted -= OnNoise;

        private void Update()
        {
            if (Time.time < _nextScan)
                return;
            _nextScan = Time.time + (profile != null ? profile.VisionScanInterval : scanInterval);

            _targetVisible = ScanVision();
            if (_targetVisible)
            {
                _lastSeenTime = Time.time;
                _hasMemory = true;
                _lastKnownPosition = PlayerPosition();
            }
            else if (_hasMemory && TimeSinceSeen > MemoryDuration)
            {
                _hasMemory = false;
            }
        }

        private bool ScanVision()
        {
            PlayerContext player = PlayerContext.Instance;
            if (player == null || !player.gameObject.activeInHierarchy)
                return false;

            if (player.Hiding != null && player.Hiding.IsHidden)
            {
                // A hiding spot can still be partially visible if configured that way,
                // but the default factor of 0 means completely concealed.
                float factor = player.Hiding.VisibilityFactor;
                if (factor <= 0.001f)
                    return false;
            }

            Vector3 origin = eye != null ? eye.position : transform.position;
            Vector3 target = PlayerPosition();
            Vector3 direction = target - origin;
            float distance = direction.magnitude;
            float range = VisionRange;
            if (distance > range || distance < 0.01f)
                return false;

            float angle = Vector3.Angle(eye != null ? eye.forward : transform.forward, direction);
            float halfFov = (profile != null ? profile.FieldOfView : fieldOfView) * 0.5f;
            if (angle > halfFov)
                return false;

            LayerMask mask = profile != null ? profile.ObstacleMask : obstacleMask;
            if (Physics.Raycast(origin, direction.normalized, out RaycastHit hit, distance, mask,
                    QueryTriggerInteraction.Ignore))
            {
                if (!hit.transform.IsChildOf(player.transform) && hit.transform != player.transform)
                    return false;
            }

            return true;
        }

        private void OnNoise(NoiseEvent noise)
        {
            if (noise.Source != null && noise.Source.transform.IsChildOf(transform))
                return;

            PlayerContext player = PlayerContext.Instance;
            if (player != null && player.Hiding != null && player.Hiding.IsHidden &&
                noise.Source == player.gameObject)
                return;

            float range = HearingRange * Mathf.Clamp(noise.Loudness, 0.1f, 2f);
            if (Vector3.Distance(transform.position, noise.Position) > range)
                return;

            _heardNoise = true;
            _noisePosition = noise.Position;
            _hasMemory = true;
            _lastKnownPosition = noise.Position;
        }

        public void ConsumeNoise()
        {
            _heardNoise = false;
        }

        public void ForceDetection(Vector3 position)
        {
            _hasMemory = true;
            _lastKnownPosition = position;
            _lastSeenTime = Time.time - Mathf.Max(0f, MemoryDuration - 1f);
        }

        private static Vector3 PlayerPosition()
        {
            PlayerContext player = PlayerContext.Instance;
            return player != null ? player.transform.position + Vector3.up * 1.2f : Vector3.zero;
        }

        private void OnDrawGizmosSelected()
        {
            if (!debugVision)
                return;
            Vector3 origin = eye != null ? eye.position : transform.position;
            Vector3 forward = eye != null ? eye.forward : transform.forward;
            Gizmos.color = _targetVisible ? Color.red : Color.yellow;
            Gizmos.DrawRay(origin, forward * VisionRange);
            float half = (profile != null ? profile.FieldOfView : fieldOfView) * 0.5f;
            Gizmos.DrawRay(origin, Quaternion.Euler(0f, half, 0f) * forward * VisionRange);
            Gizmos.DrawRay(origin, Quaternion.Euler(0f, -half, 0f) * forward * VisionRange);
            if (_hasMemory)
            {
                Gizmos.color = Color.cyan;
                Gizmos.DrawWireSphere(_lastKnownPosition, 0.3f);
            }
        }
    }
}
