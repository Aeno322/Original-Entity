using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>Configurable ladder volume. Any box/trigger shape can be used.</summary>
    [RequireComponent(typeof(Collider))]
    [DisallowMultipleComponent]
    public sealed class LadderVolume : MonoBehaviour
    {
        [SerializeField, Min(0.1f)] private float climbSpeed = 2.4f;
        [SerializeField, Min(0f)] private float lateralSpeed = 0.8f;
        [SerializeField] private Vector3 topExitOffset = new Vector3(0f, 0.15f, 0.65f);
        [SerializeField] private bool allowDescend = true;

        public float ClimbSpeed => climbSpeed;
        public float LateralSpeed => lateralSpeed;
        public Vector3 TopExitOffset => topExitOffset;
        public bool AllowDescend => allowDescend;

        private void Reset()
        {
            Collider collider = GetComponent<Collider>();
            if (collider != null)
                collider.isTrigger = true;
        }

        public bool TryGetTop(out Vector3 position)
        {
            Collider collider = GetComponent<Collider>();
            if (collider == null)
            {
                position = transform.position;
                return false;
            }

            Bounds bounds = collider.bounds;
            position = new Vector3(transform.position.x, bounds.max.y, transform.position.z)
                       + transform.TransformDirection(new Vector3(0f, 0f, topExitOffset.z));
            position.y = bounds.max.y + topExitOffset.y;
            return true;
        }

        public float TopY
        {
            get
            {
                Collider collider = GetComponent<Collider>();
                return collider != null ? collider.bounds.max.y : transform.position.y;
            }
        }
    }
}
