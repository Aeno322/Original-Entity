using UnityEngine;
using UnityEngine.InputSystem;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Minimal first-person interaction raycaster for Original Entity.
    /// Press 'F' while looking at an InteractableDoor within reach to open/close it.
    /// Follows Art Direction Section 5.1 (minimal #D5DCDA cue only when aiming at interactables).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class PlayerInteractor : MonoBehaviour
    {
        [Header("Interaction")]
        [SerializeField] private float reachDistance = 2.65f;
        [SerializeField] private LayerMask interactionMask = ~0;

        private Camera _cam;
        private InteractableDoor _focusedDoor;
        private GUIStyle _promptStyle;

        private void Start()
        {
            ResolveCamera();
        }

        private void ResolveCamera()
        {
            _cam = GetComponentInChildren<Camera>();
            if (_cam == null) _cam = Camera.main;
        }

        private void Update()
        {
            if (_cam == null)
            {
                ResolveCamera();
                if (_cam == null) return;
            }

            _focusedDoor = null;
            var ray = new Ray(_cam.transform.position, _cam.transform.forward);
            if (Physics.Raycast(ray, out var hit, reachDistance, interactionMask, QueryTriggerInteraction.Ignore))
            {
                _focusedDoor = hit.collider.GetComponentInParent<InteractableDoor>();
            }

            if (_focusedDoor != null && IsInteractKeyPressed())
            {
                _focusedDoor.Interact();
            }
        }

        private static bool IsInteractKeyPressed()
        {
            var kb = Keyboard.current;
            return kb != null && kb.fKey.wasPressedThisFrame;
        }

        private void OnGUI()
        {
            if (_focusedDoor == null) return;

            if (_promptStyle == null)
            {
                _promptStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontSize = 15,
                    fontStyle = FontStyle.Bold
                };
                _promptStyle.normal.textColor = new Color(0.835f, 0.863f, 0.855f, 0.88f); // #D5DCDA
            }

            float cx = Screen.width * 0.5f;
            float cy = Screen.height * 0.5f;

            // Minimal center dot + clean prompt below crosshair
            var prev = GUI.color;
            GUI.color = new Color(0.835f, 0.863f, 0.855f, 0.55f);
            GUI.DrawTexture(new Rect(cx - 2f, cy - 2f, 4f, 4f), Texture2D.whiteTexture);
            GUI.color = prev;

            string text = _focusedDoor.GetPromptText();
            GUI.Label(new Rect(cx - 110f, cy + 16f, 220f, 26f), text, _promptStyle);
        }
    }
}
