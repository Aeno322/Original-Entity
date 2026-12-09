using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>
/// Surveillance monitor: accesses cameras, switches signals, controls active PTZ
/// and queries event records. UI is a separate consumer of these methods.
/// </summary>
[DisallowMultipleComponent]
public sealed class CameraMonitor : MonoBehaviour, IInteractable, ISaveable
{
    [Header("Identity")]
    [SerializeField] private string monitorId = "monitor-01";
    [SerializeField] private string displayName = "Monitor de vigilancia";

    [Header("Power")]
    [SerializeField] private string circuitId = "cctv";
    [SerializeField] private bool requiresPower = true;
    [SerializeField] private bool powered;

    [Header("Cameras")]
    [SerializeField] private List<SecurityCamera> cameras = new List<SecurityCamera>();
    [SerializeField] private int activeIndex;

    [Header("PTZ")]
    [SerializeField] private float panSpeed = 1f;
    [SerializeField] private float zoomSpeed = 1f;
    [SerializeField] private float panSmoothing = 6f;

    private bool _sessionOpen;
    private PlayerContext _player;
    private Vector2 _ptzInput;
    private float _zoomInput;
    private UniqueId _uniqueId;

    public string MonitorId => string.IsNullOrWhiteSpace(monitorId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : monitorId;
    public string DisplayName => displayName;
    public bool IsPowered => powered;
    public bool HasSignal => !requiresPower || powered;
    public bool IsSessionOpen => _sessionOpen;
    public IReadOnlyList<SecurityCamera> Cameras => cameras;
    public SecurityCamera ActiveCamera =>
        activeIndex >= 0 && activeIndex < cameras.Count ? cameras[activeIndex] : null;
    public string SaveId => "monitor:" + MonitorId;

    private void Awake()
    {
        _uniqueId = GetComponent<UniqueId>();
    }

    private void OnEnable()
    {
        SaveManager.Register(this);
        GameplayEvents.CircuitPowerChanged += OnCircuitPower;
    }

    private void OnDisable()
    {
        SaveManager.Unregister(this);
        GameplayEvents.CircuitPowerChanged -= OnCircuitPower;
        if (_sessionOpen)
            CloseSession();
    }

    private void Start()
    {
        if (requiresPower && PowerManager.Instance != null)
            SetPowered(PowerManager.Instance.IsCircuitPowered(circuitId));
        else
            SetPowered(!requiresPower);
    }

    private void Update()
    {
        if (!_sessionOpen || !HasSignal || ActiveCamera == null)
            return;

        PlayerInputHandlerRef reader = PlayerInputHandlerRef.Get();
        if (reader == null)
            return;

        // Control the active PTZ camera while the monitor UI is open.
        _ptzInput = reader.Look;
        _zoomInput = reader.Zoom;
        ActiveCamera.Rotate(_ptzInput.x * panSpeed, _ptzInput.y * panSpeed, _zoomInput * zoomSpeed);
    }

    private void SetPowered(bool value)
    {
        powered = value;
        if (!powered && _sessionOpen)
            CloseSession();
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
            new InteractionAction(InteractionType.Use,
                _sessionOpen ? "Cerrar monitor" : "Acceder al monitor", "E", HasSignal,
                HasSignal ? null : "Sin energía")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (!HasSignal)
        {
            GameplayEvents.Message("El monitor no tiene energía");
            return false;
        }

        if (_sessionOpen)
            CloseSession();
        else
            OpenSession();
        return true;
    }

    public void OpenSession()
    {
        if (_sessionOpen || !HasSignal)
            return;
        _sessionOpen = true;
        _player = PlayerContext.Instance;
        if (_player != null)
        {
            _player.LockMovement("UI");
            _player.SetCursorLocked(false);
        }
        GameplayEvents.RequestUi(GameplayPanel.Cctv, displayName, BuildStatus(), this);
    }

    public void CloseSession()
    {
        if (!_sessionOpen)
            return;
        _sessionOpen = false;
        if (_player != null)
        {
            _player.UnlockMovement("UI");
            _player.SetCursorLocked(true);
            _player = null;
        }
        GameplayEvents.RequestUi(GameplayPanel.None);
    }

    public void NextCamera() => SwitchCamera((activeIndex + 1) % Mathf.Max(1, cameras.Count));
    public void PreviousCamera() => SwitchCamera((activeIndex - 1 + cameras.Count) % Mathf.Max(1, cameras.Count));

    public void SwitchCamera(int index)
    {
        if (cameras.Count == 0)
            return;
        activeIndex = Mathf.Clamp(index, 0, cameras.Count - 1);
        GameplayEvents.Message("Cámara: " + (ActiveCamera != null ? ActiveCamera.DisplayName : "ninguna"));
    }

    public List<CctvRecord> QueryRecords() =>
        ActiveCamera != null ? CctvRecordingLog.Query(ActiveCamera.CameraId) : CctvRecordingLog.Query();

    public string BuildStatus()
    {
        SecurityCamera camera = ActiveCamera;
        if (camera == null)
            return "Sin cámaras configuradas";
        return camera.DisplayName + "\n" + camera.Status +
               $"\nPan {camera.Yaw:F0}°  Tilt {camera.Pitch:F0}°  Zoom {camera.Zoom:F0}";
    }

    public void Configure(List<SecurityCamera> cameraList, string id)
    {
        cameras = cameraList ?? new List<SecurityCamera>();
        monitorId = id;
        activeIndex = 0;
    }

    public string CaptureState() => JsonUtility.ToJson(new State { index = activeIndex });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state != null)
            activeIndex = Mathf.Clamp(state.index, 0, Mathf.Max(0, cameras.Count - 1));
    }

    [Serializable]
    private sealed class State
    {
        public int index;
    }
}}
