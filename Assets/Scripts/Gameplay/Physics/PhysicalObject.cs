using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Shared physical properties and safety limits for every Rigidbody object.
    /// Heavier profiles resist player pushes and can be configured centrally.
    /// </summary>
    [RequireComponent(typeof(Rigidbody))]
    [DisallowMultipleComponent]
    public sealed class PhysicalObject : MonoBehaviour, ISaveable
    {
        [Header("Profile")]
        [SerializeField] private string objectType = "crate";
        [SerializeField, Min(0f)] private float mass = 8f;
        [SerializeField, Range(0f, 1f)] private float friction = 0.55f;
        [SerializeField, Range(0f, 1f)] private float bounciness = 0.05f;
        [SerializeField, Min(0f)] private float movementResistance = 0f;
        [SerializeField, Min(0f)] private float maxSpeed = 12f;
        [SerializeField] private bool useGravity = true;

        [Header("Player Interaction")]
        [SerializeField] private bool isPushable = true;
        [SerializeField] private bool isGrabbable = true;
        [SerializeField, Min(0f)] private float maxGrabMass = 14f;
        [SerializeField] private bool lockRotationWhileGrabbed = true;

        private Rigidbody _body;
        private UniqueId _uniqueId;
        private Collider[] _colliders;
        private PhysicsMaterial _material;

        public Rigidbody Body => _body;
        public float Mass => mass;
        public bool IsPushable => isPushable;
        public bool IsGrabbable => isGrabbable && mass <= maxGrabMass;
        public bool LockRotationWhileGrabbed => lockRotationWhileGrabbed;
        public float MaxSpeed => maxSpeed;
        public string ObjectType => objectType;
        public string SaveId => _uniqueId != null ? "physics:" + _uniqueId.Id : "physics:" + name;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            _body = GetComponent<Rigidbody>();
            _colliders = GetComponentsInChildren<Collider>();
            Apply();
        }

        private void OnEnable() => SaveManager.Register(this);
        private void OnDisable() => SaveManager.Unregister(this);

        private void FixedUpdate()
        {
            if (_body == null)
                return;

            if (_body.linearVelocity.sqrMagnitude > maxSpeed * maxSpeed)
                _body.linearVelocity = _body.linearVelocity.normalized * maxSpeed;

            if (movementResistance > 0f)
                _body.linearVelocity = Vector3.Lerp(_body.linearVelocity, Vector3.zero,
                    Mathf.Clamp01(movementResistance * Time.fixedDeltaTime));
        }

        public void Apply()
        {
            if (_body == null)
                _body = GetComponent<Rigidbody>();
            _colliders ??= GetComponentsInChildren<Collider>();

            _body.mass = Mathf.Max(0.01f, mass);
            _body.useGravity = useGravity;
            _body.interpolation = RigidbodyInterpolation.Interpolate;
            _body.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;

            if (_material == null)
                _material = new PhysicsMaterial("PhysicalObject_" + name)
                {
                    dynamicFriction = friction,
                    staticFriction = friction,
                    bounciness = bounciness,
                    frictionCombine = PhysicsMaterialCombine.Average,
                    bounceCombine = PhysicsMaterialCombine.Average
                };
            else
            {
                _material.dynamicFriction = friction;
                _material.staticFriction = friction;
                _material.bounciness = bounciness;
            }

            for (int i = 0; i < _colliders.Length; i++)
            {
                if (_colliders[i] != null)
                    _colliders[i].sharedMaterial = _material;
            }
        }

        public void Configure(string type, float newMass, bool pushable, bool grabbable)
        {
            objectType = type;
            mass = Mathf.Max(0.01f, newMass);
            isPushable = pushable;
            isGrabbable = grabbable;
            Apply();
        }

        public string CaptureState()
        {
            return JsonUtility.ToJson(new State
            {
                px = transform.position.x, py = transform.position.y, pz = transform.position.z,
                rx = transform.eulerAngles.x, ry = transform.eulerAngles.y, rz = transform.eulerAngles.z,
                kinematic = _body != null && _body.isKinematic
            });
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;

            if (_body == null)
                _body = GetComponent<Rigidbody>();
            bool wasKinematic = _body != null && _body.isKinematic;
            if (_body != null)
            {
                _body.linearVelocity = Vector3.zero;
                _body.angularVelocity = Vector3.zero;
                _body.isKinematic = true;
            }
            transform.SetPositionAndRotation(
                new Vector3(state.px, state.py, state.pz),
                Quaternion.Euler(state.rx, state.ry, state.rz));
            if (_body != null)
                _body.isKinematic = state.kinematic || wasKinematic ? state.kinematic : false;
        }

        [System.Serializable]
        private sealed class State
        {
            public float px, py, pz;
            public float rx, ry, rz;
            public bool kinematic;
        }
    }
}
