using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Turns jump input into a single physical impulse. Includes input buffering and
    /// coyote time so jumps feel responsive without allowing mid-air double jumps.
    /// </summary>
    [DefaultExecutionOrder(-90)]
    [DisallowMultipleComponent]
    public sealed class PlayerJump : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private PlayerCrouch crouch;

        [Header("Jump")]
        [Tooltip("Peak height of the jump in meters.")]
        [SerializeField, Min(0.05f)] private float jumpHeight = 1.05f;
        [Tooltip("Input pressed slightly before landing is remembered for this long.")]
        [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;
        [Tooltip("Grace period after leaving a ledge during which a jump is still allowed.")]
        [SerializeField, Min(0f)] private float coyoteTime = 0.1f;
        [SerializeField, Min(0f)] private float jumpCooldown = 0.12f;
        [SerializeField] private AudioClip jumpClip;
        private AudioSource _audioSource;

        private float _jumpBufferedAt = -100f;
        private float _lastGroundedAt = -100f;
        private float _lastJumpAt = -100f;
        private bool _hasJumpedSinceGrounded;

        private void Awake()
        {
            ResolveReferences();
            _audioSource = GetComponent<AudioSource>();
        }

        private void Update()
        {
            if (input == null || physics == null)
                return;

            if (input.ConsumeJumpPressed())
                _jumpBufferedAt = Time.time;

            if (physics.IsGrounded)
            {
                _lastGroundedAt = Time.time;
                _hasJumpedSinceGrounded = false;
            }

            if (Time.time - _jumpBufferedAt > jumpBufferTime)
                return;

            bool withinCoyote = physics.IsGrounded || Time.time - _lastGroundedAt <= coyoteTime;
            if (!withinCoyote)
                return;

            // No jumping from a crouch. The player must stand up first, which also
            // guarantees there is enough space above the character.
            if (crouch != null && crouch.IsCrouching)
                return;

            if (_hasJumpedSinceGrounded)
                return;

            if (Time.time - _lastJumpAt < jumpCooldown)
                return;

            if (!physics.ApplyJump(jumpHeight))
                return;

            _lastJumpAt = Time.time;
            _jumpBufferedAt = -100f;
            _hasJumpedSinceGrounded = true;
            if (jumpClip != null && _audioSource != null)
                _audioSource.PlayOneShot(jumpClip, 0.55f);
        }

        public void ConfigureAudio(AudioClip clip) => jumpClip = clip;

        private void ResolveReferences()
        {
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (physics == null)
                physics = GetComponent<PlayerPhysics>();
            if (crouch == null)
                crouch = GetComponent<PlayerCrouch>();
        }
    }
}
