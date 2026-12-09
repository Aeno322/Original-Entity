using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Optional bridge for a future visible body rig. The controller never needs
    /// to be rewritten: add an Animator, assign it here, and create the parameters
    /// listed in the inspector. Missing parameters are detected and ignored safely.
    /// </summary>
    [DefaultExecutionOrder(50)]
    [DisallowMultipleComponent]
    public sealed class PlayerAnimatorBridge : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Animator animator;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private PlayerCrouch crouch;

        [Header("Float Parameters")]
        [SerializeField] private string speedParameter = "Speed";
        [SerializeField] private string crouchAmountParameter = "CrouchAmount";
        [SerializeField] private string verticalSpeedParameter = "VerticalSpeed";
        [SerializeField, Min(0f)] private float speedDampTime = 0.1f;

        [Header("Bool Parameters")]
        [SerializeField] private string groundedParameter = "Grounded";
        [SerializeField] private string crouchingParameter = "Crouching";
        [SerializeField] private string sprintingParameter = "IsSprinting";

        [Header("Trigger Parameters")]
        [SerializeField] private string jumpParameter = "Jump";
        [SerializeField] private string landParameter = "Land";

        private int _speedHash;
        private int _crouchAmountHash;
        private int _verticalSpeedHash;
        private int _groundedHash;
        private int _crouchingHash;
        private int _sprintingHash;
        private int _jumpHash;
        private int _landHash;

        private bool _hasSpeed;
        private bool _hasCrouchAmount;
        private bool _hasVerticalSpeed;
        private bool _hasGrounded;
        private bool _hasCrouching;
        private bool _hasSprinting;
        private bool _hasJump;
        private bool _hasLand;

        private void Awake()
        {
            ResolveReferences();
            CacheParameters();
        }

        private void OnEnable()
        {
            if (physics != null)
            {
                physics.Jumped += OnJumped;
                physics.Landed += OnLanded;
            }
        }

        private void OnDisable()
        {
            if (physics != null)
            {
                physics.Jumped -= OnJumped;
                physics.Landed -= OnLanded;
            }
        }

        private void Update()
        {
            if (animator == null)
                return;

            float deltaTime = Time.deltaTime;

            if (_hasSpeed && movement != null)
                animator.SetFloat(_speedHash, movement.SpeedNormalized01, speedDampTime, deltaTime);

            if (_hasVerticalSpeed && physics != null)
                animator.SetFloat(_verticalSpeedHash, physics.VerticalVelocity, speedDampTime, deltaTime);

            if (_hasGrounded && physics != null)
                animator.SetBool(_groundedHash, physics.IsGrounded);

            if (_hasCrouching && crouch != null)
                animator.SetBool(_crouchingHash, crouch.IsCrouching);

            if (_hasCrouchAmount && crouch != null)
                animator.SetFloat(_crouchAmountHash, crouch.CrouchFactor01, speedDampTime, deltaTime);

            if (_hasSprinting && movement != null)
                animator.SetBool(_sprintingHash, movement.IsSprinting);
        }

        private void CacheParameters()
        {
            _speedHash = Animator.StringToHash(speedParameter);
            _crouchAmountHash = Animator.StringToHash(crouchAmountParameter);
            _verticalSpeedHash = Animator.StringToHash(verticalSpeedParameter);
            _groundedHash = Animator.StringToHash(groundedParameter);
            _crouchingHash = Animator.StringToHash(crouchingParameter);
            _sprintingHash = Animator.StringToHash(sprintingParameter);
            _jumpHash = Animator.StringToHash(jumpParameter);
            _landHash = Animator.StringToHash(landParameter);

            if (animator == null)
                return;

            AnimatorControllerParameter[] parameters = animator.parameters;
            for (int i = 0; i < parameters.Length; i++)
            {
                AnimatorControllerParameter parameter = parameters[i];
                if (parameter.nameHash == _speedHash && parameter.type == AnimatorControllerParameterType.Float)
                    _hasSpeed = true;
                else if (parameter.nameHash == _crouchAmountHash && parameter.type == AnimatorControllerParameterType.Float)
                    _hasCrouchAmount = true;
                else if (parameter.nameHash == _verticalSpeedHash && parameter.type == AnimatorControllerParameterType.Float)
                    _hasVerticalSpeed = true;
                else if (parameter.nameHash == _groundedHash && parameter.type == AnimatorControllerParameterType.Bool)
                    _hasGrounded = true;
                else if (parameter.nameHash == _crouchingHash && parameter.type == AnimatorControllerParameterType.Bool)
                    _hasCrouching = true;
                else if (parameter.nameHash == _sprintingHash && parameter.type == AnimatorControllerParameterType.Bool)
                    _hasSprinting = true;
                else if (parameter.nameHash == _jumpHash && parameter.type == AnimatorControllerParameterType.Trigger)
                    _hasJump = true;
                else if (parameter.nameHash == _landHash && parameter.type == AnimatorControllerParameterType.Trigger)
                    _hasLand = true;
            }
        }

        private void OnJumped()
        {
            if (animator != null && _hasJump)
                animator.SetTrigger(_jumpHash);
        }

        private void OnLanded(float impactSpeed)
        {
            if (animator != null && _hasLand)
                animator.SetTrigger(_landHash);
        }

        private void ResolveReferences()
        {
            if (movement == null)
                movement = GetComponent<PlayerMovement>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
        }
    }
}
