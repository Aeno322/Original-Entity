using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Rotating door around a configurable hinge pivot.</summary>
    [DisallowMultipleComponent]
    public sealed class HingeDoor : DoorController
    {
        [Header("Hinge")]
        [SerializeField] private Transform hingePivot;
        [SerializeField] private float openAngle = 92f;
        [Tooltip("Degrees per second at openSpeed 1.")]
        [SerializeField] private float degreesPerSpeedUnit = 55f;
        [SerializeField] private bool invertDirection;
        [SerializeField] private bool instantOnStart = true;

        private Quaternion _closedRotation;
        private Quaternion _targetRotation;

        protected override void Awake()
        {
            base.Awake();
            if (hingePivot == null)
                hingePivot = transform;
            _closedRotation = hingePivot.localRotation;
            float angle = openAngle * (openPartially ? partialOpenFraction : 1f) * (invertDirection ? -1f : 1f);
            _targetRotation = _closedRotation * Quaternion.Euler(0f, angle, 0f);

            if (instantOnStart)
                ApplyOpenState(_open, true);
        }

        protected override void UpdateMotion(float deltaTime)
        {
            if (hingePivot == null)
                return;

            Quaternion target = _open ? _targetRotation : _closedRotation;
            float speed = (_open ? openSpeed : closeSpeed) * degreesPerSpeedUnit;
            hingePivot.localRotation = Quaternion.RotateTowards(
                hingePivot.localRotation, target, speed * deltaTime);
            _moving = Quaternion.Angle(hingePivot.localRotation, target) > 0.05f;
        }

        protected override void ApplyOpenState(bool open, bool instant)
        {
            _open = open;
            if (hingePivot == null)
                return;
            Quaternion target = open ? _targetRotation : _closedRotation;
            hingePivot.localRotation = instant ? target : hingePivot.localRotation;
            _moving = !instant && hingePivot.localRotation != target;
        }

        public void Configure(Transform pivot, string id, float maxAngle)
        {
            hingePivot = pivot;
            doorId = id;
            openAngle = maxAngle;
            _closedRotation = pivot != null ? pivot.localRotation : Quaternion.identity;
            _targetRotation = _closedRotation * Quaternion.Euler(0f, openAngle, 0f);
        }
    }
}
