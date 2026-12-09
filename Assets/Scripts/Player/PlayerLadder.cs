using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Detects ladder volumes with the CharacterController trigger and drives the
    /// physics module's external motion override while climbing.
    /// </summary>
    [DefaultExecutionOrder(-85)]
    [RequireComponent(typeof(PlayerPhysics))]
    [DisallowMultipleComponent]
    public sealed class PlayerLadder : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private Transform view;

        [Header("Behaviour")]
        [SerializeField, Min(0.1f)] private float startThreshold = 0.35f;
        [SerializeField] private bool requireForwardInput = true;

        private LadderVolume _volume;
        private bool _climbing;
        private bool _suppressedUntilExit;

        public bool IsClimbing => _climbing;

        private void Awake()
        {
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (view == null)
            {
                Camera camera = GetComponentInChildren<Camera>();
                if (camera != null)
                    view = camera.transform;
            }
        }

        private void OnTriggerEnter(Collider other)
        {
            LadderVolume ladder = other.GetComponentInParent<LadderVolume>();
            if (ladder == null)
                return;

            if (_volume == null)
                _suppressedUntilExit = false;
            _volume = ladder;
        }

        private void OnTriggerExit(Collider other)
        {
            LadderVolume ladder = other.GetComponentInParent<LadderVolume>();
            if (ladder != null && ladder == _volume)
            {
                StopClimbing();
                _volume = null;
                _suppressedUntilExit = false;
            }
        }

        private void OnDisable()
        {
            StopClimbing();
        }

        private void Update()
        {
            if (_volume == null || _suppressedUntilExit || input == null || physics == null || !input.InputEnabled)
            {
                if (_climbing)
                    StopClimbing();
                return;
            }

            float vertical = input.MoveInput.y;
            float lateral = input.MoveInput.x;

            if (!_climbing)
            {
                float threshold = requireForwardInput ? startThreshold : 0.05f;
                if (Mathf.Abs(vertical) < threshold)
                    return;
                if (vertical < 0f && !_volume.AllowDescend)
                    return;
                if (vertical < 0f && physics.IsGrounded)
                    return;

                _climbing = true;
            }

            if (_suppressedUntilExit)
                return;

            float speed = _volume.ClimbSpeed;
            Vector3 motion = Vector3.up * (vertical * speed);

            if (view != null && Mathf.Abs(lateral) > 0.05f)
            {
                Vector3 right = Vector3.ProjectOnPlane(view.right, Vector3.up).normalized;
                motion += right * (lateral * _volume.LateralSpeed);
            }

            if (vertical > 0f && transform.position.y >= _volume.TopY - 0.12f)
            {
                // Step smoothly onto the platform above so the controller never
                // remains stuck inside the ladder trigger.
                if (_volume.TryGetTop(out Vector3 top))
                {
                    Vector3 forward = view != null ? Vector3.ProjectOnPlane(view.forward, Vector3.up).normalized : transform.forward;
                    physics.Teleport(new Vector3(top.x, top.y, top.z) + forward * 0.4f);
                }
                StopClimbing();
                _suppressedUntilExit = true;
                return;
            }

            if (vertical < 0f && physics.IsGrounded && !_volume.AllowDescend)
            {
                StopClimbing();
                return;
            }

            physics.SetExternalMotion(motion);
        }

        private void StopClimbing()
        {
            if (!_climbing)
                return;
            _climbing = false;
            physics.ClearExternalMotion(Vector3.zero);
        }
    }
}
