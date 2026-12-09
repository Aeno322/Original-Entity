using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Player health, damage, healing, fall damage, death and revival. Combat is
    /// intentionally not implemented: other systems only need to call
    /// ApplyDamage with a generic DamageInfo.
    /// </summary>
    [DefaultExecutionOrder(-30)]
    [RequireComponent(typeof(PlayerContext))]
    [DisallowMultipleComponent]
    public sealed class PlayerHealth : MonoBehaviour, IDamageable, ISaveable
    {
        [Header("Health")]
        [SerializeField, Min(1f)] private float maxHealth = 100f;
        [SerializeField, Min(0f)] private float startHealth = 100f;
        [SerializeField, Min(0f)] private float invulnerabilityAfterHit = 0.35f;

        [Header("Fall Damage")]
        [SerializeField] private bool enableFallDamage = true;
        [Tooltip("Landing speed (m/s) below which no damage is applied.")]
        [SerializeField, Min(0f)] private float safeFallSpeed = 7f;
        [SerializeField, Min(0f)] private float damagePerFallSpeed = 7f;
        [SerializeField, Min(0f)] private float maxFallDamage = 100f;

        [Header("Recovery")]
        [SerializeField] private bool autoRevive;
        [SerializeField, Min(0f)] private float reviveHealth = 35f;
        [SerializeField] private Transform respawnPoint;

        [Header("Camera Feedback")]
        [SerializeField, Min(0f)] private float damageShake = 0.35f;

        private PlayerContext _player;
        private PlayerPhysics _physics;
        private float _current;
        private float _invulnerableUntil;
        private bool _dead;
        private UniqueId _uniqueId;

        public bool IsAlive => !_dead && _current > 0f;
        public float CurrentHealth => _current;
        public float MaxHealth => maxHealth;
        public float Normalized => maxHealth > 0.001f ? Mathf.Clamp01(_current / maxHealth) : 0f;
        public bool IsDead => _dead;

        public string SaveId => _uniqueId != null ? "health:" + _uniqueId.Id : "health:player";

        public event System.Action<float, float> HealthChanged;
        public event System.Action Died;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _player = GetComponent<PlayerContext>();
            _physics = GetComponent<PlayerPhysics>();
            _current = Mathf.Clamp(startHealth, 0f, maxHealth);
        }

        private void OnEnable()
        {
            SaveManager.Register(this);
            if (_physics != null)
                _physics.Landed += OnLanded;
        }

        private void OnDisable()
        {
            SaveManager.Unregister(this);
            if (_physics != null)
                _physics.Landed -= OnLanded;
        }

        public void ApplyDamage(DamageInfo info)
        {
            if (!IsAlive || info.Amount <= 0f || Time.time < _invulnerableUntil)
                return;

            _invulnerableUntil = Time.time + invulnerabilityAfterHit;
            _current = Mathf.Max(0f, _current - info.Amount);
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
            GameplayEvents.RequestShake(damageShake);

            if (_current <= 0f)
                Die();
        }

        public void Heal(float amount)
        {
            if (amount <= 0f || _dead)
                return;
            _current = Mathf.Min(maxHealth, _current + amount);
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
        }

        public void Revive(float health)
        {
            _dead = false;
            _current = Mathf.Clamp(health > 0f ? health : reviveHealth, 1f, maxHealth);
            _invulnerableUntil = Time.time + 1f;
            if (_player != null)
            {
                _player.UnlockMovement("Dead");
                if (_player.Input != null)
                    _player.Input.SetControlLock("Paused", false);
            }

            if (_player != null && _player.Health != null)
                _player.SetMouseLook(true);
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
            GameplayEvents.RequestUi(GameplayPanel.None);
        }

        public void Kill()
        {
            if (_dead)
                return;
            _current = 0f;
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
            Die();
        }

        public void SetHealth(float value)
        {
            _current = Mathf.Clamp(value, 0f, maxHealth);
            _dead = _current <= 0f;
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
        }

        public void Configure(float max, float start)
        {
            maxHealth = Mathf.Max(1f, max);
            startHealth = Mathf.Clamp(start, 0f, maxHealth);
            _current = startHealth;
        }

        private void Die()
        {
            if (_dead)
                return;
            _dead = true;
            Died?.Invoke();
            GameplayEvents.RaisePlayerDied();
            GameplayEvents.RequestShake(1f);
            GameplayEvents.RequestUi(GameplayPanel.GameOver, "Sistema vital comprometido",
                "La entidad ha dejado de responder. Puedes reintentar o cargar la última partida.", this);
            if (_player != null)
                _player.LockMovement("Dead");

            if (autoRevive)
                Invoke(nameof(ReviveFromAuto), 2f);
        }

        private void ReviveFromAuto()
        {
            if (!_dead)
                return;
            if (respawnPoint != null && _physics != null)
                _physics.Teleport(respawnPoint.position);
            Revive(reviveHealth);
        }

        private void OnLanded(float impactSpeed)
        {
            if (!enableFallDamage || impactSpeed <= safeFallSpeed)
                return;

            float damage = Mathf.Min(maxFallDamage, (impactSpeed - safeFallSpeed) * damagePerFallSpeed);
            if (damage > 0.1f)
                ApplyDamage(new DamageInfo(damage, gameObject, "fall", transform.position));
        }

        public string CaptureState() => JsonUtility.ToJson(new State { health = _current, dead = _dead });

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            _dead = false;
            _current = state != null ? Mathf.Clamp(state.health, 0f, maxHealth) : startHealth;
            if (state != null && state.dead && _current <= 0f)
            {
                _dead = true;
                if (_player != null)
                    _player.LockMovement("Dead");
            }
            HealthChanged?.Invoke(_current, maxHealth);
            GameplayEvents.RaisePlayerHealth(_current, maxHealth);
        }

        [System.Serializable]
        private sealed class State
        {
            public float health;
            public bool dead;
        }
    }
}
