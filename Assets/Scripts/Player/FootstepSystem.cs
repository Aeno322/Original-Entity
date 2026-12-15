using System;
using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Distance-based footstep player. Step cadence follows actual planar speed,
    /// clips can be grouped by surface, and the system exposes an event for future
    /// audio mixing / AI hearing integration. No audio assets are required yet.
    /// </summary>
    [DefaultExecutionOrder(20)]
    [RequireComponent(typeof(AudioSource))]
    [DisallowMultipleComponent]
    public sealed class FootstepSystem : MonoBehaviour
    {
        [Serializable]
        public sealed class SurfaceFootstepSet
        {
            public SurfaceType surface = SurfaceType.Concrete;
            [Range(0f, 2f)] public float volumeScale = 1f;
            public AudioClip[] walkClips;
            public AudioClip[] runClips;
            public AudioClip[] crouchClips;
        }

        [Header("References")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private PlayerCrouch crouch;
        [SerializeField] private AudioSource audioSource;

        [Header("Cadence (meters per step)")]
        [SerializeField, Min(0.1f)] private float walkStepDistance = 1.75f;
        [SerializeField, Min(0.1f)] private float runStepDistance = 2.35f;
        [SerializeField, Min(0.1f)] private float crouchStepDistance = 1.55f;

        [Header("Volume")]
        [SerializeField, Range(0f, 1f)] private float walkVolume = 0.55f;
        [SerializeField, Range(0f, 1f)] private float runVolume = 0.9f;
        [SerializeField, Range(0f, 1f)] private float crouchVolume = 0.22f;
        [SerializeField, Range(0f, 0.5f)] private float pitchVariation = 0.06f;

        [Header("AI hearing")]
        [SerializeField, Range(0f, 2f)] private float walkNoiseLoudness = 0.45f;
        [SerializeField, Range(0f, 2f)] private float runNoiseLoudness = 1f;
        [SerializeField, Range(0f, 2f)] private float crouchNoiseLoudness = 0.2f;

        [Header("Surface Detection")]
        [SerializeField] private LayerMask surfaceMask = ~0;
        [SerializeField, Min(0.1f)] private float surfaceRayLength = 1.5f;

        [Header("Fallback Clips")]
        [SerializeField] private AudioClip[] defaultWalkClips;
        [SerializeField] private AudioClip[] defaultRunClips;
        [SerializeField] private AudioClip[] defaultCrouchClips;

        [Header("Surface Sets")]
        [SerializeField] private SurfaceFootstepSet[] surfaceSets;

        private float _distanceSinceStep;

        public void ConfigureDefaultClips(AudioClip concrete, AudioClip wood, AudioClip metal)
        {
            defaultWalkClips = concrete != null ? new[] { concrete } : Array.Empty<AudioClip>();
            defaultRunClips = defaultWalkClips;
            defaultCrouchClips = defaultWalkClips;
            surfaceSets = new[]
            {
                new SurfaceFootstepSet { surface = SurfaceType.Concrete, walkClips = Clips(concrete), runClips = Clips(concrete), crouchClips = Clips(concrete) },
                new SurfaceFootstepSet { surface = SurfaceType.Tiles, walkClips = Clips(concrete), runClips = Clips(concrete), crouchClips = Clips(concrete) },
                new SurfaceFootstepSet { surface = SurfaceType.Wood, walkClips = Clips(wood), runClips = Clips(wood), crouchClips = Clips(wood) },
                new SurfaceFootstepSet { surface = SurfaceType.Metal, walkClips = Clips(metal), runClips = Clips(metal), crouchClips = Clips(metal) }
            };
        }

        private static AudioClip[] Clips(AudioClip clip) => clip != null ? new[] { clip } : Array.Empty<AudioClip>();

        /// <summary>Raised whenever a footstep is played, with the detected surface.</summary>
        public event Action<SurfaceType> FootstepPlayed;

        /// <summary>Gameplay assembly wires this bridge to its shared noise event bus.</summary>
        public static class GameplayEventsBridge
        {
            public static Action<Vector3, float, GameObject> EmitNoise;
        }

        private void Awake()
        {
            ResolveReferences();
            if (audioSource != null)
            {
                audioSource.playOnAwake = false;
                audioSource.loop = false;
                audioSource.spatialBlend = 0f;
            }
        }

        private void OnEnable()
        {
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (physics != null)
                physics.Landed += OnLanded;
        }

        private void OnDisable()
        {
            if (physics != null)
                physics.Landed -= OnLanded;
        }

        private void Update()
        {
            if (movement == null || audioSource == null)
                return;

            bool grounded = physics == null || physics.IsGrounded;
            float speed = movement.PlanarSpeed;
            if (!grounded || speed < 0.15f)
                return;

            float crouchFactor = crouch != null ? crouch.CrouchFactor01 : 0f;
            float runBlend = movement.RunBlend01;

            float stepDistance;
            float volume;
            if (crouchFactor > 0.5f)
            {
                stepDistance = crouchStepDistance;
                volume = Mathf.Lerp(crouchVolume, walkVolume, 1f - crouchFactor);
            }
            else
            {
                stepDistance = Mathf.Lerp(walkStepDistance, runStepDistance, runBlend);
                volume = Mathf.Lerp(walkVolume, runVolume, runBlend);
            }

            _distanceSinceStep += speed * Time.deltaTime;
            if (_distanceSinceStep < stepDistance)
                return;

            _distanceSinceStep -= stepDistance;
            PlayStep(runBlend, crouchFactor, volume, 1f);
        }

        /// <summary>
        /// Plays a footstep immediately. Useful from an Animation Event once a
        /// visible body/legs rig is added.
        /// </summary>
        public void PlayFootstepFromAnimation()
        {
            float runBlend = movement != null ? movement.RunBlend01 : 0f;
            float crouchFactor = crouch != null ? crouch.CrouchFactor01 : 0f;
            PlayStep(runBlend, crouchFactor, walkVolume, 1f);
        }

        /// <summary>Plays a footstep with explicit state (for future animation events).</summary>
        public void PlayFootstep(bool running, float volumeScale = 1f)
        {
            float crouchFactor = crouch != null ? crouch.CrouchFactor01 : 0f;
            PlayStep(running ? 1f : 0f, crouchFactor, running ? runVolume : walkVolume, volumeScale);
        }

        private void PlayStep(float runBlend, float crouchFactor, float volume, float volumeScale)
        {
            SurfaceType surface = DetectSurface(out SurfaceFootstepSet surfaceSet);

            AudioClip[] clips;
            float setVolume = 1f;
            if (surfaceSet != null)
            {
                setVolume = surfaceSet.volumeScale;
                clips = SelectClips(surfaceSet.walkClips, surfaceSet.runClips, surfaceSet.crouchClips,
                    runBlend, crouchFactor);
            }
            else
            {
                clips = SelectClips(defaultWalkClips, defaultRunClips, defaultCrouchClips,
                    runBlend, crouchFactor);
            }

            AudioClip clip = PickClip(clips);
            float loudness = crouchFactor > 0.5f
                ? crouchNoiseLoudness
                : Mathf.Lerp(walkNoiseLoudness, runNoiseLoudness, runBlend);
            GameplayEventsBridge.EmitNoise?.Invoke(transform.position, loudness * Mathf.Clamp01(volumeScale), gameObject);
            if (clip == null)
            {
                FootstepPlayed?.Invoke(surface);
                return;
            }

            audioSource.pitch = 1f + UnityEngine.Random.Range(-pitchVariation, pitchVariation);
            audioSource.PlayOneShot(clip, Mathf.Clamp01(volume * setVolume * volumeScale));
            FootstepPlayed?.Invoke(surface);
        }

        private static AudioClip[] SelectClips(AudioClip[] walkClips, AudioClip[] runClips, AudioClip[] crouchClips,
            float runBlend, float crouchFactor)
        {
            if (crouchFactor > 0.5f && crouchClips != null && crouchClips.Length > 0)
                return crouchClips;

            if (runBlend > 0.5f && runClips != null && runClips.Length > 0)
                return runClips;

            return walkClips;
        }

        private static AudioClip PickClip(AudioClip[] clips)
        {
            if (clips == null || clips.Length == 0)
                return null;

            return clips[UnityEngine.Random.Range(0, clips.Length)];
        }

        private SurfaceType DetectSurface(out SurfaceFootstepSet set)
        {
            set = null;
            Collider ground = physics != null ? physics.GroundCollider : null;

            if (ground == null)
            {
                Vector3 origin = transform.position + Vector3.up * 0.4f;
                if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, surfaceRayLength,
                        surfaceMask, QueryTriggerInteraction.Ignore))
                {
                    ground = hit.collider;
                }
            }

            SurfaceType surface = SurfaceType.Default;
            if (ground != null)
            {
                FootstepSurface marker = ground.GetComponent<FootstepSurface>();
                if (marker != null)
                    surface = marker.SurfaceType;
            }

            if (surfaceSets != null)
            {
                for (int i = 0; i < surfaceSets.Length; i++)
                {
                    if (surfaceSets[i] != null && surfaceSets[i].surface == surface)
                    {
                        set = surfaceSets[i];
                        break;
                    }
                }
            }

            return surface;
        }

        private void OnLanded(float impactSpeed)
        {
            if (audioSource == null || impactSpeed < 1.5f)
                return;

            float runBlend = movement != null ? movement.RunBlend01 : 0f;
            PlayStep(runBlend, 0f, Mathf.Lerp(walkVolume, runVolume, runBlend), 1.15f);
            _distanceSinceStep = 0f;
        }

        private void ResolveReferences()
        {
            if (movement == null)
                movement = GetComponent<PlayerMovement>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
            if (audioSource == null)
                audioSource = GetComponent<AudioSource>();
        }
    }
}
