using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Configurable fear/fatigue feedback: breathing, camera micro-shake and tension
    /// scaling. It only requests camera effects through the event bus, never touching
    /// physics or collisions.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FearSystem : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private AudioSource breathingSource;
        [SerializeField] private AudioClip breathingClip2D;

        [Header("Fear")]
        [SerializeField, Min(1f)] private float maxFear = 100f;
        [SerializeField, Min(0f)] private float alarmFearPerSecond = 12f;
        [SerializeField, Min(0f)] private float entityFearPerSecond = 8f;
        [SerializeField, Min(0f)] private float darknessFearPerSecond = 2.5f;
        [SerializeField, Min(0f)] private float recoveryPerSecond = 4f;
        [SerializeField, Min(1f)] private float entityFearDistance = 10f;

        [Header("Feedback")]
        [SerializeField, Min(0f)] private float shakeInterval = 5f;
        [SerializeField, Range(0f, 1f)] private float maxShakeTrauma = 0.18f;
        [SerializeField, Range(0f, 1f)] private float breathingMaxVolume = 0.5f;
        [SerializeField, Min(0.5f)] private float breathingMinPitch = 0.85f;
        [SerializeField, Min(0.5f)] private float breathingMaxPitch = 1.25f;

        private float _fear;
        private bool _alarmActive;
        private float _nextShake;
        private float _nextEntityScan;
        private bool _entityNear;
        private float _entityFearMultiplier = 1f;
        private float _watcherExtraFearPerSecond;
        private AIController _nearestEntity;

        public float Fear => _fear;
        public float FearNormalized => maxFear > 0.001f ? Mathf.Clamp01(_fear / maxFear) : 0f;
        public AIController NearestEntity => _nearestEntity;

        private void Awake()
        {
            if (player == null)
                player = GetComponent<PlayerContext>();
            if (breathingSource != null)
            {
                breathingSource.playOnAwake = false;
                breathingSource.loop = true;
                breathingSource.spatialBlend = 0f;
                if (breathingSource.clip == null && breathingClip2D != null)
                    breathingSource.clip = breathingClip2D;
            }
        }

        private void OnEnable()
        {
            GameplayEvents.AlarmStateChanged += OnAlarm;
        }

        private void OnDisable()
        {
            GameplayEvents.AlarmStateChanged -= OnAlarm;
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            bool dark = IsInDarkness();

            if (Time.time >= _nextEntityScan)
            {
                _nextEntityScan = Time.time + 0.5f;
                ScanEntities();
            }

            float increase = 0f;
            if (_alarmActive)
                increase += alarmFearPerSecond;
            if (_entityNear)
                increase += entityFearPerSecond * _entityFearMultiplier + _watcherExtraFearPerSecond;
            if (dark)
                increase += darknessFearPerSecond;

            if (increase > 0f)
                _fear = Mathf.Min(maxFear, _fear + increase * deltaTime);
            else
                _fear = Mathf.Max(0f, _fear - recoveryPerSecond * deltaTime);

            UpdateFeedback();
        }

        private void ScanEntities()
        {
            _entityNear = false;
            _entityFearMultiplier = 1f;
            _watcherExtraFearPerSecond = 0f;
            _nearestEntity = null;
            float closest = entityFearDistance;

            AIController[] entities = FindObjectsByType<AIController>(FindObjectsSortMode.None);
            for (int i = 0; i < entities.Length; i++)
            {
                AIController entity = entities[i];
                if (entity == null)
                    continue;
                float distance = Vector3.Distance(transform.position, entity.transform.position);
                if (distance >= closest)
                    continue;
                closest = distance;
                _nearestEntity = entity;
                _entityNear = entity.StateId == AIStateId.Chase || entity.StateId == AIStateId.Attack ||
                              entity.StateId == AIStateId.Search;
            }

            WatcherController[] watchers = FindObjectsByType<WatcherController>(FindObjectsSortMode.None);
            for (int i = 0; i < watchers.Length; i++)
            {
                WatcherController watcher = watchers[i];
                if (watcher == null || !watcher.isActiveAndEnabled)
                    continue;
                WatcherState state = watcher.CurrentState;
                if (state == WatcherState.Dormant || state == WatcherState.Cooldown)
                    continue;

                float distance = Vector3.Distance(transform.position, watcher.transform.position);
                bool highThreat = state == WatcherState.Exposed || state == WatcherState.Aggressive ||
                                  state == WatcherState.Chasing || state == WatcherState.InspectingCloset;
                float threshold = highThreat ? Mathf.Max(14f, entityFearDistance) : entityFearDistance;
                if (distance > threshold)
                    continue;

                _entityNear = true;
                if (highThreat)
                {
                    _entityFearMultiplier = Mathf.Max(_entityFearMultiplier, 1.5f);
                }
                else if (watcher.PlayerLookingAtWatcher)
                {
                    _watcherExtraFearPerSecond = Mathf.Max(_watcherExtraFearPerSecond, 4f);
                }
            }
        }

        private bool IsInDarkness()
        {
            if (player?.Equipment != null && player.Equipment.SpawnedObject != null)
            {
                Flashlight flashlight = player.Equipment.SpawnedObject.GetComponentInChildren<Flashlight>();
                if (flashlight != null && flashlight.IsOn)
                    return false;
            }

            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light != null && light.enabled && light.intensity > 0.3f &&
                    light.type != LightType.Directional &&
                    Vector3.Distance(transform.position, light.transform.position) < 3.5f)
                    return false;
            }

            return RenderSettings.ambientIntensity < 0.4f;
        }

        private void UpdateFeedback()
        {
            float normalized = FearNormalized;

            if (breathingSource != null)
            {
                if (breathingSource.clip != null)
                {
                    if (!breathingSource.isPlaying)
                        breathingSource.Play();
                    breathingSource.volume = Mathf.Lerp(0.05f, breathingMaxVolume, normalized);
                    breathingSource.pitch = Mathf.Lerp(breathingMinPitch, breathingMaxPitch, normalized);
                }
            }

            if (normalized > 0.35f && Time.time >= _nextShake)
            {
                _nextShake = Time.time + Mathf.Lerp(shakeInterval, 1f, normalized);
                GameplayEvents.RequestShake(maxShakeTrauma * normalized);
            }
        }

        private void OnAlarm(bool active) => _alarmActive = active;
    }
}
