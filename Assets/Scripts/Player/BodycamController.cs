using UnityEngine;

namespace Bodycam.Player
{
    /// <summary>
    /// Bodycam / handheld camera feel. Combines head bob, procedural handheld
    /// drift, look inertia, velocity sway, crouch scaling, impact shake and FOV.
    /// This is the only component that writes the BodycamCamera local transform
    /// and the camera field of view, so the effects never fight each other.
    /// </summary>
    [DefaultExecutionOrder(-50)]
    [RequireComponent(typeof(Camera))]
    [DisallowMultipleComponent]
    public sealed class BodycamController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private Camera bodycamCamera;
        [SerializeField] private Transform cameraPivot;
        [SerializeField] private PlayerMovement movement;
        [SerializeField] private PlayerCrouch crouch;
        [SerializeField] private PlayerPhysics physics;
        [SerializeField] private PlayerCamera playerCamera;
        [SerializeField] private CameraShake cameraShake;

        [Header("Field Of View")]
        [Tooltip("Base camera FOV. Set to 0 to use the camera's current FOV on Awake.")]
        [SerializeField, Min(0f)] private float baseFov = 68f;
        [SerializeField, Min(0f)] private float runFovBoost = 4f;
        [SerializeField, Min(0f)] private float crouchFovReduction = 1.4f;
        [SerializeField, Min(0.01f)] private float fovSmoothTime = 0.25f;

        [Header("Head Bob")]
        [SerializeField] private bool enableHeadBob = true;
        [SerializeField, Min(0f)] private float walkVerticalAmplitude = 0.018f;
        [SerializeField, Min(0f)] private float runVerticalAmplitude = 0.045f;
        [SerializeField, Min(0f)] private float walkLateralAmplitude = 0.011f;
        [SerializeField, Min(0f)] private float runLateralAmplitude = 0.026f;
        [SerializeField, Min(0.01f)] private float walkFrequency = 1.65f;
        [SerializeField, Min(0.01f)] private float runFrequency = 2.45f;
        [SerializeField, Min(0f)] private float walkRoll = 0.35f;
        [SerializeField, Min(0f)] private float runRoll = 0.7f;
        [SerializeField, Range(0f, 1f)] private float crouchBobScale = 0.5f;
        [SerializeField, Min(0.1f)] private float bobBlendSpeed = 8f;

        [Header("Handheld / Micro Movement")]
        [SerializeField] private bool enableHandheld = true;
        [SerializeField, Min(0f)] private float handheldPositionAmplitude = 0.012f;
        [SerializeField, Min(0f)] private float handheldRotationAmplitude = 0.32f;
        [SerializeField, Min(0f)] private float handheldSpeed = 0.16f;
        [SerializeField, Min(0f)] private float handheldMicroPosition = 0.0016f;
        [SerializeField, Min(0f)] private float handheldMicroRotation = 0.055f;
        [SerializeField, Min(0f)] private float handheldMicroSpeed = 3.2f;

        [Header("Look Lag")]
        [SerializeField] private bool enableLookLag = true;
        [Tooltip("Local position lag in meters per degree of look movement.")]
        [SerializeField, Min(0f)] private float lookLagPerDegree = 0.0015f;
        [SerializeField, Min(0f)] private float maxLookLag = 0.02f;
        [SerializeField, Min(0.1f)] private float lookLagSmoothing = 14f;

        [Header("Camera Sway")]
        [SerializeField] private bool enableSway = true;
        [SerializeField, Min(0f)] private float swayRollPerMeter = 1.1f;
        [SerializeField, Min(0f)] private float swayRollPerLookDegree = 0.045f;
        [SerializeField, Min(0f)] private float swayPitchPerAcceleration = 0.05f;
        [SerializeField, Min(0f)] private float maxSwayRoll = 2.4f;
        [SerializeField, Min(0f)] private float maxSwayPitch = 1.8f;
        [SerializeField, Min(0.1f)] private float swaySmoothing = 6f;

        private Vector3 _baseLocalPosition;
        private Vector3 _baseLocalEuler;
        private float _resolvedBaseFov;
        private float _fovVelocity;

        private float _bobPhase;
        private float _bobWeight;
        private Vector2 _lookLag;
        private Vector2 _smoothedLocalVelocity;
        private Vector2 _previousLocalVelocity;
        private float _smoothedSwayRoll;
        private float _smoothedSwayPitch;

        private float _handheldSeed;
        private float _microSeed;

        private void Awake()
        {
            ResolveReferences();
            _baseLocalPosition = transform.localPosition;
            _baseLocalEuler = transform.localEulerAngles;
            _resolvedBaseFov = baseFov > 0.01f
                ? baseFov
                : (bodycamCamera != null ? bodycamCamera.fieldOfView : 68f);

            _handheldSeed = Random.Range(0f, 500f);
            _microSeed = Random.Range(500f, 1000f);

            if (bodycamCamera != null)
                bodycamCamera.fieldOfView = _resolvedBaseFov;
        }

