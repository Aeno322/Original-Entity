using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>A logical electrical circuit with priority, consumption and devices.</summary>
    [DisallowMultipleComponent]
    public sealed class PowerCircuit : MonoBehaviour
    {
        [Header("Identity")]
        [SerializeField] private string circuitId = "main";
        [SerializeField] private string displayName = "Circuito principal";

        [Header("State")]
        [SerializeField] private bool startsActive = true;
        [SerializeField, Min(0f)] private float consumptionWatts = 120f;
        [SerializeField] private int priority;
        [SerializeField] private bool powered;

        private UniqueId _uniqueId;
        private bool _active;

        public string CircuitId => string.IsNullOrWhiteSpace(circuitId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : circuitId;
        public string DisplayName => displayName;
        public float Consumption => consumptionWatts;
        public int Priority => priority;
        public bool IsActive => _active;
        public bool IsPowered => powered;
        public bool IsPoweredNow => PowerManager.Instance != null
            ? PowerManager.Instance.IsCircuitPowered(CircuitId)
            : powered;

        public event System.Action<bool> PowerChanged;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _active = startsActive;
        }

        private void OnEnable() => PowerManager.RegisterCircuit(this);
        private void OnDisable() => PowerManager.UnregisterCircuit(this);

        public void SetActive(bool active)
        {
            if (_active == active)
                return;
            _active = active;
            if (PowerManager.Instance != null)
                PowerManager.Instance.Recalculate();
            else
                ApplyPower(active);
            GameplayEvents.RaiseNoise(transform.position, 0.6f, gameObject);
        }

        public void Toggle() => SetActive(!_active);

        /// <summary>Called by the PowerManager only while allocating capacity.</summary>
        public void ApplyPower(bool hasPower)
        {
            if (powered == hasPower)
                return;
            powered = hasPower;
            PowerChanged?.Invoke(powered);
            GameplayEvents.RaiseCircuitPower(CircuitId, powered);
        }

        public void Configure(string id, float watts, int circuitPriority, bool active)
        {
            circuitId = id;
            consumptionWatts = Mathf.Max(0f, watts);
            priority = circuitPriority;
            startsActive = active;
            _active = active;
        }

        public override string ToString() => $"Circuit({CircuitId}, active={_active}, powered={powered})";
    }

}
