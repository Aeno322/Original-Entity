using UnityEngine;
using UnityEngine.AI;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Hybrid animation driver for ENTITY 01 — THE WATCHER.
    /// When a skeletal Animator with a bound RuntimeAnimatorController is present,
    /// skips legacy procedural bob/sway and applies subtle additive procedural look-at
    /// across Neck_01, Neck_02, Neck_03, and Head in LateUpdate toward the player camera.
    /// Falls back safely to legacy procedural bob/sway only when no Animator controller is bound.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherAnimationController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WatcherController controller;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform visualRoot;

        [Header("Skeletal Neck & Head Look-At")]
        [SerializeField] private Transform neck01;
        [SerializeField] private Transform neck02;
        [SerializeField] private Transform neck03;
        [SerializeField] private Transform head;
        [SerializeField, Range(0f, 1f)] private float lookAtWeight = 0.85f;
        [SerializeField, Range(10f, 80f)] private float maxYawDegrees = 55f;
        [SerializeField, Range(5f, 50f)] private float maxPitchDegrees = 30f;
        [SerializeField, Min(0.5f)] private float lookAtDamping = 6f;

        [Header("Legacy Procedural Fallback (static mesh only)")]
        [SerializeField, Min(0f)] private float idleBobAmount = 0.012f;
        [SerializeField, Min(0f)] private float moveBobAmount = 0.035f;
        [SerializeField, Min(0f)] private float moveBobFrequency = 6f;
        [SerializeField, Min(0f)] private float moveSwayAngle = 6f;
        [SerializeField, Min(0f)] private float chaseTiltAngle = 14f;
        [SerializeField, Min(0f)] private float idleFrequency = 1.2f;

        private Vector3 _baseLocalPosition;
        private Quaternion _baseLocalRotation;
        private float _phaseOffset;
        private bool _cached;
        private float _smoothedYaw;
        private float _smoothedPitch;

        public bool HasSkeletalAnimator => animator != null && animator.runtimeAnimatorController != null;

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<WatcherController>();
            if (agent == null)
                agent = GetComponent<NavMeshAgent>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>(true);
            if (visualRoot == null)
            {
                Renderer visualRenderer = GetComponentInChildren<Renderer>(true);
                if (visualRenderer != null)
                    visualRoot = visualRenderer.transform;
            }
            AutoDiscoverBones();
            CacheBaseTransform();
            _phaseOffset = transform.position.sqrMagnitude * 0.37f;
        }

        private void AutoDiscoverBones()
        {
            if (neck01 != null && neck02 != null && neck03 != null && head != null)
                return;

            Transform[] children = GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < children.Length; i++)
            {
                string n = children[i].name;
                if (neck01 == null && n == "Neck_01") neck01 = children[i];
                else if (neck02 == null && n == "Neck_02") neck02 = children[i];
                else if (neck03 == null && n == "Neck_03") neck03 = children[i];
                else if (head == null && n == "Head") head = children[i];
            }
        }

        private void CacheBaseTransform()
        {
            if (_cached || visualRoot == null)
                return;
            _baseLocalPosition = visualRoot.localPosition;
            _baseLocalRotation = visualRoot.localRotation;
            _cached = true;
        }

        private void OnDisable()
        {
            if (!HasSkeletalAnimator && _cached && visualRoot != null)
            {
                visualRoot.localPosition = _baseLocalPosition;
                visualRoot.localRotation = _baseLocalRotation;
            }
        }

        private void LateUpdate()
        {
            if (HasSkeletalAnimator)
            {
                ApplyProceduralNeckHeadLookAt();
                return;
            }

            ApplyLegacyProceduralFallback();
        }

        private void ApplyProceduralNeckHeadLookAt()
        {
            if (head == null && neck01 == null && neck02 == null && neck03 == null)
                return;

            WatcherState state = controller != null ? controller.CurrentState : WatcherState.Observing;
            bool shouldTrack = state != WatcherState.Dormant &&
                               state != WatcherState.Retreating &&
                               state != WatcherState.Cooldown &&
                               state != WatcherState.InspectingCloset;

            float targetYaw = 0f;
            float targetPitch = 0f;

            if (shouldTrack)
            {
                PlayerContext player = PlayerContext.Instance;
                Transform targetTf = player != null
                    ? (player.Camera != null ? player.Camera.transform : player.transform)
                    : null;

                if (targetTf != null)
                {
                    Transform pivot = head != null ? head : (neck03 != null ? neck03 : transform);
                    Vector3 toTargetWorld = targetTf.position - pivot.position;
                    if (toTargetWorld.sqrMagnitude > 0.04f)
                    {
                        Vector3 localDir = transform.InverseTransformDirection(toTargetWorld.normalized);
                        float rawYaw = Mathf.Atan2(localDir.x, localDir.z) * Mathf.Rad2Deg;
                        float horizontal = Mathf.Sqrt(localDir.x * localDir.x + localDir.z * localDir.z);
                        float rawPitch = -Mathf.Atan2(localDir.y, Mathf.Max(0.001f, horizontal)) * Mathf.Rad2Deg;

                        if (Mathf.Abs(rawYaw) <= maxYawDegrees * 1.4f)
                        {
                            targetYaw = Mathf.Clamp(rawYaw, -maxYawDegrees, maxYawDegrees) * lookAtWeight;
                            targetPitch = Mathf.Clamp(rawPitch, -maxPitchDegrees, maxPitchDegrees) * lookAtWeight;
                        }
                    }
                }
            }

            float t = 1f - Mathf.Exp(-lookAtDamping * Time.deltaTime);
            _smoothedYaw = Mathf.Lerp(_smoothedYaw, targetYaw, t);
            _smoothedPitch = Mathf.Lerp(_smoothedPitch, targetPitch, t);

            if (Mathf.Abs(_smoothedYaw) < 0.05f && Mathf.Abs(_smoothedPitch) < 0.05f)
                return;

            ApplyBoneDelta(neck01, 0.20f);
            ApplyBoneDelta(neck02, 0.25f);
            ApplyBoneDelta(neck03, 0.25f);
            ApplyBoneDelta(head, 0.30f);
        }

        private void ApplyBoneDelta(Transform bone, float share)
        {
            if (bone == null) return;
            Quaternion delta = Quaternion.AngleAxis(_smoothedYaw * share, transform.up) *
                               Quaternion.AngleAxis(_smoothedPitch * share, transform.right);
            bone.rotation = delta * bone.rotation;
        }

        private void ApplyLegacyProceduralFallback()
        {
            if (visualRoot == null)
                return;
            CacheBaseTransform();
            if (!_cached)
                return;

            WatcherState state = controller != null ? controller.CurrentState : WatcherState.Observing;
            bool dormant = state == WatcherState.Dormant;
            float speed = agent != null && agent.enabled && agent.isOnNavMesh
                ? agent.velocity.magnitude
                : 0f;
            bool moving = speed > 0.05f;
            bool aggressive = state == WatcherState.Chasing || state == WatcherState.Aggressive;
            float time = Time.time + _phaseOffset;

            float frequency = moving ? moveBobFrequency * Mathf.Clamp(speed, 0.5f, 4f) : idleFrequency;
            float bobAmplitude = moving ? moveBobAmount : idleBobAmount;
            float swayAmplitude = moving ? moveSwayAngle : 2f;
            if (dormant)
            {
                bobAmplitude *= 0.35f;
                swayAmplitude *= 0.35f;
            }

            float bob = Mathf.Sin(time * frequency) * bobAmplitude;
            float sway = Mathf.Sin(time * frequency * 0.5f) * swayAmplitude;
            float tilt = aggressive ? chaseTiltAngle : (moving ? moveSwayAngle * 0.35f : 0f);

            visualRoot.localPosition = _baseLocalPosition + Vector3.up * bob;
            visualRoot.localRotation = _baseLocalRotation * Quaternion.Euler(tilt, 0f, sway);
        }

        public void Configure(WatcherController watcherController, NavMeshAgent navMeshAgent, Transform visual)
        {
            controller = watcherController;
            agent = navMeshAgent;
            visualRoot = visual;
            animator = GetComponentInChildren<Animator>(true);
            AutoDiscoverBones();
            _cached = false;
            CacheBaseTransform();
        }

        public void ConfigureBones(Transform neck1, Transform neck2, Transform neck3, Transform headBone, Animator anim = null)
        {
            neck01 = neck1;
            neck02 = neck2;
            neck03 = neck3;
            head = headBone;
            if (anim != null) animator = anim;
        }
    }
}
