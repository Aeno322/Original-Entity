using UnityEngine;
using UnityEngine.AI;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Procedural animation driver for the imported Watcher static mesh. The
    /// available Mixamo FBX files only contain a generic skeleton and clips; the
    /// Watcher OBJ has no skin/rig, so this component animates the visual child
    /// from the controller state and NavMeshAgent velocity (idle sway, movement
    /// bob/sway, aggressive forward lean) without modifying the original assets.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherAnimationController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private WatcherController controller;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private Transform visualRoot;

        [Header("Motion")]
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

        private void Awake()
        {
            if (controller == null)
                controller = GetComponent<WatcherController>();
            if (agent == null)
                agent = GetComponent<NavMeshAgent>();
            if (visualRoot == null)
            {
                Renderer visualRenderer = GetComponentInChildren<Renderer>(true);
                if (visualRenderer != null)
                    visualRoot = visualRenderer.transform;
            }
            CacheBaseTransform();
            _phaseOffset = transform.position.sqrMagnitude * 0.37f;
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
            if (_cached && visualRoot != null)
            {
                visualRoot.localPosition = _baseLocalPosition;
                visualRoot.localRotation = _baseLocalRotation;
            }
        }

        private void LateUpdate()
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
            _cached = false;
            CacheBaseTransform();
        }
    }
}
