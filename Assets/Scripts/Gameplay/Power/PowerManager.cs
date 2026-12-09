using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Global energy authority. It aggregates sources, allocates limited capacity
    /// by circuit priority, drains/recharges batteries and publishes changes once.
    /// Devices never talk to each other directly; they react to circuit events.
    /// </summary>
    [DefaultExecutionOrder(-300)]
    [DisallowMultipleComponent]
    public sealed class PowerManager : MonoBehaviour
    {
        public static PowerManager Instance { get; private set; }

        [Header("Simulation")]
        [SerializeField, Min(0.05f)] private float recalculationInterval = 0.25f;
        [SerializeField] private bool logAllocation;

        private static readonly List<PowerCircuit> Circuits = new List<PowerCircuit>(32);
        private static readonly List<PowerSource> Sources = new List<PowerSource>(8);
        private static readonly List<PowerCircuit> SortedCircuits = new List<PowerCircuit>(32);

        private float _nextRecalculation;
        private float _lastServedLoad;
        private bool _lastHadPrimary;

        public float LastServedLoad => _lastServedLoad;
        public bool HasPrimarySupply => AnyPrimaryOnline();
        public float TotalCapacity => CalculateCapacity();
        public IReadOnlyList<PowerCircuit> AllCircuits => Circuits;

        public event Action<bool> GridAvailabilityChanged;
        public event Action<float, float> LoadChanged;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void Start()
        {
            Recalculate();
        }

        private void Update()
        {
            if (Time.time < _nextRecalculation)
                return;
            _nextRecalculation = Time.time + recalculationInterval;

            bool primary = AnyPrimaryOnline();
            if (primary)
            {
                for (int i = 0; i < Sources.Count; i++)
                {
                    if (Sources[i] is BatteryBackup battery)
                        battery.Recharge(recalculationInterval);
                }
            }
            else if (_lastServedLoad > 0f)
            {
                float totalAvailable = CalculateCapacity();
                for (int i = 0; i < Sources.Count; i++)
                {
                    if (Sources[i] is BatteryBackup battery && battery.IsOnline)
                    {
                        float share = totalAvailable > 0.01f
                            ? battery.AvailableCapacity / totalAvailable
                            : 0f;
                        battery.Draw(_lastServedLoad * share, recalculationInterval);
                    }
                }
            }

            if (primary != _lastHadPrimary)
            {
                _lastHadPrimary = primary;
                GridAvailabilityChanged?.Invoke(primary);
            }

            Recalculate();
        }

        public static void RegisterCircuit(PowerCircuit circuit)
        {
            if (circuit != null && !Circuits.Contains(circuit))
            {
                Circuits.Add(circuit);
                Instance?.Recalculate();
            }
        }

        public static void UnregisterCircuit(PowerCircuit circuit) => Circuits.Remove(circuit);

        public static void RegisterSource(PowerSource source)
        {
            if (source != null && !Sources.Contains(source))
            {
                Sources.Add(source);
                Instance?.Recalculate();
            }
        }

        public static void UnregisterSource(PowerSource source) => Sources.Remove(source);

        public bool IsCircuitPowered(string circuitId)
        {
            for (int i = 0; i < Circuits.Count; i++)
            {
                if (Circuits[i] != null && Circuits[i].CircuitId == circuitId)
                    return Circuits[i].IsPowered;
            }
            return false;
        }

        public PowerCircuit GetCircuit(string circuitId)
        {
            for (int i = 0; i < Circuits.Count; i++)
            {
                if (Circuits[i] != null && Circuits[i].CircuitId == circuitId)
                    return Circuits[i];
            }
            return null;
        }

        public void SetCircuitActive(string circuitId, bool active)
        {
            PowerCircuit circuit = GetCircuit(circuitId);
            if (circuit != null)
                circuit.SetActive(active);
            Recalculate();
        }

        public void SetAllCircuitsActive(bool active)
        {
            for (int i = 0; i < Circuits.Count; i++)
                Circuits[i]?.SetActive(active);
            Recalculate();
        }

        /// <summary>Requests an immediate reallocation (fuses, generators, failures).</summary>
        public void Recalculate()
        {
            SortedCircuits.Clear();
            for (int i = 0; i < Circuits.Count; i++)
            {
                if (Circuits[i] != null)
                    SortedCircuits.Add(Circuits[i]);
            }
            SortedCircuits.Sort((a, b) => b.Priority.CompareTo(a.Priority));

            float remaining = CalculateCapacity();
            float served = 0f;

            for (int i = 0; i < SortedCircuits.Count; i++)
            {
                PowerCircuit circuit = SortedCircuits[i];
                bool powered = false;
                if (circuit.IsActive)
                {
                    if (circuit.Consumption <= 0.001f)
                    {
                        powered = remaining > 0.001f || !HasAnySourceOnline();
                    }
                    else if (remaining >= circuit.Consumption)
                    {
                        powered = true;
                        remaining -= circuit.Consumption;
                        served += circuit.Consumption;
                    }
                }

                circuit.ApplyPower(powered);
            }

            _lastServedLoad = served;
            float capacity = CalculateCapacity();
            LoadChanged?.Invoke(served, capacity);

            if (logAllocation)
                Debug.Log($"[Power] served {served:F0}W / {capacity:F0}W, primary={AnyPrimaryOnline()}");
        }

        private static float CalculateCapacity()
        {
            bool primary = AnyPrimaryOnline();
            float total = 0f;
            for (int i = 0; i < Sources.Count; i++)
            {
                PowerSource source = Sources[i];
                if (source == null || !source.IsOnline)
                    continue;
                if (primary && source.IsBattery)
                    continue;
                total += source.AvailableCapacity;
            }
            return total;
        }

        private static bool AnyPrimaryOnline()
        {
            for (int i = 0; i < Sources.Count; i++)
            {
                PowerSource source = Sources[i];
                if (source != null && source.IsOnline && !source.IsBattery && source.AvailableCapacity > 0.01f)
                    return true;
            }
            return false;
        }

        private static bool HasAnySourceOnline()
        {
            for (int i = 0; i < Sources.Count; i++)
            {
                if (Sources[i] != null && Sources[i].IsOnline && Sources[i].AvailableCapacity > 0.01f)
                    return true;
            }
            return false;
        }

        public string GetDiagnostics()
        {
            int active = 0;
            for (int i = 0; i < Circuits.Count; i++)
            {
                if (Circuits[i] != null && Circuits[i].IsPowered)
                    active++;
            }
            return $"Fuentes: {Sources.Count} | Circuitos alimentados: {active}/{Circuits.Count} | " +
                   $"Carga: {_lastServedLoad:F0}W | Capacidad: {CalculateCapacity():F0}W";
        }
    }



}
