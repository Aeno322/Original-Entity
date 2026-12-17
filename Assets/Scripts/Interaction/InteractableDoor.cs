using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;
using Bodycam.Gameplay;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Hinged interactive door controlled by the player with the interaction key.
    /// Expects this component on the door pivot GameObject whose local Y axis is the hinge.
    /// It is access-aware: keys, electronic cards and free access are resolved through
    /// the shared <see cref="AccessLock"/> component so the rest of the framework can
    /// query and persist the same authorization state.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class InteractableDoor : MonoBehaviour, IInteractable, INavMeshBuildIgnored, IWatcherDoor
    {
        [Header("Identity")]
        [SerializeField] private string displayName = "Puerta";

        [Header("Door State")]
        [SerializeField] private bool isLocked;
        [SerializeField] private bool permanentlyLocked;
        [SerializeField] private string permanentlyLockedMessage = "Puerta sellada";
        [SerializeField] private bool isOpen;
        [SerializeField] private float openAngle = 92f;
        [SerializeField] private float swingDirection = 1f;
        [SerializeField] private bool openAwayFromPlayer = true;
        [SerializeField] private float swingSpeed = 4.5f;
        [SerializeField] private float initialAngle;

        [Header("Access")]
        [SerializeField] private AccessLock accessLock;
        [SerializeField] private string requiredItemId;

        [Header("Audio (Optional)")]
        [SerializeField] private AudioClip openClip;
        [SerializeField] private AudioClip closeClip;
        [SerializeField] private AudioClip lockedClip;
        [SerializeField] private AudioClip unlockClip;

        private readonly List<InteractionAction> _actions = new List<InteractionAction>(2);
        private Quaternion _closedRotation;
        private Vector3 _localLeafCenter = new Vector3(0.45f, 1.0f, 0f);
        private Collider[] _doorColliders;
        private bool _ignoringPlayerCollision;
        private float _currentAngle;
        private float _targetAngle;
        private float _rattleTimer;
        private AudioSource _audio;
        private NavMeshObstacle _navObstacle;

        public string DisplayName => string.IsNullOrWhiteSpace(displayName) ? name : displayName;
        public bool IsLocked => permanentlyLocked || (accessLock != null ? accessLock.IsLocked : isLocked);
        public bool IsPermanentlyLocked => permanentlyLocked;
        public bool IsOpen => isOpen;
        public AccessLock Lock => accessLock;
        public NavMeshObstacle Obstacle => _navObstacle;
        public Transform NavMeshIgnoredRoot => transform;
        public Vector3 DoorWorldPosition => transform.TransformPoint(_localLeafCenter);

        public bool TryOpenByEntity(Vector3 entityPosition)
        {
            if (permanentlyLocked || IsLocked)
                return false;
            if (isOpen)
                return true;

            isOpen = true;
            float dir = ResolveSwingDirectionAwayFrom(entityPosition);
            _targetAngle = openAngle * dir;
            SyncNavMeshObstacle();
            PlayClip(openClip);
            GameplayEvents.RaiseDoorState(name, true, IsLocked);
            return true;
        }

        public void PlayEntityBang()
        {
            _rattleTimer = 0.35f;
            PlayClip(lockedClip);
        }

        public string GetPromptText()
        {
            if (permanentlyLocked)
                return "[E] " + (string.IsNullOrWhiteSpace(permanentlyLockedMessage) ? "Puerta sellada" : permanentlyLockedMessage);

            if (IsLocked)
            {
                if (accessLock != null && accessLock.RequiresReader)
                    return "[E] Bloqueada – usa el lector";

                PlayerContext player = PlayerContext.Instance;
                Inventory inventory = player != null ? player.Inventory : null;
                bool canUnlock;
                if (accessLock != null)
                {
                    canUnlock = accessLock.CanAutoUnlock(inventory, out _);
                }
                else
                {
                    canUnlock = !string.IsNullOrWhiteSpace(requiredItemId) && inventory != null &&
                                inventory.Has(requiredItemId);
                }
                return canUnlock ? "[E] Desbloquear" : "[E] Bloqueada";
            }
            return isOpen ? "[E] Cerrar" : "[E] Abrir";
        }

        public void Configure(bool locked, float startAngle, float direction, float maxOpenAngle = 92f)
        {
            isLocked = locked;
            openAngle = maxOpenAngle > 1f ? maxOpenAngle : 92f;
            swingDirection = direction >= 0f ? 1f : -1f;
            initialAngle = startAngle;
            isOpen = Mathf.Abs(startAngle) > 45f;
            _closedRotation = transform.localRotation;
            _currentAngle = startAngle;
            _targetAngle = startAngle;
            transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle, 0f);
            EnsureNavMeshObstacle();
            SyncNavMeshObstacle();
        }

        private void Awake()
        {
            // Preserve base closed rotation if configured in editor
            _closedRotation = transform.localRotation * Quaternion.Inverse(Quaternion.Euler(0f, initialAngle, 0f));
            _currentAngle = initialAngle;
            _targetAngle = initialAngle;
            isOpen = Mathf.Abs(initialAngle) > 45f;
            _audio = GetComponent<AudioSource>();
            accessLock ??= GetComponent<AccessLock>();
            _doorColliders = GetComponentsInChildren<Collider>(true);
            _localLeafCenter = ComputeLocalLeafCenter();
            EnsureNavMeshObstacle();
            SyncNavMeshObstacle();
        }

        private void Update()
        {
            if (_rattleTimer > 0f)
            {
                _rattleTimer -= Time.deltaTime;
                float shake = Mathf.Sin(_rattleTimer * 55f) * 2.2f * Mathf.Clamp01(_rattleTimer * 4f);
                transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle + shake, 0f);
                return;
            }

            float delta = Mathf.Abs(_currentAngle - _targetAngle);
            if (delta > 0.05f)
            {
                if (delta > 1.5f && !_ignoringPlayerCollision)
                    SetIgnorePlayerCollision(true);
                _currentAngle = Mathf.Lerp(_currentAngle, _targetAngle, 1f - Mathf.Exp(-swingSpeed * Time.deltaTime));
                transform.localRotation = _closedRotation * Quaternion.Euler(0f, _currentAngle, 0f);
                SyncNavMeshObstacle();
            }
            else if (_ignoringPlayerCollision)
            {
                SetIgnorePlayerCollision(false);
                SyncNavMeshObstacle();
            }
        }

        // ------------------------------------------------------------------
        // IInteractable (central InteractionScanner)
        // ------------------------------------------------------------------
        public bool CanInteract(InteractionContext context) => true;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            _actions.Clear();

            if (isOpen)
            {
                _actions.Add(new InteractionAction(InteractionType.Close, "Cerrar", "E"));
                return _actions;
            }

            if (IsLocked)
            {
                bool canOpen = CanOpen(context?.Inventory, out string reason);
                _actions.Add(new InteractionAction(InteractionType.Open, "Abrir", "E", canOpen,
                    canOpen ? null : reason ?? "Bloqueada"));
                return _actions;
            }

            _actions.Add(new InteractionAction(InteractionType.Open, "Abrir", "E"));
            return _actions;
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            switch (type)
            {
                case InteractionType.Open:
                    return TryOpen(context?.Inventory);
                case InteractionType.Close:
                    return Close();
                default:
                    return false;
            }
        }

        // ------------------------------------------------------------------
        // Legacy direct interaction (kept for authored/editor references)
        // ------------------------------------------------------------------
        public void Interact()
        {
            PlayerContext player = PlayerContext.Instance;
            TryOpen(player != null ? player.Inventory : null);
        }

        public void Toggle()
        {
            if (isOpen)
                Close();
            else
                Interact();
        }

        public bool TryOpen(Inventory inventory)
        {
            if (isOpen)
                return true;

            if (permanentlyLocked)
            {
                Deny(string.IsNullOrWhiteSpace(permanentlyLockedMessage) ? "Puerta sellada" : permanentlyLockedMessage);
                return false;
            }

            if (IsLocked)
            {
                if (accessLock != null)
                {
                    if (accessLock.IsInLockout)
                    {
                        Deny("Sistema bloqueado temporalmente");
                        return false;
                    }

                    if (!accessLock.TryAutoUnlock(inventory, out string reason))
                    {
                        Deny(string.IsNullOrWhiteSpace(reason) ? "Acceso denegado" : reason);
                        return false;
                    }
                }
                else if (!string.IsNullOrWhiteSpace(requiredItemId) && inventory != null &&
                         inventory.Has(requiredItemId))
                {
                    Unlock();
                }
                else
                {
                    Deny(string.IsNullOrWhiteSpace(requiredItemId)
                        ? "Puerta bloqueada"
                        : "Se requiere la credencial correspondiente");
                    return false;
                }

                Unlock();
                GameplayEvents.Message("Acceso autorizado: " + DisplayName);
            }

            isOpen = true;
            float dir = ResolveSwingDirectionAwayFromPlayer();
            _targetAngle = openAngle * dir;
            SetIgnorePlayerCollision(true);
            SyncNavMeshObstacle();
            PlayClip(openClip);
            GameplayEvents.RaiseDoorState(name, true, IsLocked);
            GameplayEvents.RaiseNoise(transform.position, 0.8f, gameObject);
            return true;
        }

        public bool Close()
        {
            if (!isOpen)
                return false;
            isOpen = false;
            _targetAngle = 0f;
            SyncNavMeshObstacle();
            PlayClip(closeClip);
            GameplayEvents.RaiseDoorState(name, false, IsLocked);
            GameplayEvents.RaiseNoise(transform.position, 0.6f, gameObject);
            return true;
        }

        private bool CanOpen(Inventory inventory, out string reason)
        {
            reason = null;
            if (permanentlyLocked)
            {
                reason = string.IsNullOrWhiteSpace(permanentlyLockedMessage) ? "Puerta sellada" : permanentlyLockedMessage;
                return false;
            }

            if (!IsLocked)
                return true;

            if (accessLock != null)
                return accessLock.CanAutoUnlock(inventory, out reason);

            if (!string.IsNullOrWhiteSpace(requiredItemId))
            {
                if (inventory != null && inventory.Has(requiredItemId))
                    return true;
                reason = "Se requiere la credencial correspondiente";
                return false;
            }

            reason = "Puerta bloqueada";
            return false;
        }

        public void SetLocked(bool locked)
        {
            isLocked = locked;
            if (accessLock != null)
                accessLock.SetLocked(locked);
        }

        public void Unlock()
        {
            bool wasLocked = IsLocked;
            isLocked = false;
            if (accessLock != null)
                accessLock.Unlock();
            if (wasLocked)
                PlayClip(unlockClip);
            GameplayEvents.RaiseLockState(name, false);
            GameplayEvents.RaiseDoorState(name, isOpen, false);
        }

        public void ConfigureAccessItem(string itemId) => requiredItemId = itemId;

        /// <summary>Configures key access (one specific physical key).</summary>
        public void ConfigureKey(string label, string keyItemId)
        {
            displayName = label;
            EnsureAccessLock().Configure(name, AccessKind.Key, string.Empty, 0, keyItemId);
            accessLock.SetLocked(true);
            isLocked = true;
        }

        /// <summary>Configures electronic card access by minimum authorization level.</summary>
        public void ConfigureCard(string label, int requiredLevel)
        {
            displayName = label;
            EnsureAccessLock().Configure(name, AccessKind.Card, string.Empty, requiredLevel);
            accessLock.SetLocked(true);
            isLocked = true;
        }

        /// <summary>
        /// Configures a door that can only be unlocked through its electronic
        /// reader. The door itself rejects direct key/card use and simply points
        /// the player to the reader.
        /// </summary>
        public void ConfigureReaderOnly(string label, int requiredLevel, string cardItemId,
            string credentialMessage = "Usa el lector")
        {
            displayName = label;
            AccessLock doorLock = EnsureAccessLock();
            doorLock.Configure(name, AccessKind.Card, string.Empty, requiredLevel, cardItemId);
            doorLock.SetRequiresReader(true, credentialMessage);
            doorLock.SetLocked(true);
            isLocked = true;
        }

        /// <summary>Configures a permanently sealed door that can never be opened.</summary>
        public void ConfigurePermanentlyLocked(string label, string message = "Puerta sellada")
        {
            displayName = label;
            permanentlyLocked = true;
            permanentlyLockedMessage = string.IsNullOrWhiteSpace(message) ? "Puerta sellada" : message;
            isLocked = true;
            isOpen = false;
            _currentAngle = 0f;
            _targetAngle = 0f;
            transform.localRotation = _closedRotation;
            if (accessLock != null)
            {
                accessLock.SetLocked(true);
                accessLock.enabled = false;
            }
            SyncNavMeshObstacle();
        }

        /// <summary>Configures free access. No access lock is kept on the door.</summary>
        public void ConfigureFree(string label)
        {
            displayName = label;
            permanentlyLocked = false;
            isLocked = false;
            if (accessLock != null)
            {
                accessLock.SetLocked(false);
                accessLock.enabled = false;
            }
        }

        private Vector3 ComputeLocalLeafCenter()
        {
            Renderer[] renderers = GetComponentsInChildren<Renderer>(true);
            if (renderers == null || renderers.Length == 0)
                return new Vector3(0.45f, 1.0f, 0f);

            Bounds worldBounds = renderers[0].bounds;
            for (int i = 1; i < renderers.Length; i++)
                worldBounds.Encapsulate(renderers[i].bounds);

            Vector3 localCenter = transform.InverseTransformPoint(worldBounds.center);
            if (new Vector2(localCenter.x, localCenter.z).sqrMagnitude < 0.01f)
                localCenter = new Vector3(0.45f, 1.0f, 0f);
            return localCenter;
        }

        private float ResolveSwingDirectionAwayFromPlayer()
        {
            if (!openAwayFromPlayer)
                return swingDirection;

            Transform playerTf = PlayerContext.Instance != null ? PlayerContext.Instance.transform : null;
            if (playerTf == null && Camera.main != null)
                playerTf = Camera.main.transform;
            if (playerTf == null)
                return swingDirection;

            return ResolveSwingDirectionAwayFrom(playerTf.position);
        }

        private float ResolveSwingDirectionAwayFrom(Vector3 actorWorldPos)
        {
            if (!openAwayFromPlayer)
                return swingDirection;

            Transform parent = transform.parent;
            Quaternion closedWorldRot = parent != null ? parent.rotation * _closedRotation : _closedRotation;
            Vector3 pivotPos = transform.position;
            actorWorldPos.y = pivotPos.y;

            Vector3 scaledCenter = Vector3.Scale(_localLeafCenter, transform.localScale);
            Vector3 offsetPlus = closedWorldRot * Quaternion.Euler(0f, openAngle, 0f) * scaledCenter;
            Vector3 offsetMinus = closedWorldRot * Quaternion.Euler(0f, -openAngle, 0f) * scaledCenter;

            Vector3 worldPlus = pivotPos + new Vector3(offsetPlus.x, 0f, offsetPlus.z);
            Vector3 worldMinus = pivotPos + new Vector3(offsetMinus.x, 0f, offsetMinus.z);

            return (actorWorldPos - worldPlus).sqrMagnitude >= (actorWorldPos - worldMinus).sqrMagnitude ? 1f : -1f;
        }

        private void SetIgnorePlayerCollision(bool ignore)
        {
            _ignoringPlayerCollision = ignore;
            if (_doorColliders == null || _doorColliders.Length == 0)
                return;

            PlayerContext ctx = PlayerContext.Instance;
            Collider playerCol = ctx != null ? ctx.GetComponent<CharacterController>() : null;
            if (playerCol == null)
                return;

            for (int i = 0; i < _doorColliders.Length; i++)
            {
                if (_doorColliders[i] != null)
                    Physics.IgnoreCollision(_doorColliders[i], playerCol, ignore);
            }
        }

        private AccessLock EnsureAccessLock()
        {
            if (accessLock == null)
                accessLock = GetComponent<AccessLock>();
            if (accessLock == null)
                accessLock = gameObject.AddComponent<AccessLock>();
            accessLock.enabled = true;
            return accessLock;
        }

        public void ConfigureAudio(AudioClip open, AudioClip close, AudioClip locked, AudioClip unlock)
        {
            openClip = open;
            closeClip = close;
            lockedClip = locked;
            unlockClip = unlock;
            _audio = GetComponent<AudioSource>();
            if (_audio == null)
                _audio = gameObject.AddComponent<AudioSource>();
            _audio.spatialBlend = 1f;
            _audio.minDistance = 1f;
            _audio.maxDistance = 12f;
            _audio.playOnAwake = false;
        }

        private void Deny(string message)
        {
            _rattleTimer = 0.28f;
            PlayClip(lockedClip);
            GameplayEvents.Message(message);
            GameplayEvents.RaiseAccessDenied(name, message);
        }

        private void EnsureNavMeshObstacle()
        {
            if (_navObstacle == null)
                _navObstacle = GetComponentInChildren<NavMeshObstacle>(true);

            BoxCollider leafBox = GetComponentInChildren<BoxCollider>(true);
            GameObject host = leafBox != null ? leafBox.gameObject : gameObject;

            if (_navObstacle == null)
                _navObstacle = host.AddComponent<NavMeshObstacle>();

            _navObstacle.shape = NavMeshObstacleShape.Box;
            _navObstacle.carving = true;
            _navObstacle.carveOnlyStationary = true;
            _navObstacle.carvingMoveThreshold = 0.1f;
            _navObstacle.carvingTimeToStationary = 0.15f;

            if (leafBox != null && _navObstacle.gameObject == leafBox.gameObject)
            {
                _navObstacle.center = leafBox.center;
                _navObstacle.size = new Vector3(
                    Mathf.Max(0.12f, leafBox.size.x),
                    Mathf.Max(1.8f, leafBox.size.y),
                    Mathf.Max(0.12f, leafBox.size.z));
            }
            else
            {
                _navObstacle.center = _localLeafCenter;
                _navObstacle.size = new Vector3(1.0f, 2.2f, 0.18f);
            }
        }

        private void SyncNavMeshObstacle()
        {
            if (_navObstacle == null)
                EnsureNavMeshObstacle();
            if (_navObstacle == null)
                return;

            bool shouldCarve = !isOpen && Mathf.Abs(_currentAngle) < 35f;
            _navObstacle.enabled = shouldCarve;
        }

        private void PlayClip(AudioClip clip)
        {
            if (clip == null) return;
            if (_audio == null)
            {
                _audio = gameObject.AddComponent<AudioSource>();
                _audio.spatialBlend = 1f;
                _audio.maxDistance = 12f;
            }
            _audio.PlayOneShot(clip, 0.75f);
        }
    }
}
