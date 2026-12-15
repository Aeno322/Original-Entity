using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Single central scheduler for the three laboratory generators. Schedules a
    /// random shutdown between minDelay and maxDelay seconds, never shuts down
    /// more than one generator at a time and only reschedules after the active
    /// generator has completed its restart sequence.
    /// </summary>
    [DefaultExecutionOrder(-130)]
    [DisallowMultipleComponent]
    public sealed class LabGeneratorScheduler : MonoBehaviour
    {
        [Header("Generators")]
        [SerializeField] private SectionGeneratorController[] generators;

        [Header("Timing (seconds)")]
        [SerializeField, Min(0f)] private float minDelay = 60f;
        [SerializeField, Min(0f)] private float maxDelay = 180f;

        [Header("Behaviour")]
        [SerializeField] private bool startSchedulingOnStart = true;
        [SerializeField] private bool logScheduling;

        private SectionGeneratorController _activeOutage;
        private bool _scheduled;
        private float _nextShutdownTime = -1f;

        public SectionGeneratorController ActiveOutageGenerator => _activeOutage;
        public bool IsWaitingForRestart => _activeOutage != null;
        public bool HasScheduledShutdown => _scheduled;
        public float NextShutdownTime => _nextShutdownTime;
        public float SecondsUntilNextShutdown => _scheduled ? Mathf.Max(0f, _nextShutdownTime - Time.time) : -1f;
        public float MinDelay => minDelay;
        public float MaxDelay => maxDelay;
        public SectionGeneratorController[] Generators => generators;

        private void OnEnable()
        {
            if (generators == null)
                return;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null)
                    generators[i].Restarted += OnGeneratorRestarted;
            }
        }

        private void OnDisable()
        {
            if (generators == null)
                return;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null)
                    generators[i].Restarted -= OnGeneratorRestarted;
            }
        }

        private void Start()
        {
            if (startSchedulingOnStart)
                ScheduleNext();
        }

        private void Update()
        {
            if (!_scheduled || _activeOutage != null)
                return;
            if (Time.time < _nextShutdownTime)
                return;
            TriggerRandomShutdownNow();
        }

        private void OnGeneratorRestarted(SectionGeneratorController generator)
        {
            if (_activeOutage == generator || _activeOutage == null)
                _activeOutage = null;
            if (isActiveAndEnabled && !_scheduled)
                ScheduleNext();
        }

        private void ScheduleNext()
        {
            if (_activeOutage != null)
                return;
            float low = Mathf.Max(0f, Mathf.Min(minDelay, maxDelay));
            float high = Mathf.Max(low, Mathf.Max(minDelay, maxDelay));
            float delay = Random.Range(low, high);
            _nextShutdownTime = Time.time + delay;
            _scheduled = true;
            if (logScheduling)
                Debug.Log($"[LabPowerScheduler] Next random shutdown in {delay:F1}s", this);
        }

        /// <summary>Shuts down one random online generator immediately (used by tests/events).</summary>
        public bool TriggerRandomShutdownNow()
        {
            if (_activeOutage != null)
                return false;

            int onlineCount = 0;
            if (generators != null)
            {
                for (int i = 0; i < generators.Length; i++)
                {
                    if (generators[i] != null && generators[i].IsOnline)
                        onlineCount++;
                }
            }
            if (onlineCount == 0)
            {
                ScheduleNext();
                return false;
            }

            int pick = Random.Range(0, onlineCount);
            SectionGeneratorController selected = null;
            for (int i = 0; i < generators.Length; i++)
            {
                SectionGeneratorController candidate = generators[i];
                if (candidate == null || !candidate.IsOnline)
                    continue;
                if (pick == 0)
                {
                    selected = candidate;
                    break;
                }
                pick--;
            }
            if (selected == null)
                return false;

            _activeOutage = selected;
            _scheduled = false;
            _nextShutdownTime = -1f;
            bool shutDown = selected.TriggerShutdown(GeneratorShutdownReason.RandomSchedule);
            if (!shutDown)
            {
                _activeOutage = null;
                ScheduleNext();
                return false;
            }
            if (logScheduling)
                Debug.Log($"[LabPowerScheduler] Random shutdown -> {selected.GeneratorId}", this);
            return true;
        }

        public void Configure(SectionGeneratorController[] registeredGenerators, float minimumDelay, float maximumDelay,
            bool scheduleOnStart = true, bool log = false)
        {
            generators = registeredGenerators;
            minDelay = Mathf.Max(0f, minimumDelay);
            maxDelay = Mathf.Max(minDelay, maximumDelay);
            startSchedulingOnStart = scheduleOnStart;
            logScheduling = log;
        }

        private void OnValidate()
        {
            minDelay = Mathf.Max(0f, minDelay);
            maxDelay = Mathf.Max(minDelay, maxDelay);
        }
    }
}
