using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Handles crouch state, smooth CharacterController resizing, smooth camera
    /// height and the "can I stand up here?" overlap test.
    /// </summary>
    [DefaultExecutionOrder(-110)]
    [RequireComponent(typeof(CharacterController))]
    [DisallowMultipleComponent]
    public sealed class PlayerCrouch : MonoBehaviour
    {
        private const int MaxStandOverlaps = 16;

        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Transform cameraPivot;

        [Header("Controller Heights")]
        [SerializeField, Min(0.6f)] private float standHeight = 1.8f;
        [SerializeField, Min(0.6f)] private float crouchHeight = 1.15f;

        [Header("Camera Heights (local Y)")]
        [SerializeField, Min(0.2f)] private float standCameraHeight = 1.62f;
        [SerializeField, Min(0.2f)] private float crouchCameraHeight = 0.96f;

        [Tooltip("How fast the controller and camera move between heights (m/s).")]
        [SerializeField, Min(0.1f)] private float transitionSpeed = 5.5f;

        [Header("Behaviour")]
        [SerializeField] private bool toggleCrouch;
        [Tooltip("Layers checked before standing up. Triggers are ignored.")]
        [SerializeField] private LayerMask obstructionMask = ~0;

        private CharacterController _controller;
        private Vector3 _cameraBaseLocalPosition;
        private readonly Collider[] _overlapBuffer = new Collider[MaxStandOverlaps];
        private float _currentHeight;
        private float _targetHeight;
        private bool _crouchRequested;
        private bool _standBlocked;

        /// <summary>0 = fully standing, 1 = fully crouched.</summary>
        public float CrouchFactor01 => Mathf.Clamp01(Mathf.InverseLerp(standHeight, crouchHeight, _currentHeight));

        /// <summary>True while crouching or while the stand-up transition is running.</summary>
        public bool IsCrouching => _crouchRequested || _standBlocked || _currentHeight < standHeight - 0.01f;

        /// <summary>True when the player wants to stand but something is above them.</summary>
        public bool IsStandBlocked => _standBlocked;

        /// <summary>Current CharacterController height.</summary>
        public float CurrentHeight => _currentHeight;

        /// <summary>Configured standing height.</summary>
        public float StandHeight => standHeight;

        /// <summary>Configured crouching height.</summary>
        public float CrouchHeight => crouchHeight;

        private void Awake()
        {
            _controller = GetComponent<CharacterController>();
            ResolveReferences();
            ClampSettings();

            if (cameraPivot != null)
                _cameraBaseLocalPosition = cameraPivot.localPosition;

            _currentHeight = standHeight;
            _targetHeight = standHeight;
            ApplyPose();
        }

        private void Update()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            ReadCrouchIntent();

            bool wantsCrouch = _crouchRequested;
            if (!wantsCrouch)
            {
                // Keep retrying every frame: the player automatically stands as
                // soon as they move out from under a low ceiling.
                if (!HasStandingSpace())
                {
                    wantsCrouch = true;
                    _standBlocked = true;
                }
                else
                {
                    _standBlocked = false;
                }
            }
            else
            {
                _standBlocked = false;
            }

            _targetHeight = wantsCrouch ? crouchHeight : standHeight;
            _currentHeight = Mathf.MoveTowards(_currentHeight, _targetHeight, transitionSpeed * deltaTime);
            ApplyPose();
        }

        private void ReadCrouchIntent()
        {
            if (input == null)
            {
                _crouchRequested = false;
                return;
            }

            if (toggleCrouch)
            {
                if (input.ConsumeCrouchPressed())
                    _crouchRequested = !_crouchRequested;
            }
            else
            {
                _crouchRequested = input.CrouchHeld;
            }
        }

        private void ApplyPose()
        {
            _controller.height = _currentHeight;
            _controller.center = new Vector3(0f, _currentHeight * 0.5f, 0f);

            if (cameraPivot == null)
                return;

            float crouchFactor = CrouchFactor01;
            float cameraHeight = Mathf.Lerp(standCameraHeight, crouchCameraHeight, crouchFactor);
            Vector3 localPosition = _cameraBaseLocalPosition;
            localPosition.y = cameraHeight;
            cameraPivot.localPosition = localPosition;
        }

        private bool HasStandingSpace()
        {
            float radius = Mathf.Max(0.05f, _controller.radius * 0.9f);
            Vector3 bottom = transform.position + Vector3.up * (radius + 0.02f);
            Vector3 top = transform.position + Vector3.up * Mathf.Max(radius + 0.02f, standHeight - radius - 0.02f);

            int count = Physics.OverlapCapsuleNonAlloc(
                bottom, top, radius, _overlapBuffer, obstructionMask, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider other = _overlapBuffer[i];
                if (other == null || other == _controller)
                    continue;

                // Ignore anything that belongs to the player hierarchy.
                if (other.transform == transform || other.transform.IsChildOf(transform))
                    continue;

                return false;
            }

            return true;
        }

        private void ResolveReferences()
        {
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (cameraPivot == null)
            {
                PlayerCamera playerCamera = GetComponentInChildren<PlayerCamera>();
                if (playerCamera != null)
                    cameraPivot = playerCamera.transform;
            }
        }

        private void ClampSettings()
        {
            float radius = _controller != null ? _controller.radius : 0.3f;
            standHeight = Mathf.Max(standHeight, radius * 2f + 0.1f);
            crouchHeight = Mathf.Clamp(crouchHeight, radius * 2f, standHeight - 0.05f);

            standCameraHeight = Mathf.Clamp(standCameraHeight, 0.25f, standHeight - 0.05f);
            crouchCameraHeight = Mathf.Clamp(crouchCameraHeight, 0.25f, crouchHeight - 0.05f);
            if (crouchCameraHeight > standCameraHeight)
                crouchCameraHeight = standCameraHeight;
        }

        private void OnValidate()
        {
            standHeight = Mathf.Max(0.6f, standHeight);
            crouchHeight = Mathf.Clamp(crouchHeight, 0.6f, standHeight - 0.05f);
            standCameraHeight = Mathf.Max(0.2f, standCameraHeight);
            crouchCameraHeight = Mathf.Clamp(crouchCameraHeight, 0.2f, crouchHeight - 0.05f);
            transitionSpeed = Mathf.Max(0.1f, transitionSpeed);
        }
    }
}
