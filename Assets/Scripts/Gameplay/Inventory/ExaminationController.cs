using UnityEngine;
using Bodycam.Player;
using UnityEngine.InputSystem;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Modal item inspection. The object is previewed in front of the camera, can
    /// be rotated and zoomed with mouse, stick or scroll, and the player movement is
    /// locked. World state is restored when the inspection ends.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ExaminationController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Camera playerCamera;
        [SerializeField] private Transform previewParent;

        [Header("Placement")]
        [SerializeField, Min(0.2f)] private float previewDistance = 0.62f;
        [SerializeField, Min(0.01f)] private float minZoom = 0.35f;
        [SerializeField, Min(0.01f)] private float maxZoom = 1.1f;
        [SerializeField, Min(0.1f)] private float zoomStep = 0.08f;

        [Header("Rotation")]
        [SerializeField, Min(0f)] private float mouseRotationSpeed = 0.35f;
        [SerializeField, Min(0f)] private float stickRotationSpeed = 120f;
        [SerializeField, Min(0f)] private float zoomSmooth = 10f;

        private GameObject _preview;
        private GameObject _worldSource;
        private bool _worldSourceWasActive;
        private float _yaw;
        private float _pitch;
        private float _distance;
        private float _targetDistance;
        private Vector2 _smoothedStick;
        private ItemDefinition _definition;
        private bool _active;

        public bool IsActive => _active;
        public ItemDefinition CurrentDefinition => _definition;

        private void Awake()
        {
            Resolve();
            _distance = previewDistance;
            _targetDistance = previewDistance;
        }

        private void Update()
        {
            if (!_active)
                return;

            Resolve();
            if (input == null)
                return;

            bool pointer = input.LookIsPointer;
            Vector2 look = input.LookInput;
            if (pointer)
            {
                _yaw += look.x * mouseRotationSpeed;
                _pitch -= look.y * mouseRotationSpeed;
                _yaw = Mathf.Repeat(_yaw + 180f, 360f) - 180f;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            }
            else
            {
                _smoothedStick = Vector2.Lerp(_smoothedStick, look, 1f - Mathf.Exp(-12f * Time.deltaTime));
                _yaw += _smoothedStick.x * stickRotationSpeed * Time.deltaTime;
                _pitch -= _smoothedStick.y * stickRotationSpeed * Time.deltaTime;
                _pitch = Mathf.Clamp(_pitch, -85f, 85f);
            }

            float zoom = input.ZoomInput;
            if (Mathf.Abs(zoom) > 0.01f)
                _targetDistance = Mathf.Clamp(_targetDistance - Mathf.Sign(zoom) * zoomStep, minZoom, maxZoom);

            // Escape / east button / right click exits without needing gameplay input.
            if (WasCancelPressed())
                End();

            if (_preview != null)
            {
                _distance = Mathf.Lerp(_distance, _targetDistance, 1f - Mathf.Exp(-zoomSmooth * Time.deltaTime));
                _preview.transform.localPosition = new Vector3(0f, 0f, _distance);
                _preview.transform.localRotation = Quaternion.Euler(_pitch, _yaw, 0f);
            }
        }

        public void Begin(ItemDefinition definition, GameObject worldSource)
        {
            if (definition == null || _active)
                return;

            Resolve();
            _active = true;
            _definition = definition;
            _worldSource = worldSource;
            _worldSourceWasActive = worldSource != null && worldSource.activeSelf;
            _yaw = 0f;
            _pitch = 0f;
            _distance = previewDistance;
            _targetDistance = previewDistance;

            if (worldSource != null)
                worldSource.SetActive(false);

            _preview = CreatePreview(definition);
            if (player != null)
                player.LockMovement("Examine");
            if (input != null)
            {
                input.SetControlLock("Examine", true);
                input.SetControlLock("LookLock", true);
            }

            GameplayEvents.RequestUi(GameplayPanel.Examine, definition.DisplayName, definition.Description);
        }

        public void End()
        {
            if (!_active)
                return;

            _active = false;
            if (_preview != null)
                Destroy(_preview);
            _preview = null;

            if (_worldSource != null)
                _worldSource.SetActive(_worldSourceWasActive);
            _worldSource = null;

            if (player != null)
                player.UnlockMovement("Examine");
            if (input != null)
            {
                input.SetControlLock("Examine", false);
                input.SetControlLock("LookLock", false);
            }

            _definition = null;
            GameplayEvents.RequestUi(GameplayPanel.None);
        }

        private GameObject CreatePreview(ItemDefinition definition)
        {
            Transform parent = previewParent != null ? previewParent :
                (playerCamera != null ? playerCamera.transform : transform);

            GameObject preview;
            if (definition.WorldPrefab != null)
            {
                preview = Instantiate(definition.WorldPrefab, parent);
                Collider[] colliders = preview.GetComponentsInChildren<Collider>(true);
                for (int i = 0; i < colliders.Length; i++)
                    colliders[i].enabled = false;
                Rigidbody[] bodies = preview.GetComponentsInChildren<Rigidbody>(true);
                for (int i = 0; i < bodies.Length; i++)
                {
                    bodies[i].isKinematic = true;
                    bodies[i].detectCollisions = false;
                }
                Behaviour[] behaviours = preview.GetComponentsInChildren<Behaviour>(true);
                for (int i = 0; i < behaviours.Length; i++)
                {
                    if (behaviours[i] is MonoBehaviour && !(behaviours[i] is Transform))
                        behaviours[i].enabled = false;
                }
            }
            else
            {
                preview = GameObject.CreatePrimitive(PrimitiveType.Cube);
                preview.name = "Preview_" + definition.DisplayName;
                preview.transform.SetParent(parent, false);
                float size = Mathf.Clamp(definition.Size, 0.08f, 0.28f);
                preview.transform.localScale = Vector3.one * size;
                Collider collider = preview.GetComponent<Collider>();
                if (collider != null)
                    Destroy(collider);
            }

            preview.layer = LayerMask.NameToLayer("Ignore Raycast");
            preview.transform.localPosition = new Vector3(0f, 0f, _distance);
            preview.transform.localRotation = Quaternion.identity;
            return preview;
        }

        private bool WasCancelPressed()
        {
            if (Keyboard.current != null &&
                (Keyboard.current.escapeKey.wasPressedThisFrame || Keyboard.current.eKey.wasPressedThisFrame))
                return true;

            if (Mouse.current != null && Mouse.current.rightButton.wasPressedThisFrame)
                return true;

            if (Gamepad.current != null && Gamepad.current.buttonEast.wasPressedThisFrame)
                return true;

            return false;
        }

        private void Resolve()
        {
            if (player == null)
                player = GetComponent<PlayerContext>();
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (playerCamera == null)
                playerCamera = player != null ? player.Camera : GetComponentInChildren<Camera>();
            if (previewParent == null && playerCamera != null)
                previewParent = playerCamera.transform;
        }
    }
}
