using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    [Serializable]
    public sealed class CctvRecord
    {
        public string cameraId;
        public string timestampUtc;
        public string reason;
        public float durationSeconds;
    }

    /// <summary>
    /// Lightweight event-based recording log. It never stores continuous video:
    /// only metadata snapshots/events, which keeps memory and disk usage bounded.
    /// </summary>
    public static class CctvRecordingLog
    {
        private const int MaxRecords = 200;
        private static readonly List<CctvRecord> Records = new List<CctvRecord>(MaxRecords);

        public static IReadOnlyList<CctvRecord> All => Records;

        public static void Add(string cameraId, string reason, float duration = 0f)
        {
            Records.Add(new CctvRecord
            {
                cameraId = cameraId,
                timestampUtc = DateTime.UtcNow.ToString("o"),
                reason = reason,
                durationSeconds = duration
            });
            if (Records.Count > MaxRecords)
                Records.RemoveAt(0);
        }

        public static List<CctvRecord> Query(string cameraId = null)
        {
            if (string.IsNullOrWhiteSpace(cameraId))
                return new List<CctvRecord>(Records);

            List<CctvRecord> result = new List<CctvRecord>();
            for (int i = 0; i < Records.Count; i++)
            {
                if (Records[i].cameraId == cameraId)
                    result.Add(Records[i]);
            }
            return result;
        }

        public static void Clear() => Records.Clear();
    }

    /// <summary>CCTV camera with power dependency, PTZ controls and optional live feed.</summary>
    [DisallowMultipleComponent]
    public sealed class SecurityCamera : MonoBehaviour, IInteractable
    {
        [Header("Identity")]
        [SerializeField] private string cameraId = "cam-01";
        [SerializeField] private string displayName = "Cámara 01";

        [Header("Power")]
        [SerializeField] private string circuitId = "cctv";
        [SerializeField] private bool requiresPower = true;
        [SerializeField] private bool powered;

        [Header("View")]
        [SerializeField] private Camera renderCamera;
        [SerializeField] private RenderTexture feedTexture;
        [SerializeField, Min(64)] private int textureWidth = 512;
        [SerializeField, Min(64)] private int textureHeight = 288;

        [Header("PTZ")]
        [SerializeField] private Transform panPivot;
        [SerializeField] private Transform tiltPivot;
        [SerializeField, Range(0f, 180f)] private float maxYaw = 80f;
        [SerializeField, Range(0f, 89f)] private float minPitch = -35f;
        [SerializeField, Range(0f, 89f)] private float maxPitch = 35f;
        [SerializeField, Min(1f)] private float zoomMin = 25f;
        [SerializeField, Min(1f)] private float zoomMax = 70f;
        [SerializeField, Min(0f)] private float rotationSpeed = 45f;
        [SerializeField, Min(0.1f)] private float zoomSpeed = 40f;

        private float _yaw;
        private float _pitch;
        private float _zoom = 45f;
        private UniqueId _uniqueId;
        private RenderTexture _ownedTexture;

        public string CameraId => string.IsNullOrWhiteSpace(cameraId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : cameraId;
        public string DisplayName => displayName;
        public bool IsPowered => powered;
        public bool HasSignal => !requiresPower || powered;
        public RenderTexture FeedTexture => feedTexture;
        public Camera RenderCamera => renderCamera;
        public float Yaw => _yaw;
        public float Pitch => _pitch;
        public float Zoom => _zoom;
        public string Status => !HasSignal ? "SIN SEÑAL" : "EN LÍNEA";

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (renderCamera == null)
                renderCamera = GetComponentInChildren<Camera>();
            if (panPivot == null)
                panPivot = transform;
            if (tiltPivot == null && renderCamera != null)
                tiltPivot = renderCamera.transform;

            EnsureFeed();
            powered = !requiresPower;
            ApplyPTZ();
        }

        private void OnEnable() => GameplayEvents.CircuitPowerChanged += OnCircuitPower;
        private void OnDisable()
        {
            GameplayEvents.CircuitPowerChanged -= OnCircuitPower;
            if (_ownedTexture != null && renderCamera != null && renderCamera.targetTexture == _ownedTexture)
                renderCamera.targetTexture = null;
            if (_ownedTexture != null)
                Destroy(_ownedTexture);
        }

        private void Start()
        {
            if (requiresPower && PowerManager.Instance != null)
                SetPowered(PowerManager.Instance.IsCircuitPowered(circuitId));
            else
                SetPowered(!requiresPower);
        }

        public void SetPowered(bool value)
        {
            if (powered == value)
            {
                ApplySignal();
                return;
            }
            powered = value;
            ApplySignal();
            if (!powered)
                CctvRecordingLog.Add(CameraId, "pérdida de señal");
            GameplayEvents.RaiseDevicePower(CameraId, powered);
        }

        private void ApplySignal()
        {
            if (renderCamera != null)
                renderCamera.enabled = HasSignal;
        }

        public void Rotate(float yawInput, float pitchInput, float zoomInput)
        {
            if (!IsPowered)
                return;
            _yaw = Mathf.Clamp(_yaw + yawInput * rotationSpeed * Time.deltaTime, -maxYaw, maxYaw);
            _pitch = Mathf.Clamp(_pitch + pitchInput * rotationSpeed * Time.deltaTime, minPitch, maxPitch);
            _zoom = Mathf.Clamp(_zoom + zoomInput * zoomSpeed * Time.deltaTime, zoomMin, zoomMax);
            ApplyPTZ();
        }

        public void SetView(float yaw, float pitch, float zoom)
        {
            _yaw = Mathf.Clamp(yaw, -maxYaw, maxYaw);
            _pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
            _zoom = Mathf.Clamp(zoom, zoomMin, zoomMax);
            ApplyPTZ();
        }

        private void ApplyPTZ()
        {
            if (panPivot != null)
                panPivot.localRotation = Quaternion.Euler(0f, _yaw, 0f);
            if (tiltPivot != null)
                tiltPivot.localRotation = Quaternion.Euler(-_pitch, 0f, 0f);
            if (renderCamera != null)
                renderCamera.fieldOfView = _zoom;
        }

        private void EnsureFeed()
        {
            if (renderCamera == null)
                return;
            if (feedTexture == null)
            {
                _ownedTexture = new RenderTexture(Mathf.Max(64, textureWidth), Mathf.Max(64, textureHeight), 16)
                {
                    name = "CCTV_" + CameraId,
                    hideFlags = HideFlags.DontSave
                };
                _ownedTexture.Create();
                feedTexture = _ownedTexture;
            }
            renderCamera.targetTexture = feedTexture;
        }

        private void OnCircuitPower(string id, bool state)
        {
            if (id == circuitId)
                SetPowered(state);
        }

        public bool CanInteract(InteractionContext context) => true;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Activate, "Registrar evento de cámara", "E", HasSignal,
                    HasSignal ? null : "Sin señal")
            };
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            if (!HasSignal)
            {
                GameplayEvents.Message("La cámara no tiene señal");
                return false;
            }
            CctvRecordingLog.Add(CameraId, "evento manual", 0f);
            GameplayEvents.Message("Evento registrado en " + displayName);
            return true;
        }
    }


    /// <summary>Small adapter that reads modal look input without exposing the player's internals.</summary>
    internal sealed class PlayerInputHandlerRef
    {
        public Vector2 Look;
        public float Zoom;

        public static PlayerInputHandlerRef Get()
        {
            PlayerContext player = PlayerContext.Instance;
            if (player == null || player.Input == null)
                return null;
            return new PlayerInputHandlerRef
            {
                Look = player.Input.LookInput,
                Zoom = player.Input.ZoomInput
            };
        }
    }
}