        private void OnDisable()
        {
            transform.localPosition = _baseLocalPosition;
            transform.localRotation = Quaternion.Euler(_baseLocalEuler);

            if (bodycamCamera != null)
                bodycamCamera.fieldOfView = _resolvedBaseFov;
        }

        private void LateUpdate()
        {
            float deltaTime = Time.deltaTime;
            if (deltaTime <= 0f)
                return;

            float crouchFactor = crouch != null ? crouch.CrouchFactor01 : 0f;
            float walkBlend = movement != null ? movement.WalkBlend01 : 0f;
            float runBlend = movement != null ? movement.RunBlend01 : 0f;
            bool grounded = physics == null || physics.IsGrounded;

            Vector3 bobPosition = CalculateHeadBob(deltaTime, grounded, walkBlend, runBlend, crouchFactor, out float bobRoll);
            Vector3 handheldPosition = CalculateHandheldPosition(out Vector3 handheldEuler);
            Vector2 lookLag = CalculateLookLag(deltaTime);
            CalculateSway(deltaTime, crouchFactor, out float swayRoll, out float swayPitch);

            Vector3 shakePosition = cameraShake != null ? cameraShake.PositionOffset : Vector3.zero;
            Vector3 shakeRotation = cameraShake != null ? cameraShake.RotationOffset : Vector3.zero;

            Vector3 targetPosition = _baseLocalPosition + bobPosition + handheldPosition
                                     + new Vector3(lookLag.x, lookLag.y, 0f) + shakePosition;

            Vector3 targetEuler = _baseLocalEuler + handheldEuler
                                  + new Vector3(swayPitch + shakeRotation.x, shakeRotation.y,
                                      bobRoll + swayRoll + shakeRotation.z);

            transform.localPosition = targetPosition;
            transform.localRotation = Quaternion.Euler(targetEuler);

            UpdateFieldOfView(deltaTime, crouchFactor, runBlend);
        }

        private Vector3 CalculateHeadBob(float deltaTime, bool grounded, float walkBlend, float runBlend,
            float crouchFactor, out float roll)
        {
            roll = 0f;
            if (!enableHeadBob)
            {
                _bobWeight = 0f;
                return Vector3.zero;
            }

            float targetWeight = grounded ? walkBlend : 0f;
            _bobWeight = Mathf.Lerp(_bobWeight, targetWeight, 1f - Mathf.Exp(-bobBlendSpeed * deltaTime));

            if (_bobWeight <= 0.0001f)
                return Vector3.zero;

            float frequency = Mathf.Lerp(walkFrequency, runFrequency, runBlend);
            _bobPhase += Mathf.PI * 2f * frequency * deltaTime * Mathf.Max(0.15f, walkBlend);

            float crouchScale = 1f - crouchBobScale * crouchFactor;
            float verticalAmplitude = Mathf.Lerp(walkVerticalAmplitude, runVerticalAmplitude, runBlend) * crouchScale;
            float lateralAmplitude = Mathf.Lerp(walkLateralAmplitude, runLateralAmplitude, runBlend) * crouchScale;
            float rollAmplitude = Mathf.Lerp(walkRoll, runRoll, runBlend) * crouchScale;

            float vertical = Mathf.Sin(_bobPhase) * verticalAmplitude;
            float lateral = Mathf.Sin(_bobPhase * 0.5f) * lateralAmplitude;
            roll = Mathf.Cos(_bobPhase * 0.5f) * rollAmplitude;

            return new Vector3(lateral, vertical, 0f) * _bobWeight;
        }

        private Vector3 CalculateHandheldPosition(out Vector3 euler)
        {
            euler = Vector3.zero;
            if (!enableHandheld)
                return Vector3.zero;

            float time = Time.time * handheldSpeed;
            float microTime = Time.time * handheldMicroSpeed;

            float x = SignedNoise(_handheldSeed + 11.3f, time);
            float y = SignedNoise(_handheldSeed + 47.9f, time * 0.83f);
            float z = SignedNoise(_handheldSeed + 79.1f, time * 1.17f);

            float microX = SignedNoise(_microSeed + 5.1f, microTime);
            float microY = SignedNoise(_microSeed + 23.7f, microTime * 1.31f);
            float microZ = SignedNoise(_microSeed + 61.9f, microTime * 0.77f);

            Vector3 position = new Vector3(x, y, z) * handheldPositionAmplitude
                              + new Vector3(microX, microY, microZ) * handheldMicroPosition;

            float rotX = SignedNoise(_handheldSeed + 101.7f, time * 0.71f);
            float rotY = SignedNoise(_handheldSeed + 131.3f, time * 0.91f);
            float rotZ = SignedNoise(_handheldSeed + 167.9f, time * 1.09f);

            float microRotX = SignedNoise(_microSeed + 89.3f, microTime * 0.87f);
            float microRotY = SignedNoise(_microSeed + 113.9f, microTime * 1.19f);
            float microRotZ = SignedNoise(_microSeed + 149.1f, microTime * 0.93f);

            euler = new Vector3(rotX, rotY, rotZ) * handheldRotationAmplitude
                    + new Vector3(microRotX, microRotY, microRotZ) * handheldMicroRotation;

            return position;
        }

