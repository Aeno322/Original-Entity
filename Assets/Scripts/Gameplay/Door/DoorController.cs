using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Shared door logic: requirements, obstacle checks, power dependency, lock
    /// authorization, auto-close and persistence. Movement is delegated to a
    /// subclass (hinge, sliding, animator) so no door type is forced into one rigid
    /// implementation.
    /// </summary>
    [DisallowMultipleComponent]
    public abstract class DoorController : MonoBehaviour, IInteractable, IPowerConsumer, ISaveable
    {
        [Header("Identity")]
        [SerializeField] protected string doorId;
        [SerializeField] protected string displayName = "Puerta";

        [Header("State")]
        [SerializeField] protected bool startsOpen;
        [SerializeField] protected bool startsLocked;
        [SerializeField] protected bool autoClose;
        [SerializeField, Min(0.5f)] protected float autoCloseDelay = 4f;
        [SerializeField] protected float openSpeed = 2.8f;
        [SerializeField] protected float closeSpeed = 2.2f;
        [SerializeField] protected float stayOpenAngle = 90f;
        [SerializeField] protected bool openPartially;
        [SerializeField, Range(0.05f, 1f)] protected float partialOpenFraction = 0.45f;

        [Header("Requirements")]
        [SerializeField] protected AccessLock accessLock;
        [SerializeField] protected bool requiresPower;
        [SerializeField] protected string circuitId = "main";
        [SerializeField] protected bool invertPower;

        [Header("Obstacle Detection")]
        [SerializeField] protected bool preventClosingOnObstacle = true;
        [SerializeField] protected LayerMask obstacleMask = ~0;
        [SerializeField] protected Vector3 obstacleCheckExtents = new Vector3(0.5f, 1f, 0.5f);
        [SerializeField] protected Vector3 obstacleCheckOffset = new Vector3(0f, 1f, 0f);

        [Header("Audio")]
        [SerializeField] protected AudioSource audioSource;
        [SerializeField] protected AudioClip openClip;
        [SerializeField] protected AudioClip closeClip;
        [SerializeField] protected AudioClip lockedClip;

        [Header("Persistence")]
        [SerializeField] private bool persistState = true;

        protected bool _open;
        protected bool _locked;
        protected bool _powered = true;
        protected bool _moving;
        protected float _lastOpenTime = -100f;
        protected UniqueId _uniqueId;
        private float _closeBlockedUntil;
        private float _nextNoiseTime;

        public string DoorId => string.IsNullOrWhiteSpace(doorId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : doorId;
        public string DisplayName => displayName;
        public bool IsOpen => _open;
        public bool IsLocked => accessLock != null ? accessLock.IsLocked : _locked;
        public bool IsPowered => _powered;
        public bool IsMoving => _moving;
        public AccessLock Lock => accessLock;
        public string ConsumerId => DoorId;
        public float PartialOpenFraction => partialOpenFraction;
        public bool OpenPartially => openPartially;

        public string SaveId => "door:" + DoorId;

        public event Action<DoorController, bool> DoorOpened;
        public event Action<DoorController, bool> DoorClosed;

        protected virtual void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _open = startsOpen;
            _locked = startsLocked;
            if (accessLock == null)
                accessLock = GetComponent<AccessLock>();
            if (accessLock != null && startsLocked)
                accessLock.Lock();
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
            _powered = !requiresPower;
        }

        protected virtual void Start()
        {
            if (requiresPower && PowerManager.Instance != null)
                SetPowered(PowerManager.Instance.IsCircuitPowered(circuitId));
        }

        protected virtual void OnEnable()
        {
            if (persistState)
                SaveManager.Register(this);
            GameplayEvents.CircuitPowerChanged += OnCircuitPowerChanged;
        }

        protected virtual void OnDisable()
        {
            if (persistState)
                SaveManager.Unregister(this);
            GameplayEvents.CircuitPowerChanged -= OnCircuitPowerChanged;
        }

        protected virtual void Update()
        {
            if (_open && autoClose && !_moving && Time.time - _lastOpenTime >= autoCloseDelay)
            {
                if (!preventClosingOnObstacle || IsExitAreaClear())
                    Close();
            }

            UpdateMotion(Time.deltaTime);
        }

        protected abstract void UpdateMotion(float deltaTime);
        protected abstract void ApplyOpenState(bool open, bool instant);

        public virtual bool CanInteract(InteractionContext context) => true;

        public virtual IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            if (IsOpen)
                return new[] { new InteractionAction(InteractionType.Close, "Cerrar", "E") };

            if (!_powered)
                return new[] { new InteractionAction(InteractionType.Open, "Abrir", "E", false, "Sin energía") };

            if (IsLocked)
            {
                AccessLock currentLock = accessLock;
                bool hasCode = currentLock != null && currentLock.HasPassword;
                if (hasCode)
                    return new[] { new InteractionAction(InteractionType.Open, "Introducir código", "E") };

                string reason = null;
                bool unlocked = currentLock != null &&
                                currentLock.CanAutoUnlock(context?.Inventory, out reason);
                return new[]
                {
                    new InteractionAction(InteractionType.Open, "Abrir", "E", unlocked,
                        unlocked ? null : reason ?? "Bloqueada")
                };
            }

            return new[] { new InteractionAction(InteractionType.Open, "Abrir", "E") };
        }

        public virtual bool Interact(InteractionContext context, InteractionType type)
        {
            if (type == InteractionType.Close)
                return Close();

            if (type == InteractionType.Open)
                return TryOpen(context);

            return false;
        }

        public bool TryOpen(InteractionContext context)
        {
            if (_open)
                return true;

            if (requiresPower && !_powered)
            {
                Deny("Sin energía");
                return false;
            }

            if (IsLocked)
            {
                AccessLock currentLock = accessLock;
                if (currentLock != null && currentLock.HasPassword)
                {
                    RequestCode(context, currentLock);
                    return true;
                }

                string reason = null;
                if (currentLock == null || !currentLock.TryAutoUnlock(context?.Inventory, out reason))
                {
                    Deny(reason ?? "Bloqueada");
                    return false;
                }
            }

            Open();
            return true;
        }

        public virtual bool Open()
        {
            if (_open)
                return false;
            if (requiresPower && !_powered)
                return false;

            _open = true;
            _lastOpenTime = Time.time;
            DoorOpened?.Invoke(this, true);
            GameplayEvents.RaiseDoorState(DoorId, true, IsLocked);
            GameplayEvents.RaiseNoise(transform.position, 1.2f, gameObject);
            Play(openClip);
            return true;
        }

        public virtual bool Close()
        {
            if (!_open || _moving)
                return false;

            if (preventClosingOnObstacle && !IsExitAreaClear())
            {
                _closeBlockedUntil = Time.time + 0.5f;
                if (Time.time >= _nextNoiseTime)
                {
                    _nextNoiseTime = Time.time + 1.5f;
                    GameplayEvents.Message("La puerta está obstruida");
                }
                return false;
            }

            _open = false;
            DoorClosed?.Invoke(this, false);
            GameplayEvents.RaiseDoorState(DoorId, false, IsLocked);
            GameplayEvents.RaiseNoise(transform.position, 1.0f, gameObject);
            Play(closeClip);
            return true;
        }

        public virtual void Toggle()
        {
            if (_open)
                Close();
            else
                TryOpen(InteractionContext.FromPlayer(PlayerContext.Instance, new Ray(transform.position, transform.forward), 2f));
        }

        public void SetLocked(bool locked)
        {
            _locked = locked;
            if (accessLock != null)
                accessLock.SetLocked(locked);
            GameplayEvents.RaiseDoorState(DoorId, _open, IsLocked);
        }

        public virtual void SetPowered(bool powered)
        {
            bool effective = invertPower ? !powered : powered;
            if (_powered == effective)
                return;
            _powered = effective;
            if (!_powered && requiresPower)
            {
                if (_open)
                    Close();
            }
            GameplayEvents.RaiseDevicePower(DoorId, _powered);
        }

        public void ForceInstant(bool open)
        {
            _open = open;
            ApplyOpenState(open, true);
            _moving = false;
            GameplayEvents.RaiseDoorState(DoorId, open, IsLocked);
        }

        protected virtual void RequestCode(InteractionContext context, AccessLock currentLock)
        {
            GameplayEvents.RequestUi(GameplayPanel.CodePanel, "Código de acceso",
                "Introduce el código para " + displayName,
                new CodeEntryRequest
                {
                    Lock = currentLock,
                    Door = this,
                    Title = displayName,
                    NumericOnly = currentLock.Kind == AccessKind.NumericCode
                });
        }

        public bool SubmitCode(string code)
        {
            if (accessLock == null)
                return false;
            if (!accessLock.TryUnlockWithPassword(code, out string reason))
            {
                if (!string.IsNullOrWhiteSpace(reason))
                    GameplayEvents.Message(reason);
                return false;
            }

            GameplayEvents.RequestUi(GameplayPanel.None);
            if (_powered || !requiresPower)
                Open();
            return true;
        }

        protected bool IsExitAreaClear()
        {
            Vector3 center = transform.TransformPoint(obstacleCheckOffset);
            Collider[] overlaps = Physics.OverlapBox(center, obstacleCheckExtents, transform.rotation,
                obstacleMask, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < overlaps.Length; i++)
            {
                Collider collider = overlaps[i];
                if (collider == null || collider.transform.IsChildOf(transform))
                    continue;
                if (collider.attachedRigidbody != null && collider.attachedRigidbody.isKinematic)
                    continue;
                return false;
            }
            return true;
        }

        protected void Play(AudioClip clip)
        {
            if (audioSource != null && clip != null)
                audioSource.PlayOneShot(clip);
        }

        protected void Deny(string reason)
        {
            Play(lockedClip);
            GameplayEvents.RaiseAccessDenied(DoorId, reason);
            GameplayEvents.Message(reason);
        }

        private void OnCircuitPowerChanged(string changedCircuit, bool powered)
        {
            if (requiresPower && string.Equals(changedCircuit, circuitId, StringComparison.Ordinal))
                SetPowered(powered);
        }

        protected virtual void OnValidate()
        {
            if (openSpeed < 0.1f) openSpeed = 0.1f;
            if (closeSpeed < 0.1f) closeSpeed = 0.1f;
        }

        public virtual string CaptureState()
        {
            return JsonUtility.ToJson(new State
            {
                open = _open,
                locked = IsLocked
            });
        }

        public virtual void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;
            if (accessLock != null)
                accessLock.SetLocked(state.locked);
            ForceInstant(state.open);
        }

        [Serializable]
        protected sealed class State
        {
            public bool open;
            public bool locked;
        }

        public override string ToString() => $"Door({DoorId}, open={_open}, powered={_powered})";
    }

    [Serializable]
    public struct DoorLink
    {
        public string circuitId;
        public bool requiresPower;
    }
}
