using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Trauma-based procedural camera shake. It never writes to the camera
    /// transform directly: BodycamController reads these offsets and combines them
    /// with head bob, sway and handheld motion in a single place.
    /// </summary>
    [DefaultExecutionOrder(-55)]
    [DisallowMultipleComponent]
    public sealed class CameraShake : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerPhysics physics;

        [Header("Trauma")]
        [SerializeField, Min(0f)] private float traumaDecay = 1.5f;
        [SerializeField, Min(0f)] private float maxPositionOffset = 0.085f;
        [SerializeField, Min(0f)] private float maxRotationOffset = 2.2f;
        [SerializeField, Min(0.1f)] private float positionFrequency = 15f;
        [SerializeField, Min(0.1f)] private float rotationFrequency = 19f;

        [Header("Landing Impact")]
        [SerializeField, Min(0f)] private float landingMinSpeed = 2.5f;
        [SerializeField, Min(0.1f)] private float landingMaxSpeed = 12f;
        [SerializeField, Min(0f)] private float landingTrauma = 0.55f;

        [Header("Wall Impact")]
        [SerializeField, Min(0f)] private float wallImpactTrauma = 0.28f;

        private float _trauma;
        private float _positionSeed;
        private float _rotationSeed;

        /// <summary>Current trauma (0..1).</summary>
        public float Trauma => _trauma;

        /// <summary>Local position offset produced by the shake.</summary>
        public Vector3 PositionOffset { get; private set; }

        /// <summary>Local Euler rotation offset produced by the shake.</summary>
        public Vector3 RotationOffset { get; private set; }

        private void Awake()
        {
            if (physics == null)
                physics = GetComponentInParent<PlayerPhysics>();

            _positionSeed = Random.Range(0f, 500f);
            _rotationSeed = Random.Range(0f, 500f);
        }

        private void OnEnable()
        {
            if (physics == null)
                physics = GetComponentInParent<PlayerPhysics>();

            if (physics != null)
            {
                physics.Landed += OnLanded;
                physics.WallImpact += OnWallImpact;
            }
        }

        private void OnDisable()
        {
            if (physics != null)
            {
                physics.Landed -= OnLanded;
                physics.WallImpact -= OnWallImpact;
            }

            PositionOffset = Vector3.zero;
            RotationOffset = Vector3.zero;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            _trauma = Mathf.Max(0f, _trauma - traumaDecay * deltaTime);

            float shake = _trauma * _trauma; // quadratic falloff feels more natural
            if (shake <= 0.0001f)
            {
                PositionOffset = Vector3.zero;
                RotationOffset = Vector3.zero;
                return;
            }

            float positionTime = Time.time * positionFrequency;
            float rotationTime = Time.time * rotationFrequency;

            PositionOffset = new Vector3(
                PerlinSigned(_positionSeed, positionTime),
                PerlinSigned(_positionSeed + 31.7f, positionTime * 0.93f),
                PerlinSigned(_positionSeed + 67.3f, positionTime * 1.07f)) * (maxPositionOffset * shake);

            RotationOffset = new Vector3(
                PerlinSigned(_rotationSeed, rotationTime * 0.89f),
                PerlinSigned(_rotationSeed + 41.1f, rotationTime),
                PerlinSigned(_rotationSeed + 83.9f, rotationTime * 1.13f)) * (maxRotationOffset * shake);
        }

        /// <summary>Adds trauma; 1 is a full-strength shake.</summary>
        public void AddTrauma(float amount)
        {
            if (amount <= 0f)
                return;

            _trauma = Mathf.Clamp01(_trauma + amount);
        }

        /// <summary>Convenience wrapper for future interactions/obstacles.</summary>
        public void Shake(float traumaAmount)
        {
            AddTrauma(traumaAmount);
        }

        private void OnLanded(float impactSpeed)
        {
            float strength = Mathf.InverseLerp(landingMinSpeed, landingMaxSpeed, impactSpeed);
            if (strength > 0f)
                AddTrauma(strength * landingTrauma);
        }

        private void OnWallImpact(float impactSpeed)
        {
            float strength = Mathf.InverseLerp(landingMinSpeed, landingMaxSpeed, impactSpeed);
            AddTrauma(strength * wallImpactTrauma);
        }

        private static float PerlinSigned(float seed, float time)
        {
            return Mathf.PerlinNoise(seed, time) * 2f - 1f;
        }
    }
}
