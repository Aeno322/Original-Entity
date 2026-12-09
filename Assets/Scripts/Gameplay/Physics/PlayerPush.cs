using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Natural pushing: applies a capped force to physical objects hit ahead of the
    /// player, so heavy objects cannot be shoved like cardboard boxes.
    /// </summary>
    [DefaultExecutionOrder(-20)]
    [DisallowMultipleComponent]
    public sealed class PlayerPush : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Transform view;
        [SerializeField] private CharacterController controller;

        [Header("Push")]
        [SerializeField, Min(0.1f)] private float pushReach = 0.65f;
        [SerializeField, Range(0.1f, 2f)] private float pushRadius = 0.38f;
        [SerializeField, Min(0f)] private float maxPushMass = 18f;
        [SerializeField, Min(0f)] private float pushAcceleration = 14f;
        [SerializeField, Min(0f)] private float maxPushForce = 120f;

        private readonly Collider[] _overlaps = new Collider[8];

        private void Awake()
        {
            if (player == null)
                player = GetComponent<PlayerContext>();
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (controller == null)
                controller = GetComponent<CharacterController>();
            if (view == null)
                view = player != null && player.Camera != null
                    ? player.Camera.transform
                    : GetComponentInChildren<Camera>()?.transform;
        }

        private void FixedUpdate()
        {
            if (player == null || input == null || view == null || !input.InputEnabled)
                return;

            Vector2 move = input.MoveInput;
            if (move.sqrMagnitude < 0.1f)
                return;

            Vector3 direction = view.forward;
            direction.y = 0f;
            if (direction.sqrMagnitude < 0.001f)
                return;
            direction.Normalize();

            Vector3 origin = transform.position + Vector3.up * 0.85f;
            int count = Physics.OverlapSphereNonAlloc(origin + direction * pushReach, pushRadius,
                _overlaps, ~0, QueryTriggerInteraction.Ignore);

            for (int i = 0; i < count; i++)
            {
                Collider collider = _overlaps[i];
                if (collider == null || collider.transform.IsChildOf(transform))
                    continue;

                Rigidbody body = collider.attachedRigidbody;
                if (body == null || body.isKinematic)
                    continue;

                PhysicalObject physical = body.GetComponent<PhysicalObject>();
                if (physical != null && !physical.IsPushable)
                    continue;
                if (body.mass > maxPushMass)
                    continue;

                Vector3 desired = direction * 1.4f;
                Vector3 planarVelocity = Vector3.ProjectOnPlane(body.linearVelocity, Vector3.up);
                Vector3 force = (desired - planarVelocity) * pushAcceleration * body.mass;
                force = Vector3.ClampMagnitude(force, maxPushForce);
                body.AddForceAtPosition(force, collider.ClosestPoint(origin + direction * pushReach),
                    ForceMode.Force);
            }
        }
    }
}
