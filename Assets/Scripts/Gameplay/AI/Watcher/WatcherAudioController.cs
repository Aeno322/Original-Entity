using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Audio controller and Animation Event receiver for ENTITY 01 — THE WATCHER.
    /// Drives 3D footsteps, closet claw scrapes, 2D attack stinger (Ataque watcher.mp3),
    /// stalk/closet rasps, and continuous gaze corruption drone (Estatica.mp3).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherAudioController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WatcherController watcher;
        [SerializeField] private WatcherVisualCorruption visualCorruption;

        [Header("Clips")]
        [SerializeField] private AudioClip attackStingerClip;
        [SerializeField] private AudioClip footstepClip;
        [SerializeField] private AudioClip closetScrapeClip;
        [SerializeField] private AudioClip gazeDroneClip;
        [SerializeField] private AudioClip raspClip;
        [SerializeField] private AudioClip exhaleClip;

        private AudioSource _spatialSource;
        private AudioSource _stinger2DSource;
        private AudioSource _drone2DSource;
        private float _lastAttackSoundTime = -10f;

        private void Awake()
        {
            if (watcher == null) watcher = GetComponent<WatcherController>();
            if (visualCorruption == null) visualCorruption = GetComponent<WatcherVisualCorruption>();
            EnsureAudioSources();
        }

        private void OnEnable()
        {
            if (watcher != null)
            {
                watcher.OnWatcherAttackStarted += HandleAttackStarted;
                watcher.OnWatcherPlayerCaught += HandlePlayerCaught;
                watcher.OnWatcherBecameAggressive += HandleBecameAggressive;
                watcher.OnWatcherClosetInspectionStarted += HandleClosetInspectionStarted;
                watcher.OnWatcherClosetInspectionSurvived += HandleClosetInspectionSurvived;
                watcher.OnWatcherDoorBanged += HandleDoorBanged;
            }
        }

        private void OnDisable()
        {
            if (watcher != null)
            {
                watcher.OnWatcherAttackStarted -= HandleAttackStarted;
                watcher.OnWatcherPlayerCaught -= HandlePlayerCaught;
                watcher.OnWatcherBecameAggressive -= HandleBecameAggressive;
                watcher.OnWatcherClosetInspectionStarted -= HandleClosetInspectionStarted;
                watcher.OnWatcherClosetInspectionSurvived -= HandleClosetInspectionSurvived;
                watcher.OnWatcherDoorBanged -= HandleDoorBanged;
            }
            if (_drone2DSource != null && _drone2DSource.isPlaying)
                _drone2DSource.Stop();
        }

        private void Update()
        {
            UpdateGazeDrone();
        }

        public void ConfigureClips(
            AudioClip attackClip,
            AudioClip stepClip,
            AudioClip scrapeClip,
            AudioClip droneClip,
            AudioClip aggressiveRaspClip,
            AudioClip surviveExhaleClip)
        {
            attackStingerClip = attackClip;
            footstepClip = stepClip;
            closetScrapeClip = scrapeClip;
            gazeDroneClip = droneClip;
            raspClip = aggressiveRaspClip;
            exhaleClip = surviveExhaleClip;
        }

        /// <summary>Animation Event receiver on locomotion clips (0.25 and 0.75).</summary>
        public void OnWatcherFootstep()
        {
            if (footstepClip != null && _spatialSource != null)
            {
                bool chasing = watcher != null && watcher.CurrentState == WatcherState.Chasing;
                _spatialSource.minDistance = 2f;
                _spatialSource.maxDistance = 18f;
                _spatialSource.pitch = Random.Range(0.68f, 0.78f);
                _spatialSource.PlayOneShot(footstepClip, chasing ? 0.85f : 0.45f);
            }
            if (visualCorruption != null)
                visualCorruption.TriggerFootstepShake();
        }

        /// <summary>Animation Event receiver on Attack_Lunge clip (~0.40).</summary>
        public void OnWatcherAttackHit()
        {
            PlayAttackStinger();
            if (visualCorruption != null)
                visualCorruption.TriggerAttackSpike();
        }

        /// <summary>Animation Event receiver on Closet_Inspect clip (0.32 and 0.75).</summary>
        public void OnWatcherClosetScrape()
        {
            if (closetScrapeClip != null && _spatialSource != null)
            {
                _spatialSource.minDistance = 1f;
                _spatialSource.maxDistance = 12f;
                _spatialSource.pitch = 0.72f;
                _spatialSource.PlayOneShot(closetScrapeClip, 0.80f);
            }
            if (visualCorruption != null)
                visualCorruption.TriggerClosetScrapePulse();
        }

        private void PlayAttackStinger()
        {
            if (Time.time - _lastAttackSoundTime < 0.25f) return;
            _lastAttackSoundTime = Time.time;
            if (attackStingerClip != null && _stinger2DSource != null)
            {
                _stinger2DSource.pitch = 1f;
                _stinger2DSource.PlayOneShot(attackStingerClip, 0.95f);
            }
        }

        private void UpdateGazeDrone()
        {
            if (_drone2DSource == null || gazeDroneClip == null || watcher == null) return;

            float att = Mathf.Clamp01(watcher.AttentionLevel);
            WatcherState state = watcher.CurrentState;

            float targetVol = 0f;
            if (state == WatcherState.Chasing) targetVol = 0.55f;
            else if (state == WatcherState.InspectingCloset) targetVol = 0.42f;
            else if (state == WatcherState.Aggressive) targetVol = 0.50f;
            else if (state == WatcherState.Exposed) targetVol = 0.38f;
            else if (state != WatcherState.Dormant) targetVol = Mathf.Lerp(0f, 0.50f, att);

            if (targetVol > 0.01f)
            {
                if (_drone2DSource.clip != gazeDroneClip) _drone2DSource.clip = gazeDroneClip;
                if (!_drone2DSource.isPlaying) _drone2DSource.Play();
                _drone2DSource.pitch = Mathf.Lerp(0.75f, 1.15f, att);
                _drone2DSource.volume = Mathf.MoveTowards(_drone2DSource.volume, targetVol, Time.deltaTime * 1.5f);
            }
            else if (_drone2DSource.isPlaying)
            {
                _drone2DSource.volume = Mathf.MoveTowards(_drone2DSource.volume, 0f, Time.deltaTime * 1.5f);
                if (_drone2DSource.volume <= 0.005f) _drone2DSource.Stop();
            }
        }

        private void EnsureAudioSources()
        {
            if (_spatialSource == null)
            {
                _spatialSource = gameObject.AddComponent<AudioSource>();
                _spatialSource.playOnAwake = false;
                _spatialSource.loop = false;
                _spatialSource.spatialBlend = 1f;
                _spatialSource.minDistance = 2f;
                _spatialSource.maxDistance = 18f;
                _spatialSource.rolloffMode = AudioRolloffMode.Logarithmic;
            }
            if (_stinger2DSource == null)
            {
                _stinger2DSource = gameObject.AddComponent<AudioSource>();
                _stinger2DSource.playOnAwake = false;
                _stinger2DSource.loop = false;
                _stinger2DSource.spatialBlend = 0f;
            }
            if (_drone2DSource == null)
            {
                _drone2DSource = gameObject.AddComponent<AudioSource>();
                _drone2DSource.playOnAwake = false;
                _drone2DSource.loop = true;
                _drone2DSource.spatialBlend = 0f;
                _drone2DSource.volume = 0f;
            }
        }

        private void HandleAttackStarted(WatcherController sender) => PlayAttackStinger();
        private void HandlePlayerCaught(WatcherController sender, PlayerContext player) => PlayAttackStinger();

        private void HandleBecameAggressive(WatcherController sender)
        {
            PlayRasp(raspClip, 0.62f, 0.55f);
        }

        private void HandleClosetInspectionStarted(WatcherController sender, HidingSpot spot)
        {
            PlayRasp(raspClip, 0.62f, 0.55f);
        }

        private void HandleClosetInspectionSurvived(WatcherController sender, HidingSpot spot)
        {
            PlayRasp(exhaleClip != null ? exhaleClip : raspClip, 0.58f, 0.45f);
        }

        private void HandleDoorBanged(WatcherController sender, Vector3 doorPos)
        {
            if (closetScrapeClip != null && _spatialSource != null)
            {
                _spatialSource.minDistance = 2f;
                _spatialSource.maxDistance = 18f;
                _spatialSource.pitch = 0.68f;
                _spatialSource.PlayOneShot(closetScrapeClip, 0.90f);
            }
            if (visualCorruption != null)
                visualCorruption.TriggerClosetScrapePulse();
        }

        private void PlayRasp(AudioClip clip, float pitch, float volume)
        {
            if (clip == null || _spatialSource == null) return;
            _spatialSource.minDistance = 1.5f;
            _spatialSource.maxDistance = 14f;
            _spatialSource.pitch = pitch;
            _spatialSource.PlayOneShot(clip, volume);
        }
    }
}
