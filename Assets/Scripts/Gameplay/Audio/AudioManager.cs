using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Central audio service with a pooled set of AudioSources, category volumes and
    /// spatial playback. Gameplay events can be wired through AudioEventRelay.
    /// </summary>
    [DefaultExecutionOrder(-200)]
    [DisallowMultipleComponent]
    public sealed class AudioManager : MonoBehaviour
    {
        public static AudioManager Instance { get; private set; }

        [Serializable]
        private sealed class PoolItem
        {
            public AudioSource source;
            public float freeAt;
        }

        [Header("Pool")]
        [SerializeField, Min(1)] private int poolSize = 16;
        [SerializeField, Min(0f)] private float defaultMaxDistance = 25f;
        [SerializeField] private AudioRolloffMode rolloffMode = AudioRolloffMode.Logarithmic;

        [Header("Volume")]
        [SerializeField, Range(0f, 1f)] private float masterVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float sfxVolume = 1f;
        [SerializeField, Range(0f, 1f)] private float ambientVolume = 0.6f;
        [SerializeField, Range(0f, 1f)] private float uiVolume = 0.9f;

        [Header("Ambient")]
        [SerializeField] private AudioSource ambientSource;
        [SerializeField] private AudioClip ambientClip;

        private readonly List<PoolItem> _pool = new List<PoolItem>();
        private int _nextIndex;

        public float MasterVolume => masterVolume;
        public float SfxVolume => sfxVolume;
        public float AmbientVolume => ambientVolume;
        public float UiVolume => uiVolume;

        private void Awake()
        {
            if (Instance != null && Instance != this)
            {
                Destroy(gameObject);
                return;
            }
            Instance = this;
            BuildPool();
        }

        private void Start()
        {
            if (ambientSource != null && ambientClip != null)
            {
                ambientSource.clip = ambientClip;
                ambientSource.loop = true;
                ambientSource.volume = ambientVolume * masterVolume;
                ambientSource.Play();
            }
        }

        public void ConfigureAmbient(AudioClip clip, float volume = 0.6f)
        {
            ambientClip = clip;
            ambientVolume = Mathf.Clamp01(volume);
            if (ambientSource == null)
            {
                GameObject ambient = new GameObject("AmbientAudio");
                ambient.transform.SetParent(transform, false);
                ambientSource = ambient.AddComponent<AudioSource>();
                ambientSource.spatialBlend = 0f;
                ambientSource.playOnAwake = false;
            }

            ambientSource.clip = ambientClip;
            ambientSource.loop = true;
            ambientSource.volume = ambientVolume * masterVolume;
            if (ambientClip != null && !ambientSource.isPlaying)
                ambientSource.Play();
        }

        private void OnDestroy()
        {
            if (Instance == this)
                Instance = null;
        }

        private void BuildPool()
        {
            _pool.Clear();
            for (int i = 0; i < poolSize; i++)
            {
                GameObject child = new GameObject("AudioVoice_" + i);
                child.transform.SetParent(transform, false);
                AudioSource source = child.AddComponent<AudioSource>();
                source.playOnAwake = false;
                source.spatialBlend = 0f;
                source.rolloffMode = rolloffMode;
                _pool.Add(new PoolItem { source = source });
            }
        }

        public void PlayUi(AudioClip clip, float volume = 1f)
        {
            Play(clip, Vector3.zero, uiVolume * volume * masterVolume, 0f, false);
        }

        public void PlayAt(AudioClip clip, Vector3 position, float volume = 1f, float maxDistance = -1f,
            int priority = 128, bool spatial = true)
        {
            if (clip == null)
                return;

            if (maxDistance <= 0f)
                maxDistance = defaultMaxDistance;

            AudioSource source = GetSource();
            if (source == null)
                return;

            source.transform.position = position;
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume * sfxVolume * masterVolume);
            source.spatialBlend = spatial ? 1f : 0f;
            source.minDistance = 1f;
            source.maxDistance = maxDistance;
            source.rolloffMode = rolloffMode;
            source.priority = Mathf.Clamp(priority, 0, 256);
            source.loop = false;
            source.Play();
            SetFreeTime(source, clip.length);
        }

        public void PlayOn(AudioClip clip, AudioSource source, float volume = 1f)
        {
            if (clip == null || source == null)
                return;
            source.PlayOneShot(clip, Mathf.Clamp01(volume * sfxVolume * masterVolume));
        }

        public void SetMasterVolume(float value)
        {
            masterVolume = Mathf.Clamp01(value);
            if (ambientSource != null)
                ambientSource.volume = ambientVolume * masterVolume;
        }

        public void SetCategoryVolumes(float sfx, float ambient, float ui)
        {
            sfxVolume = Mathf.Clamp01(sfx);
            ambientVolume = Mathf.Clamp01(ambient);
            uiVolume = Mathf.Clamp01(ui);
            if (ambientSource != null)
                ambientSource.volume = ambientVolume * masterVolume;
        }

        private AudioSource GetSource()
        {
            if (_pool.Count == 0)
                BuildPool();

            for (int i = 0; i < _pool.Count; i++)
            {
                int index = (_nextIndex + i) % _pool.Count;
                if (!_pool[index].source.isPlaying || Time.time >= _pool[index].freeAt)
                {
                    _nextIndex = (index + 1) % _pool.Count;
                    return _pool[index].source;
                }
            }

            // All busy: reuse the oldest voice instead of allocating.
            AudioSource fallback = _pool[_nextIndex].source;
            _nextIndex = (_nextIndex + 1) % _pool.Count;
            return fallback;
        }

        private void SetFreeTime(AudioSource source, float duration)
        {
            for (int i = 0; i < _pool.Count; i++)
            {
                if (_pool[i].source == source)
                {
                    _pool[i].freeAt = Time.time + Mathf.Max(0.1f, duration) + 0.05f;
                    return;
                }
            }
        }

        private void Play(AudioClip clip, Vector3 position, float volume, float spatialBlend, bool loop)
        {
            if (clip == null)
                return;
            AudioSource source = GetSource();
            if (source == null)
                return;
            source.transform.position = position;
            source.clip = clip;
            source.volume = Mathf.Clamp01(volume);
            source.spatialBlend = spatialBlend;
            source.loop = loop;
            source.Play();
            SetFreeTime(source, loop ? 3600f : clip.length);
        }
    }

}
