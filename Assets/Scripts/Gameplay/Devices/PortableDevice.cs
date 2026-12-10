using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Reusable powered handheld device: battery, drain, low-battery behaviour and
    /// on/off state. Flashlight and radio share it without duplicating logic.
    /// </summary>
    public abstract class PortableDevice : MonoBehaviour, IUsableItem, IReloadableDevice
    {
        [Header("Device")]
        [SerializeField] protected string deviceName = "Dispositivo";
        [SerializeField] protected bool startsOn;

        [Header("Battery")]
        [SerializeField, Min(1f)] protected float maxBattery = 100f;
        [SerializeField, Min(0f)] protected float battery = 100f;
        [SerializeField, Min(0f)] protected float drainPerSecond = 1.2f;
        [SerializeField] protected string batteryItemId = "battery_cell";
        [SerializeField, Min(0f)] protected float lowBatteryThreshold = 20f;

        protected bool _on;
        private float _lowBatteryNoticeAt = -100f;

        public bool IsOn => _on;
        public float Battery => battery;
        public float BatteryNormalized => maxBattery > 0.001f ? Mathf.Clamp01(battery / maxBattery) : 0f;
        public bool HasBattery => battery > 0.01f;
        public string DeviceName => deviceName;

        protected virtual void Awake()
        {
            battery = Mathf.Clamp(battery, 0f, maxBattery);
            _on = startsOn && HasBattery;
            ApplyState(_on);
        }

        protected virtual void Update()
        {
            if (!_on)
                return;

            if (drainPerSecond > 0f)
            {
                battery = Mathf.Max(0f, battery - drainPerSecond * Time.deltaTime);
                if (battery <= 0.01f)
                {
                    SetOn(false);
                    GameplayEvents.Message(deviceName + ": batería agotada");
                    return;
                }

                if (battery <= lowBatteryThreshold && Time.time - _lowBatteryNoticeAt > 12f)
                {
                    _lowBatteryNoticeAt = Time.time;
                    GameplayEvents.Message(deviceName + ": batería baja");
                }
            }

            OnDeviceUpdate();
        }

        public void UseItem(PlayerContext player)
        {
            if (!_on && !HasBattery)
            {
                GameplayEvents.Message("Sin batería");
                return;
            }
            SetOn(!_on);
            GameplayEvents.Message(deviceName + (_on ? ": encendida" : ": apagada"));
        }

        public virtual bool Reload(PlayerContext player)
        {
            if (player == null || player.Inventory == null)
                return false;
            if (battery >= maxBattery - 0.01f)
            {
                GameplayEvents.Message(deviceName + ": batería completa");
                return false;
            }
            if (!player.Inventory.Has(batteryItemId))
            {
                GameplayEvents.Message("No hay batería compatible");
                return false;
            }

            if (!player.Inventory.Remove(batteryItemId))
                return false;
            battery = maxBattery;
            GameplayEvents.Message(deviceName + ": batería sustituida");
            return true;
        }

        public void SetOn(bool on)
        {
            if (_on == on)
                return;
            _on = on;
            ApplyState(on);
        }

        public void SetBattery(float amount)
        {
            battery = Mathf.Clamp(amount, 0f, maxBattery);
            if (_on && battery <= 0f)
                SetOn(false);
        }

        protected abstract void ApplyState(bool on);

        protected virtual void OnDeviceUpdate() { }
    }


}
