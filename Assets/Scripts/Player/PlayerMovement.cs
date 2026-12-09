using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Produces a smooth, camera-relative horizontal velocity. The actual
    /// CharacterController.Move call lives in PlayerPhysics so only one system
    /// drives the controller each frame.
    /// </summary>
    [DefaultExecutionOrder(-100)]
    [DisallowMultipleComponent]
    public sealed class PlayerMovement : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private PlayerCrouch crouch;
        [SerializeField] private PlayerStamina stamina;

        [Header("Ground Speeds (m/s)")]
        [SerializeField, Min(0f)] private float walkSpeed = 2.2f;
        [SerializeField, Min(0f)] private float runSpeed = 4.6f;
        [SerializeField, Min(0f)] private float crouchSpeed = 1.15f;

        [Header("Acceleration (m/s²)")]
        [SerializeField, Min(0f)] private float groundAcceleration = 16f;
        [SerializeField, Min(0f)] private float groundDeceleration = 20f;

        [Header("Air Control")]
        [SerializeField, Min(0f)] private float airAcceleration = 4f;
        [SerializeField, Min(0f)] private float airDeceleration = 1.5f;

        private Vector3 _horizontalVelocity;

        /// <summary>Horizontal velocity currently requested by the movement system.</summary>
        public Vector3 HorizontalVelocity => _horizontalVelocity;

        /// <summary>Planar speed in meters per second.</summary>
        public float PlanarSpeed => new Vector2(_horizontalVelocity.x, _horizontalVelocity.z).magnitude;

        /// <summary>Planar speed expressed as 0..1 relative to the run speed.</summary>
        public float SpeedNormalized01 => runSpeed > 0.001f ? Mathf.Clamp01(PlanarSpeed / runSpeed) : 0f;

        /// <summary>0 when walking, 1 when at (or above) run speed.</summary>
        public float RunBlend01 => runSpeed > walkSpeed
            ? Mathf.Clamp01(Mathf.InverseLerp(walkSpeed, runSpeed, PlanarSpeed))
            : 0f;

        /// <summary>0 when idle, 1 at walk speed or faster.</summary>
        public float WalkBlend01 => walkSpeed > 0.001f ? Mathf.Clamp01(PlanarSpeed / walkSpeed) : 0f;

        /// <summary>True when the player is asking to move.</summary>
        public bool HasMoveInput => input != null && input.InputEnabled && input.MoveInput.sqrMagnitude > 0.0001f;

        /// <summary>True when sprint is held and the current speed is above walking speed.</summary>
        public bool IsSprinting => PlanarSpeed > walkSpeed + 0.1f;

        /// <summary>Configured walk speed, used by camera and animation systems.</summary>
        public float WalkSpeed => walkSpeed;

        /// <summary>Configured run speed, used by camera and animation systems.</summary>
        public float RunSpeed => runSpeed;

        /// <summary>Configured crouch speed, used by camera and audio systems.</summary>
        public float CrouchSpeed => crouchSpeed;

        /// <summary>True while grounded. Mirrors PlayerPhysics for convenience.</summary>
        public bool IsGrounded => physics != null && physics.IsGrounded;

        private void Awake()
        {
            ResolveReferences();
        }

        private void Update()
        {
            if (input == null || !input.InputEnabled)
            {
                DecelerateToStop(Time.deltaTime);
                return;
            }

            Vector2 moveInput = input.MoveInput;
            Vector3 wishDirection = GetCameraRelativeDirection(moveInput);
            float wishMagnitude = Mathf.Clamp01(moveInput.magnitude);

            bool grounded = physics != null && physics.IsGrounded;

            // When standing, blend between walk/run and crouch speed according to the
            // current crouch transition. This avoids a hard speed pop when standing up.
            float crouchFactor = crouch != null ? crouch.CrouchFactor01 : 0f;
            bool wantsRun = input.SprintHeld && crouchFactor < 0.05f &&
                            (stamina == null || stamina.CanSprint);
            float standingSpeed = wantsRun ? runSpeed : walkSpeed;
            float targetSpeed = Mathf.Lerp(standingSpeed, crouchSpeed, crouchFactor) * wishMagnitude;
            if (stamina != null)
                targetSpeed *= stamina.SpeedMultiplier;

            Vector3 targetVelocity = wishDirection * targetSpeed;

            if (grounded)
            {
                // Holding a direction accelerates; releasing it decelerates. Direction
                // reversals use deceleration so the character never snaps around.
                Vector3 difference = targetVelocity - _horizontalVelocity;
                bool accelerating = targetVelocity.sqrMagnitude > 0.0001f
                                    && Vector3.Dot(targetVelocity, _horizontalVelocity) >= 0f;
                float rate = accelerating ? groundAcceleration : groundDeceleration;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, rate * Time.deltaTime);
                _horizontalVelocity.y = 0f;
            }
            else
            {
                // In air, keep momentum and only allow limited steering.
                float rate = targetVelocity.sqrMagnitude > 0.0001f ? airAcceleration : airDeceleration;
                _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, targetVelocity, rate * Time.deltaTime);
                _horizontalVelocity.y = 0f;
            }
        }

        private void DecelerateToStop(float deltaTime)
        {
            if (_horizontalVelocity.sqrMagnitude <= 0.0001f)
            {
                _horizontalVelocity = Vector3.zero;
                return;
            }

            bool grounded = physics != null && physics.IsGrounded;
            float rate = grounded ? groundDeceleration : airDeceleration;
            _horizontalVelocity = Vector3.MoveTowards(_horizontalVelocity, Vector3.zero, rate * deltaTime);
        }

        private Vector3 GetCameraRelativeDirection(Vector2 moveInput)
        {
            if (moveInput.sqrMagnitude <= 0.0001f)
                return Vector3.zero;

            Transform reference = cameraPivot != null ? cameraPivot : transform;
            Vector3 forward = reference.forward;
            Vector3 right = reference.right;
            forward.y = 0f;
            right.y = 0f;

            // A perfectly vertical pitch would otherwise collapse the flattened vectors.
            if (forward.sqrMagnitude < 0.0001f)
                forward = transform.forward;
            if (right.sqrMagnitude < 0.0001f)
                right = transform.right;

            forward.Normalize();
            right.Normalize();

            return (forward * moveInput.y + right * moveInput.x).normalized;
        }

        private void ResolveReferences()
        {
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
            if (stamina == null)
                stamina = GetComponent<PlayerStamina>();
            if (cameraPivot == null)
            {
                PlayerCamera playerCamera = GetComponentInChildren<PlayerCamera>();
                if (playerCamera != null)
                    cameraPivot = playerCamera.transform;
            }
        }
    }
}
