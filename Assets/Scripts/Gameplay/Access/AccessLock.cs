using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    public enum AccessKind
    {
        None,
        Key,
        Card,
        Password,
        NumericCode,
        Biometric
    }

    /// <summary>
    /// Central authorization component. It supports item credentials, passwords,
    /// numeric codes and a biometric hook, evaluates attempts and reports results
    /// through events. Locks are saveable and independent from the door type.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AccessLock : MonoBehaviour, ISaveable
    {
        [Header("Identity")]
        [SerializeField] private string lockId;
        [SerializeField] private AccessKind kind = AccessKind.Key;

        [Header("Item Credentials")]
        [Tooltip("Any of these item ids grants access.")]
        [SerializeField] private List<string> acceptedItemIds = new List<string>();
        [SerializeField] private bool requireAllItems;
        [Tooltip("Minimum authorization level required for Card credentials.")]
        [SerializeField, Range(0, 5)] private int requiredAuthorizationLevel = 1;

        [Header("Code / Password")]
        [SerializeField] private string password = string.Empty;
        [SerializeField] private bool caseSensitive;
        [SerializeField] private bool hideCodeInInspector = true;

        [Header("Security")]
        [SerializeField] private bool startsLocked = true;
        [SerializeField] private bool requiresReader;
        [SerializeField, Min(0)] private int allowedAttempts = 5;
        [SerializeField, Min(0f)] private float lockoutDuration = 8f;

        [Header("Feedback")]
        [SerializeField] private string requiredCredentialMessage = "Se requiere una credencial válida";

        private bool _locked;
        private int _failedAttempts;
        private float _lockoutUntil;
        private UniqueId _uniqueId;

        public string LockId => string.IsNullOrWhiteSpace(lockId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : lockId;
        public AccessKind Kind => kind;
        public bool IsLocked => _locked;
        public bool RequiresReader => requiresReader;
        public bool HasPassword => !string.IsNullOrWhiteSpace(password);
        public bool IsBiometric => kind == AccessKind.Biometric;
        public int FailedAttempts => _failedAttempts;
        public bool IsInLockout => Time.time < _lockoutUntil;
        public string RequiredCredentialMessage => requiredCredentialMessage;
        public int RequiredAuthorizationLevel => Mathf.Clamp(requiredAuthorizationLevel, 0, 5);
        public IReadOnlyList<string> AcceptedItemIds => acceptedItemIds;

        public string SaveId => "lock:" + LockId;

        public event Action<AccessLock, bool> LockChanged;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _locked = startsLocked;
        }

        private void OnEnable() => SaveManager.Register(this);
        private void OnDisable() => SaveManager.Unregister(this);

        public bool TryAutoUnlock(Inventory inventory, out string reason)
        {
            if (!CanAutoUnlock(inventory, out reason))
                return false;
            Unlock("credencial válida");
            return true;
        }

        /// <summary>Non-mutating check used by prompt queries.</summary>
        public bool CanAutoUnlock(Inventory inventory, out string reason)
        {
            reason = null;
            if (!_locked)
                return true;

            if (IsInLockout)
            {
                reason = "Sistema bloqueado temporalmente";
                return false;
            }

            // Reader-controlled doors can only be unlocked by their electronic
            // reader. Aiming at the door itself (or using a card directly) must
            // never bypass the reader proximity/aim requirement.
            if (requiresReader)
            {
                reason = requiredCredentialMessage;
                return false;
            }

            if (HasPassword || kind == AccessKind.Password || kind == AccessKind.NumericCode)
            {
                reason = "Requiere código";
                return false;
            }

            if (kind == AccessKind.Biometric)
            {
                reason = "Acceso biométrico no disponible";
                return false;
            }

            if (inventory == null)
            {
                reason = requiredCredentialMessage;
                return false;
            }

            // Electronic credentials are evaluated by authorization level so a
            // higher-level card also opens lower-level doors.
            if (kind == AccessKind.Card)
            {
                bool hasCard = false;
                IReadOnlyList<ItemInstance> items = inventory.Items;
                for (int i = 0; i < items.Count; i++)
                {
                    ItemDefinition definition = items[i]?.Definition;
                    if (definition != null &&
                        definition.Category == ItemCategory.Card &&
                        definition.AuthorizationLevel >= RequiredAuthorizationLevel)
                    {
                        hasCard = true;
                        break;
                    }
                }

                bool hasSpecific = acceptedItemIds.Count == 0 || MatchesAcceptedItems(inventory);
                if (!hasCard || !hasSpecific)
                {
                    reason = requiredCredentialMessage;
                    return false;
                }

                return true;
            }

            if (acceptedItemIds.Count == 0)
                return true;

            if (!MatchesAcceptedItems(inventory))
            {
                reason = requiredCredentialMessage;
                return false;
            }

            return true;
        }

        private bool MatchesAcceptedItems(Inventory inventory)
        {
            if (acceptedItemIds.Count == 0)
                return true;

            int matches = 0;
            for (int i = 0; i < acceptedItemIds.Count; i++)
            {
                if (inventory.Has(acceptedItemIds[i]))
                    matches++;
            }

            return requireAllItems ? matches == acceptedItemIds.Count : matches > 0;
        }

        public bool TryUnlockWithPassword(string attempt, out string reason)
        {
            reason = null;
            if (!_locked)
                return true;
            if (IsInLockout)
            {
                reason = "Sistema bloqueado temporalmente";
                return false;
            }

            if (string.IsNullOrEmpty(password))
            {
                Unlock("sin código configurado");
                return true;
            }

            StringComparison comparison = caseSensitive
                ? StringComparison.Ordinal
                : StringComparison.OrdinalIgnoreCase;

            if (string.Equals(attempt ?? string.Empty, password, comparison))
            {
                Unlock("código correcto");
                return true;
            }

            _failedAttempts++;
            GameplayEvents.RaiseAccessDenied(LockId, "Código incorrecto");
            GameplayEvents.Message("Código incorrecto");

            if (allowedAttempts > 0 && _failedAttempts >= allowedAttempts)
            {
                _lockoutUntil = Time.time + lockoutDuration;
                _failedAttempts = 0;
                GameplayEvents.Message("Demasiados intentos. Bloqueo temporal.");
            }

            reason = "Código incorrecto";
            return false;
        }

        public void Unlock(string reason = null)
        {
            if (!_locked)
                return;
            _locked = false;
            _failedAttempts = 0;
            LockChanged?.Invoke(this, false);
            GameplayEvents.RaiseLockState(LockId, false);
            if (!string.IsNullOrWhiteSpace(reason))
                GameplayEvents.Message("Desbloqueado: " + reason);
        }

        public void Lock()
        {
            if (_locked)
                return;
            _locked = true;
            LockChanged?.Invoke(this, true);
            GameplayEvents.RaiseLockState(LockId, true);
        }

        public void SetLocked(bool locked)
        {
            if (locked)
                Lock();
            else
                Unlock();
        }

        public bool HasAcceptedItem(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
                return false;
            return acceptedItemIds.Contains(itemId);
        }

        public void AddAcceptedItem(string itemId)
        {
            if (!string.IsNullOrWhiteSpace(itemId) && !acceptedItemIds.Contains(itemId))
                acceptedItemIds.Add(itemId);
        }

        public void Configure(string id, AccessKind accessKind, string code, params string[] items)
        {
            Configure(id, accessKind, code, 0, items);
        }

        public void Configure(string id, AccessKind accessKind, string code, int authorizationLevel,
            params string[] items)
        {
            lockId = id;
            kind = accessKind;
            password = code ?? string.Empty;
            requiredAuthorizationLevel = Mathf.Clamp(authorizationLevel, 0, 5);
            acceptedItemIds.Clear();
            if (items != null)
                acceptedItemIds.AddRange(items);
            requiresReader = false;
            _locked = startsLocked;
        }

        /// <summary>
        /// Marks this lock as reader-operated. Direct interaction with the door
        /// will never satisfy the credential check; only the linked reader can
        /// unlock it after validating proximity, aim and the exact card id.
        /// </summary>
        public void SetRequiresReader(bool value, string credentialMessage = null)
        {
            requiresReader = value;
            if (!string.IsNullOrWhiteSpace(credentialMessage))
                requiredCredentialMessage = credentialMessage;
        }

        public string CaptureState()
        {
            return JsonUtility.ToJson(new State
            {
                locked = _locked,
                failed = _failedAttempts,
                lockoutUntil = _lockoutUntil
            });
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;
            _locked = state.locked;
            _failedAttempts = state.failed;
            _lockoutUntil = state.lockoutUntil;
            LockChanged?.Invoke(this, _locked);
            GameplayEvents.RaiseLockState(LockId, _locked);
        }

        [Serializable]
        private sealed class State
        {
            public bool locked;
            public int failed;
            public float lockoutUntil;
        }

        private void OnValidate()
        {
            if (startsLocked && password.Length > 0 && hideCodeInInspector)
            {
                // Keep the field editable but avoid accidental shoulder-surfing in
                // screenshots while still allowing designers to edit it.
            }
        }
    }

    /// <summary>Payload used by the functional code panel UI.</summary>
    public sealed class CodeEntryRequest
    {
        public AccessLock Lock;
        public DoorController Door;
        public string Title;
        public bool NumericOnly;
        public System.Action<string> OnSuccess;
    }
}
