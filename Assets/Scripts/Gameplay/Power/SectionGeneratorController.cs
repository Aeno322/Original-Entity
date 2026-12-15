using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    public enum GeneratorState
    {
        Off,
        Starting,
        Running
    }

    public enum GeneratorShutdownReason
    {
        External,
        ControlledEvent,
        RandomSchedule,
        StartupCancelled
    }

    /// <summary>
    /// Generator owned by a section power system. Starts running, supports a
    /// configurable 3-5 second manual startup with cancellation and exposes
    /// spatial audio for running, startup, shutdown and cancellation. Interacting
    /// with a generator that is already running has no effect.
    /// </summary>
    [DefaultExecutionOrder(-120)]
    [DisallowMultipleComponent]
    public sealed class SectionGeneratorController : PowerSource, IInteractable
    {
        [Header("Identity")]
        [SerializeField] private string generatorId = "generator";
        [SerializeField] private string sectionId = "section";
        [SerializeField] private string displayName = "Generador";
        [SerializeField] private bool startsOn = true;
        [SerializeField] private bool managedByLabScheduler;

        [Header("Startup")]
        [SerializeField, Range(3f, 5f)] private float startupDuration = 4f;
        [SerializeField] private bool allowCancelDuringStartup = true;

        [Header("Audio")]
        [SerializeField] private AudioClip runningLoopClip;
        [SerializeField] private AudioClip shutdownClip;
        [SerializeField, Range(0f, 1f)] private float runningVolume = 0.65f;
        [SerializeField, Range(0f, 1f)] private float startupVolumeFactor = 0.35f;
        [SerializeField, Range(0f, 1f)] private float shutdownVolume = 0.85f;
        [SerializeField, Min(0f)] private float minDistance = 2f;
        [SerializeField, Min(0.1f)] private float maxDistance = 28f;
        [SerializeField] private AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;

        private GeneratorState _state = GeneratorState.Off;
        private float _startupEndsAt;
        private AudioSource _audioSource;

        public GeneratorState State => _state;
        public bool IsRunning => _state == GeneratorState.Running;
        public bool IsStarting => _state == GeneratorState.Starting;
        public bool IsOff => _state == GeneratorState.Off;
        public string GeneratorId => generatorId;
        public string SectionId => sectionId;
        public string DisplayName => displayName;
        public bool ManagedByLabScheduler => managedByLabScheduler;
        public float StartupDuration => startupDuration;
        public float StartupProgress => _state == GeneratorState.Starting
            ? Mathf.Clamp01(1f - Mathf.Max(0f, _startupEndsAt - Time.time) / Mathf.Max(0.05f, startupDuration))
            : (_state == GeneratorState.Running ? 1f : 0f);

        public override bool IsOnline => _state == GeneratorState.Running;
        public override float AvailableCapacity => IsOnline ? Mathf.Max(0f, capacityWatts) : 0f;
        public override float CapacityWatts => Mathf.Max(0f, capacityWatts);

        public event Action<SectionGeneratorController> StateChanged;
        public event Action<SectionGeneratorController> Restarted;
        public event Action<SectionGeneratorController, GeneratorShutdownReason> Shutdown;

        private void Awake()
        {
            if (string.IsNullOrWhiteSpace(sourceId))
                sourceId = generatorId;
            if (string.IsNullOrWhiteSpace(generatorId))
                generatorId = name;
            if (string.IsNullOrWhiteSpace(sectionId))
                sectionId = "section";
            _state = startsOn ? GeneratorState.Running : GeneratorState.Off;
            EnsureAudioSource();
        }

        protected override void OnEnable()
        {
            base.OnEnable();
        }

        protected override void OnDisable()
        {
            base.OnDisable();
            StopAudio();
        }

        private void Start()
        {
            if (_state == GeneratorState.Running)
                BeginLoopAudio(1f);
        }

        private void Update()
        {
            if (_state != GeneratorState.Starting)
                return;

            float progress = StartupProgress;
            if (_audioSource != null && _audioSource.isPlaying && _audioSource.clip == runningLoopClip)
                _audioSource.volume = Mathf.Lerp(startupVolumeFactor, 1f, progress) * runningVolume;

            if (Time.time >= _startupEndsAt)
                CompleteStartup();
        }

        public bool CanInteract(InteractionContext context) => true;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            switch (_state)
            {
                case GeneratorState.Running:
                    return new[]
                    {
                        new InteractionAction(InteractionType.Deactivate, "En funcionamiento", "E", false,
                            "El generador ya está en marcha")
                    };
                case GeneratorState.Starting:
                    return new[]
                    {
                        new InteractionAction(InteractionType.Deactivate, "Cancelar arranque", "E",
                            allowCancelDuringStartup,
                            allowCancelDuringStartup ? null : "Arranque en curso")
                    };
                default:
                    return new[]
                    {
                        new InteractionAction(InteractionType.Activate, "Encender generador", "E", true, null)
                    };
            }
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            if (type != InteractionType.Activate && type != InteractionType.Deactivate &&
                type != InteractionType.Use)
                return false;

            if (_state == GeneratorState.Running)
                return false; // Interacting with a running generator is a no-op.

            if (_state == GeneratorState.Starting)
            {
                if (!allowCancelDuringStartup)
                    return false;
                CancelStartup();
                return true;
            }

            BeginStartup();
            return true;
        }

        /// <summary>Starts the 3-5 s startup sequence. Ignored if already starting/running.</summary>
        public bool BeginStartup()
        {
            if (_state != GeneratorState.Off)
                return false;
            _state = GeneratorState.Starting;
            _startupEndsAt = Time.time + Mathf.Max(0.05f, startupDuration);
            BeginLoopAudio(startupVolumeFactor);
            GameplayEvents.Message("Arrancando generador...");
            GameplayEvents.RaiseNoise(transform.position, 1.2f, gameObject);
            StateChanged?.Invoke(this);
            return true;
        }

        private void CompleteStartup()
        {
            if (_state != GeneratorState.Starting)
                return;
            _state = GeneratorState.Running;
            BeginLoopAudio(1f);
            NotifyChanged();
            GameplayEvents.Message("Generador en marcha");
            GameplayEvents.RaiseNoise(transform.position, 1.0f, gameObject);
            var evt = new PowerSectionEvent(sectionId, generatorId, transform.position,
                GeneratorShutdownReason.External);
            StateChanged?.Invoke(this);
            GameplayEvents.RaiseOnGeneratorRestarted(evt);
            Restarted?.Invoke(this);
        }

        /// <summary>Cancels an in-progress startup, returning the generator to Off.</summary>
        public bool CancelStartup()
        {
            if (_state != GeneratorState.Starting)
                return false;
            _state = GeneratorState.Off;
            StopLoopAndPlayShutdown();
            GameplayEvents.Message("Arranque cancelado");
            StateChanged?.Invoke(this);
            return true;
        }

        /// <summary>Immediate shutdown from a controlled event or the central lab scheduler.</summary>
        public bool TriggerShutdown(GeneratorShutdownReason reason)
        {
            if (_state == GeneratorState.Off)
                return false;

            _state = GeneratorState.Off;
            StopLoopAndPlayShutdown();
            NotifyChanged();
            GameplayEvents.Message("Generador detenido");
            GameplayEvents.RaiseNoise(transform.position, 1.1f, gameObject);
            var evt = new PowerSectionEvent(sectionId, generatorId, transform.position, reason);
            StateChanged?.Invoke(this);
            GameplayEvents.RaiseOnGeneratorShutdown(evt);
            Shutdown?.Invoke(this, reason);
            return true;
        }

        private void EnsureAudioSource()
        {
            _audioSource = GetComponent<AudioSource>();
            if (_audioSource == null)
                _audioSource = gameObject.AddComponent<AudioSource>();
            _audioSource.playOnAwake = false;
            _audioSource.spatialBlend = 1f;
            _audioSource.rolloffMode = rolloffMode;
            _audioSource.minDistance = Mathf.Max(0f, minDistance);
            _audioSource.maxDistance = Mathf.Max(minDistance + 0.1f, maxDistance);
            _audioSource.dopplerLevel = 0f;
            _audioSource.loop = true;
            _audioSource.volume = runningVolume;
        }

        private void BeginLoopAudio(float volumeFactor)
        {
            if (_audioSource == null)
                return;
            if (runningLoopClip == null)
            {
                _audioSource.Stop();
                _audioSource.clip = null;
                return;
            }

            _audioSource.loop = true;
            _audioSource.volume = Mathf.Clamp01(volumeFactor * runningVolume);
            if (_audioSource.isPlaying && _audioSource.clip == runningLoopClip)
                return; // Guard against duplicated playback.

            _audioSource.clip = runningLoopClip;
            _audioSource.Play();
        }

        private void StopLoopAndPlayShutdown()
        {
            if (_audioSource == null)
                return;

            _audioSource.Stop();
            _audioSource.loop = false;
            _audioSource.clip = null;
            if (shutdownClip != null)
                _audioSource.PlayOneShot(shutdownClip, Mathf.Clamp01(shutdownVolume));
        }

        private void StopAudio()
        {
            if (_audioSource == null)
                return;
            _audioSource.Stop();
            _audioSource.loop = false;
            _audioSource.clip = null;
        }

        private void OnDestroy() => StopAudio();

        public void Configure(string id, string owningSectionId, string label, bool startRunning,
            float startupSeconds, bool managedByScheduler, AudioClip loopClip, AudioClip offClip)
        {
            generatorId = id;
            sectionId = owningSectionId;
            displayName = label;
            startsOn = startRunning;
            startupDuration = Mathf.Clamp(startupSeconds, 3f, 5f);
            managedByLabScheduler = managedByScheduler;
            runningLoopClip = loopClip;
            shutdownClip = offClip;
            sourceId = id;
        }
    }
}
