using System;
using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Owns gravity, ground probing, landing detection and the single
    /// CharacterController.Move call for the player. Other components only read
    /// this state or request a jump, which avoids competing physics writers.
    /// </summary>
    [DefaultExecutionOrder(-80)]
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerPhysics : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerCrouch crouch;
        [SerializeField] private Transform groundCheck;

        [Header("Ground Detection")]
        [SerializeField] private LayerMask groundMask = ~0;
        [Tooltip("Extra downward probe distance below the GroundCheck transform.")]
        [SerializeField, Min(0.05f)] private float groundProbeDistance = 0.35f;
        [Tooltip("Angle tolerance added to the CharacterController slope limit when probing.")]
        [SerializeField, Min(0f)] private float slopeAngleTolerance = 5f;

        [Header("Gravity")]
        [Tooltip("Positive gravity magnitude in m/s².")]
        [SerializeField, Min(0.01f)] private float gravity = 22f;
        [SerializeField, Min(0f)] private float terminalFallSpeed = 50f;
        [Tooltip("Small downward velocity used to keep the controller glued to the floor.")]
        [SerializeField, Min(0f)] private float groundStickVelocity = 2f;

        [Header("Wall Impacts")]
        [SerializeField] private bool enableWallImpacts = true;
        [Tooltip("Minimum impact speed against a wall to report a camera impact.")]
        [SerializeField, Min(0f)] private float wallImpactMinSpeed = 3.4f;
        [SerializeField, Min(0f)] private float wallImpactCooldown = 0.55f;

        private CharacterController _controller;
        private Vector3 _verticalMotion;
        private bool _grounded;
        private bool _externalMotionActive;
        private Vector3 _externalMotionVelocity;
        private float _lastGroundedTime = -100f;
        private float _lastWallImpactTime = -100f;
        private float _groundAngle;
        private Vector3 _groundNormal = Vector3.up;
        private Collider _groundCollider;

        /// <summary>True when the character is touching walkable ground.</summary>
        public bool IsGrounded => _grounded;

        /// <summary>True when the current surface is within the controller's slope limit.</summary>
        public bool IsOnWalkableSlope => _grounded && _groundAngle <= _controller.slopeLimit + slopeAngleTolerance;

        /// <summary>Current vertical velocity in m/s (positive = up).</summary>
        public float VerticalVelocity => _verticalMotion.y;

        /// <summary>Normal of the last surface detected below the player.</summary>
        public Vector3 GroundNormal => _groundNormal;

        /// <summary>Angle in degrees between the ground normal and world up.</summary>
        public float GroundAngle => _groundAngle;

        /// <summary>Collider below the player, if a ground ray hit one.</summary>
        public Collider GroundCollider => _groundCollider;

        /// <summary>Positive gravity magnitude used by the jump calculation.</summary>
        public float Gravity => gravity;

        /// <summary>Seconds since the player was last grounded (for coyote time).</summary>
        public float TimeSinceGrounded => Time.time - _lastGroundedTime;

        /// <summary>True when a jump is currently allowed.</summary>
        public bool CanJump => _grounded && (crouch == null || !crouch.IsCrouching);

        /// <summary>Raised once when the player touches the ground after falling.</summary>
        public event Action<float> Landed;

        /// <summary>Raised once when the player hits a wall fast enough to matter.</summary>
        public event Action<float> WallImpact;

        /// <summary>Raised when a jump impulse is applied.</summary>
        public event Action Jumped;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            ResolveReferences();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            bool wasGrounded = _grounded;
            float fallSpeed = Mathf.Max(0f, -_verticalMotion.y);

            UpdateGroundProbe();

            if (_externalMotionActive)
            {
                // Ladders, scripted movement and hiding use this path. Horizontal
                // movement and gravity are bypassed while the override is active.
                _controller.Move(_externalMotionVelocity * deltaTime);
                UpdateGroundProbe();
                return;
            }

            // Gravity and ground sticking.
            if (!_grounded || _verticalMotion.y > 0f)
                _verticalMotion.y -= gravity * deltaTime;

            if (_verticalMotion.y < -terminalFallSpeed)
                _verticalMotion.y = -terminalFallSpeed;

            if (_grounded && _verticalMotion.y < 0f)
                _verticalMotion.y = -groundStickVelocity;

            Vector3 horizontalVelocity = movement != null ? movement.HorizontalVelocity : Vector3.zero;
            Vector3 frameMotion = horizontalVelocity + _verticalMotion;
            CollisionFlags flags = _controller.Move(frameMotion * deltaTime);

            if ((flags & CollisionFlags.Above) != 0 && _verticalMotion.y > 0f)
                _verticalMotion.y = 0f;

            UpdateGroundProbe();

            if (_grounded)
            {
                _lastGroundedTime = Time.time;

                if (_verticalMotion.y < 0f)
                    _verticalMotion.y = -groundStickVelocity;

                if (!wasGrounded && fallSpeed > 0.1f)
                    Landed?.Invoke(fallSpeed);
            }
        }

        /// <summary>
        /// Applies a jump impulse. PlayerJump performs the input, crouch and
        /// coyote-time checks; this method only owns the physical response.
        /// </summary>
        public bool ApplyJump(float jumpHeight)
        {
            if (jumpHeight <= 0f)
                return false;

            if (crouch != null && crouch.IsCrouching)
                return false;

            _externalMotionActive = false;
            _externalMotionVelocity = Vector3.zero;
            _verticalMotion.y = Mathf.Sqrt(2f * gravity * jumpHeight);
            _grounded = false;
            Jumped?.Invoke();
            return true;
        }

        /// <summary>Starts an external motion override (ladder, hiding, scripted).</summary>
        public void SetExternalMotion(Vector3 velocity)
        {
            _externalMotionActive = true;
            _externalMotionVelocity = velocity;
        }

        public void ClearExternalMotion() => ClearExternalMotion(Vector3.zero);

        /// <summary>Ends the override and optionally keeps residual vertical speed.</summary>
        public void ClearExternalMotion(Vector3 residualVelocity)
        {
            _externalMotionActive = false;
            _externalMotionVelocity = Vector3.zero;
            _verticalMotion = new Vector3(0f, residualVelocity.y, 0f);
        }

        public bool IsExternalMotionActive => _externalMotionActive;

        /// <summary>Moves the controller safely to a new position (checkpoints/hiding).</summary>
        public void Teleport(Vector3 position)
        {
            _controller.enabled = false;
            transform.position = position;
            _controller.enabled = true;
            _verticalMotion = Vector3.zero;
            _externalMotionActive = false;
        }

        private void UpdateGroundProbe()
        {
            // While rising from a jump the ground ray still hits the floor directly
            // below for a frame or two. Never report grounded during the ascent, or
            // jump checks and ground stick would fight the jump impulse.
            if (_verticalMotion.y > 0.1f)
            {
                _grounded = false;
                _groundNormal = Vector3.up;
                _groundCollider = null;
                _groundAngle = 0f;
                return;
            }

            bool rayGrounded = false;
            RaycastHit bestHit = default;

            Vector3 origin = groundCheck != null
                ? groundCheck.position + Vector3.up * 0.05f
                : transform.position + Vector3.up * (_controller.radius + 0.05f);

            if (Physics.Raycast(origin, Vector3.down, out RaycastHit hit, groundProbeDistance,
                    groundMask, QueryTriggerInteraction.Ignore)
                && hit.collider != _controller)
            {
                float angle = Vector3.Angle(hit.normal, Vector3.up);
                if (angle <= _controller.slopeLimit + slopeAngleTolerance)
                {
                    rayGrounded = true;
                    bestHit = hit;
                }
            }

            bool controllerGrounded = _controller.isGrounded;
            _grounded = rayGrounded || controllerGrounded;

            if (rayGrounded)
            {
                _groundNormal = bestHit.normal;
                _groundCollider = bestHit.collider;
                _groundAngle = Vector3.Angle(bestHit.normal, Vector3.up);
            }
            else if (controllerGrounded)
            {
                // No reliable ray hit (edge, step, etc.) but the controller still
                // reports contact. Treat the surface as flat for stability.
                _groundNormal = Vector3.up;
                _groundCollider = null;
                _groundAngle = 0f;
            }
            else
            {
                _groundNormal = Vector3.up;
                _groundCollider = null;
                _groundAngle = 0f;
            }
        }

        private void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!enableWallImpacts || movement == null)
                return;

            if (Time.time - _lastWallImpactTime < wallImpactCooldown)
                return;

            Vector3 horizontalVelocity = movement.HorizontalVelocity;
            float impactSpeed = Vector3.Dot(horizontalVelocity, -hit.normal);
            if (impactSpeed < wallImpactMinSpeed)
                return;

            _lastWallImpactTime = Time.time;
            WallImpact?.Invoke(impactSpeed);
        }

        private void ResolveReferences()
        {
            if (movement == null)
                movement = GetComponent<PlayerMovement>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
        }
    }
}
