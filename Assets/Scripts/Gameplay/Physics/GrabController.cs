using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Spring-based grab and drag. The object stays fully physical, so it collides
    /// with the world while being carried and is dropped safely if it gets stuck.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GrabController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private PlayerInputHandler input;

        [Header("Grab")]
        [SerializeField, Min(0.3f)] private float grabDistance = 1.25f;
        [SerializeField, Min(0f)] private float maxGrabMass = 14f;
        [SerializeField, Min(0f)] private float springStrength = 850f;
        [SerializeField, Min(0f)] private float damping = 45f;
        [SerializeField, Min(0f)] private float maxForce = 450f;
        [SerializeField] private float followHeightOffset = -0.1f;
        [SerializeField] private bool lockRotation = true;
        [SerializeField, Min(0f)] private float breakDistance = 3f;

        private Rigidbody _held;
        private PhysicalObject _heldPhysical;
        private Collider[] _heldColliders;
        private bool[] _originalTriggers;

        public bool IsHolding => _held != null;
        public Rigidbody Held => _held;

        private void Awake()
        {
            if (player == null)
                player = GetComponent<PlayerContext>();
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
        }

        private void OnDisable()
        {
            Release();
        }

        public bool TryGrab(Rigidbody body)
        {
            if (body == null || IsHolding)
                return false;

            PhysicalObject physical = body.GetComponent<PhysicalObject>();
            if (physical != null && !physical.IsGrabbable)
            {
                GameplayEvents.Message("Demasiado pesado para arrastrar");
                return false;
            }

            if (body.mass > maxGrabMass)
            {
                GameplayEvents.Message("Demasiado pesado para arrastrar");
                return false;
            }

            _held = body;
            _heldPhysical = physical;
            _heldColliders = body.GetComponentsInChildren<Collider>();
            _originalTriggers = new bool[_heldColliders.Length];
            for (int i = 0; i < _heldColliders.Length; i++)
                _originalTriggers[i] = _heldColliders[i].isTrigger;

            if (lockRotation)
                body.freezeRotation = true;
            body.interpolation = RigidbodyInterpolation.Interpolate;
            GameplayEvents.Message("Objeto agarrado");
            return true;
        }

        public void Release()
        {
            if (_held == null)
                return;

            if (_heldPhysical != null)
                _held.freezeRotation = false;
            _held = null;
            _heldPhysical = null;
            _heldColliders = null;
            _originalTriggers = null;
            GameplayEvents.Message("Objeto soltado");
        }

        private void FixedUpdate()
        {
            if (_held == null)
                return;

            Transform cam = player != null && player.Camera != null ? player.Camera.transform : transform;
            Vector3 target = cam.position + cam.forward * grabDistance + Vector3.up * followHeightOffset;

            if (Vector3.Distance(_held.worldCenterOfMass, target) > breakDistance)
            {
                Release();
                return;
            }

            Vector3 positionError = target - _held.worldCenterOfMass;
            Vector3 desiredVelocity = positionError * 12f;
            Vector3 velocityError = desiredVelocity - _held.linearVelocity;
            Vector3 force = velocityError * springStrength * Time.fixedDeltaTime * 40f - _held.linearVelocity * damping;
            force = Vector3.ClampMagnitude(force, maxForce);
            _held.AddForce(force, ForceMode.Force);

            if (lockRotation)
            {
                Quaternion desiredRotation = Quaternion.LookRotation(
                    Vector3.ProjectOnPlane(cam.forward, Vector3.up), Vector3.up);
                Quaternion delta = desiredRotation * Quaternion.Inverse(_held.rotation);
                delta.ToAngleAxis(out float angle, out Vector3 axis);
                if (angle > 180f)
                    angle -= 360f;
                if (axis.sqrMagnitude > 0.001f && Mathf.Abs(angle) > 0.5f)
                    _held.AddTorque(axis.normalized * (angle * Mathf.Deg2Rad * 20f), ForceMode.Force);
            }
        }
    }

}