        private Vector2 CalculateLookLag(float deltaTime)
        {
            if (!enableLookLag || playerCamera == null)
            {
                _lookLag = Vector2.zero;
                return Vector2.zero;
            }

            Vector2 lookDelta = playerCamera.LastLookDelta;
            Vector2 target = new Vector2(-lookDelta.x, -lookDelta.y) * lookLagPerDegree;
            target = Vector2.ClampMagnitude(target, maxLookLag);

            _lookLag = Vector2.Lerp(_lookLag, target, 1f - Mathf.Exp(-lookLagSmoothing * deltaTime));
            return _lookLag;
        }

        private void CalculateSway(float deltaTime, float crouchFactor, out float roll, out float pitch)
        {
            roll = 0f;
            pitch = 0f;

            if (!enableSway || movement == null)
                return;

            Vector3 velocity = movement.HorizontalVelocity;
            Transform reference = cameraPivot != null ? cameraPivot : transform;
            Vector3 forward = reference.forward;
            Vector3 right = reference.right;
            forward.y = 0f;
            right.y = 0f;
            forward.Normalize();
            right.Normalize();

            Vector2 localVelocity = new Vector2(
                Vector3.Dot(velocity, right),
                Vector3.Dot(velocity, forward));

            float blend = 1f - Mathf.Exp(-swaySmoothing * deltaTime);
            _smoothedLocalVelocity = Vector2.Lerp(_smoothedLocalVelocity, localVelocity, blend);

            float forwardAcceleration = deltaTime > 0.0001f
                ? (_smoothedLocalVelocity.y - _previousLocalVelocity.y) / deltaTime
                : 0f;
            _previousLocalVelocity = _smoothedLocalVelocity;

            float yawDelta = playerCamera != null ? playerCamera.YawDelta : 0f;
            float swayScale = 1f - 0.35f * crouchFactor;

            float targetRoll = (-_smoothedLocalVelocity.x * swayRollPerMeter
                                - yawDelta * swayRollPerLookDegree) * swayScale;
            targetRoll = Mathf.Clamp(targetRoll, -maxSwayRoll, maxSwayRoll);

            float targetPitch = Mathf.Clamp(
                forwardAcceleration * swayPitchPerAcceleration * swayScale,
                -maxSwayPitch, maxSwayPitch);

            _smoothedSwayRoll = Mathf.Lerp(_smoothedSwayRoll, targetRoll, blend);
            _smoothedSwayPitch = Mathf.Lerp(_smoothedSwayPitch, targetPitch, blend);

            roll = _smoothedSwayRoll;
            pitch = _smoothedSwayPitch;
        }

        private void UpdateFieldOfView(float deltaTime, float crouchFactor, float runBlend)
        {
            if (bodycamCamera == null)
                return;

            float target = _resolvedBaseFov
                           + runFovBoost * runBlend * (1f - crouchFactor)
                           - crouchFovReduction * crouchFactor;

            bodycamCamera.fieldOfView = Mathf.SmoothDamp(
                bodycamCamera.fieldOfView, target, ref _fovVelocity, fovSmoothTime, Mathf.Infinity, deltaTime);
        }

        private void ResolveReferences()
        {
            if (bodycamCamera == null)
                bodycamCamera = GetComponent<Camera>();
            if (cameraPivot == null && transform.parent != null)
                cameraPivot = transform.parent;
            if (movement == null)
                movement = GetComponentInParent<PlayerMovement>();
            if (crouch == null)
                crouch = GetComponentInParent<PlayerCrouch>();
            if (physics == null)
                physics = GetComponentInParent<PlayerPhysics>();
            if (playerCamera == null)
                playerCamera = GetComponentInParent<PlayerCamera>();
            if (cameraShake == null)
                cameraShake = GetComponentInParent<CameraShake>();
        }

        private static float SignedNoise(float seed, float time)
        {
            return Mathf.PerlinNoise(seed, time) * 2f - 1f;
        }

        private void OnValidate()
        {
            baseFov = Mathf.Max(0f, baseFov);
            fovSmoothTime = Mathf.Max(0.01f, fovSmoothTime);
            bobBlendSpeed = Mathf.Max(0.1f, bobBlendSpeed);
            lookLagSmoothing = Mathf.Max(0.1f, lookLagSmoothing);
            swaySmoothing = Mathf.Max(0.1f, swaySmoothing);
            maxLookLag = Mathf.Max(0f, maxLookLag);
        }
    }
}
