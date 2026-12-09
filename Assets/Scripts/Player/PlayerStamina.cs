using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Stamina pool for sprinting. Exhaustion disables sprinting and applies a
    /// configurable speed multiplier until a recovery threshold is reached.
    /// </summary>
    [DefaultExecutionOrder(-105)]
    [RequireComponent(typeof(PlayerInputHandler))]
    [DisallowMultipleComponent]
    public sealed class PlayerStamina : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerCrouch crouch;
        [SerializeField] private PlayerPhysics physics;

        [Header("Capacity")]
        [SerializeField, Min(1f)] private float maxStamina = 100f;
        [SerializeField, Min(0f)] private float sprintDrainPerSecond = 18f;
        [SerializeField, Min(0f)] private float recoveryPerSecond = 24f;
        [SerializeField, Min(0f)] private float recoveryDelay = 1.2f;

        [Header("Exhaustion")]
        [Tooltip("Stamina needed before sprinting is allowed again after exhaustion.")]
        [SerializeField, Min(0f)] private float recoverThreshold = 20f;
        [Tooltip("Movement multiplier applied while exhausted.")]
        [SerializeField, Range(0.2f, 1f)] private float exhaustedSpeedMultiplier = 0.6f;

        [Header("Fatigue Feel")]
        [SerializeField, Min(0f)] private float lowStaminaThreshold = 25f;
        [SerializeField, Range(0f, 5f)] private float lowStaminaCameraShake = 0.08f;
        [SerializeField, Min(0.1f)] private float lowStaminaShakeInterval = 2.5f;

        private float _current;
        private float _lastDrainTime = -100f;
        private bool _exhausted;
        private float _nextShakeTime;

        public float Current => _current;
        public float Max => maxStamina;
        public float Normalized => maxStamina > 0.001f ? Mathf.Clamp01(_current / maxStamina) : 0f;
        public bool IsExhausted => _exhausted;
        public bool IsLow => _current <= lowStaminaThreshold;
        public float SpeedMultiplier => _exhausted ? exhaustedSpeedMultiplier : 1f;
        public bool CanSprint => !_exhausted && _current > 0.5f;

        public event System.Action<float, float> StaminaChanged;

        private void Awake()
        {
            Resolve();
            _current = maxStamina;
        }

        private void Update()
        {
            Resolve();
            if (input == null || movement == null)
                return;

            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            bool wantsSprint = input.InputEnabled && input.SprintHeld && movement.HasMoveInput &&
                               (crouch == null || !crouch.IsCrouching) &&
                               (physics == null || physics.IsGrounded) && CanSprint;

            if (wantsSprint)
            {
                _current = Mathf.Max(0f, _current - sprintDrainPerSecond * deltaTime);
                _lastDrainTime = Time.time;
                if (_current <= 0.01f)
                {
                    _exhausted = true;
                    GameplayEventsRaiseExhausted();
                }
            }
            else if (Time.time - _lastDrainTime >= recoveryDelay)
            {
                _current = Mathf.Min(maxStamina, _current + recoveryPerSecond * deltaTime);
                if (_exhausted && _current >= recoverThreshold)
                    _exhausted = false;
            }

            if (_exhausted && _current >= recoverThreshold)
                _exhausted = false;

            if (_exhausted && Time.time >= _nextShakeTime && movement.PlanarSpeed > 0.5f)
            {
                _nextShakeTime = Time.time + lowStaminaShakeInterval;
                // The camera shake module listens to the global event bus.
                GameplayEventsBridge.RequestLowStaminaShake(lowStaminaCameraShake);
            }

            StaminaChanged?.Invoke(_current, maxStamina);
        }

        public void SetStamina(float value)
        {
            _current = Mathf.Clamp(value, 0f, maxStamina);
            _exhausted = _current <= 0.01f;
            StaminaChanged?.Invoke(_current, maxStamina);
        }

        public void RestoreFull()
        {
            SetStamina(maxStamina);
            _exhausted = false;
        }

        public void Configure(float max, float drain, float recovery, float delay)
        {
            maxStamina = Mathf.Max(1f, max);
            sprintDrainPerSecond = Mathf.Max(0f, drain);
            recoveryPerSecond = Mathf.Max(0f, recovery);
            recoveryDelay = Mathf.Max(0f, delay);
            _current = Mathf.Clamp(_current <= 0f ? maxStamina : _current, 0f, maxStamina);
        }

        private void Resolve()
        {
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (movement == null)
                movement = GetComponent<PlayerMovement>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
        }

        private static void GameplayEventsRaiseExhausted()
        {
            GlobalGameplayEvents.Message("Sin resistencia");
        }

        /// <summary>
        /// Small bridge so the Player assembly stays independent from the Gameplay
        /// assembly. The gameplay module registers the actual listener at startup.
        /// </summary>
        public static class GameplayEventsBridge
        {
            public static System.Action<float> LowStaminaShake;
            public static System.Action<string> Message;

            public static void RequestLowStaminaShake(float amount) => LowStaminaShake?.Invoke(amount);
        }

        private static class GlobalGameplayEvents
        {
            public static void Message(string text) => GameplayEventsBridge.Message?.Invoke(text);
        }
    }
}
