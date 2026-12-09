using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Sliding door along a local axis, with travel limits and obstacle checks.</summary>
    [DisallowMultipleComponent]
    public sealed class SlidingDoor : DoorController
    {
        [Header("Slide")]
        [SerializeField] private Transform movingPart;
        [SerializeField] private Vector3 localAxis = Vector3.right;
        [SerializeField, Min(0.01f)] private float slideDistance = 1.4f;
        [SerializeField] private bool invertDirection;

        private Vector3 _closedPosition;
        private Vector3 _openPosition;

        protected override void Awake()
        {
            base.Awake();
            if (movingPart == null)
                movingPart = transform;
            _closedPosition = movingPart.localPosition;

            Vector3 direction = localAxis.sqrMagnitude > 0.001f ? localAxis.normalized : Vector3.right;
            if (invertDirection)
                direction = -direction;
            float travel = slideDistance * (openPartially ? partialOpenFraction : 1f);
            _openPosition = _closedPosition + direction * travel;

            ApplyOpenState(_open, true);
        }

        protected override void UpdateMotion(float deltaTime)
        {
            if (movingPart == null)
                return;

            Vector3 target = _open ? _openPosition : _closedPosition;
            float speed = (_open ? openSpeed : closeSpeed);
            movingPart.localPosition = Vector3.MoveTowards(movingPart.localPosition, target, speed * deltaTime);
            _moving = (movingPart.localPosition - target).sqrMagnitude > 0.0001f;
        }

        protected override void ApplyOpenState(bool open, bool instant)
        {
            _open = open;
            if (movingPart == null)
                return;
            Vector3 target = open ? _openPosition : _closedPosition;
            if (instant)
                movingPart.localPosition = target;
            _moving = !instant && movingPart.localPosition != target;
        }

        public void Configure(Transform part, string id, float distance, Vector3 axis)
        {
            movingPart = part;
            doorId = id;
            slideDistance = distance;
            localAxis = axis;
            _closedPosition = part != null ? part.localPosition : Vector3.zero;
            _openPosition = _closedPosition + (axis.sqrMagnitude > 0.001f ? axis.normalized : Vector3.right) * distance;
        }
    }
}
