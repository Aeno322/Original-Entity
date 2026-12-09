using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Battery/UPS that supplies circuits automatically when mains fail.</summary>
    [DisallowMultipleComponent]
    public sealed class BatteryBackup : PowerSource, IInteractable, ISaveable
    {
        [Header("Battery")]
        [SerializeField, Min(1f)] private float capacityWattHours = 180f;
        [SerializeField, Min(0f)] private float chargeWattHours = 180f;
        [SerializeField, Min(0f)] private float rechargeWatts = 220f;
        [SerializeField, Min(1f)] private float outputWatts = 900f;
        [SerializeField] private bool enabledBackup = true;
        [SerializeField] private bool startsCharged = true;

        private UniqueId _uniqueId;

        public override bool IsBattery => true;
        public override bool IsOnline => enabledBackup && chargeWattHours > 0.01f;
        public override float AvailableCapacity => IsOnline ? outputWatts : 0f;
        public float ChargeWattHours => chargeWattHours;
        public float CapacityWattHours => capacityWattHours;
        public float ChargeNormalized => capacityWattHours > 0.001f ? Mathf.Clamp01(chargeWattHours / capacityWattHours) : 0f;
        public float RemainingSeconds
        {
            get
            {
                if (PowerManager.Instance == null)
                    return 0f;
                float load = Mathf.Max(1f, PowerManager.Instance.LastServedLoad);
                return chargeWattHours * 3600f / load;
            }
        }

        public string DisplayName => "Batería / UPS";

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (string.IsNullOrWhiteSpace(sourceId))
                sourceId = "battery";
            if (!startsCharged)
                chargeWattHours = 0f;
        }

        protected override void OnEnable()
        {
            base.OnEnable();
            SaveManager.Register(this);
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            SaveManager.Unregister(this);
        }

        public void Draw(float watts, float seconds)        {
            if (watts <= 0f || seconds <= 0f)
                return;

            float before = chargeWattHours;
            chargeWattHours = Mathf.Max(0f, chargeWattHours - watts * seconds / 3600f);
            if (before > 0.01f && chargeWattHours <= 0.01f)
                GameplayEvents.Message("Batería de respaldo agotada");
        }

        public void Recharge(float seconds)
        {
            if (seconds <= 0f || chargeWattHours >= capacityWattHours)
                return;
            chargeWattHours = Mathf.Min(capacityWattHours, chargeWattHours + rechargeWatts * seconds / 3600f);
        }

        public void SetCharge(float wattHours)
        {
            chargeWattHours = Mathf.Clamp(wattHours, 0f, capacityWattHours);
            NotifyChanged();
        }

        public void SetEnabled(bool value)
        {
            enabledBackup = value;
            NotifyChanged();
        }

        public bool CanInteract(InteractionContext context) => true;

        public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Activate,
                    enabledBackup ? "Desactivar respaldo" : "Activar respaldo", "E")
            };
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            SetEnabled(!enabledBackup);
            GameplayEvents.Message(enabledBackup ? "Respaldo activado" : "Respaldo desactivado");
            return true;
        }

        public string CaptureState()
        {
            return JsonUtility.ToJson(new State { charge = chargeWattHours, enabled = enabledBackup });
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;
            chargeWattHours = Mathf.Clamp(state.charge, 0f, capacityWattHours);
            enabledBackup = state.enabled;
            NotifyChanged();
        }

        public string SaveId => _uniqueId != null ? "battery:" + _uniqueId.Id : "battery";

        [System.Serializable]
        private sealed class State
        {
            public float charge;
            public bool enabled;
        }
    }

}
