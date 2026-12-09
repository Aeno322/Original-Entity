using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Central interaction manager. Casts from the camera, resolves the closest
    /// interactable with line-of-sight, publishes a generic prompt and executes the
    /// primary/secondary action. Individual objects only expose the actions they
    /// support, so adding a new interactable never touches this class.
    /// </summary>
    [DefaultExecutionOrder(-40)]
    [DisallowMultipleComponent]
    public sealed class InteractionScanner : MonoBehaviour
    {
        private const int HitBufferSize = 24;

        [Header("References")]
        [SerializeField] private PlayerContext player;
        [SerializeField] private PlayerInputHandler input;
        [SerializeField] private Camera playerCamera;

        [Header("Detection")]
        [SerializeField, Min(0.1f)] private float maxDistance = 2.6f;
        [SerializeField] private LayerMask interactionMask = ~0;
        [SerializeField] private QueryTriggerInteraction triggerInteraction = QueryTriggerInteraction.Ignore;
        [SerializeField] private bool requireLineOfSight = true;
        [SerializeField] private bool debugRay;

        private readonly RaycastHit[] _hits = new RaycastHit[HitBufferSize];
        private readonly List<InteractionAction> _actions = new List<InteractionAction>(4);
        private IInteractable _current;
        private Collider _currentCollider;
        private InteractionContext _context;
        private string _promptSignature;

        public IInteractable Current => _current;
        public bool HasTarget => _current != null;
        public float MaxDistance => maxDistance;

        private void Awake() => Resolve();

        private void Update()
        {
            Resolve();
            if (player == null || input == null || playerCamera == null)
            {
                ClearTarget();
                return;
            }

            bool modal = input.HasControlLock("UI") || input.HasControlLock("Examine") ||
                         input.HasControlLock("Hidden") || input.HasControlLock("Paused") ||
                         (player.Hiding != null && player.Hiding.IsHidden) ||
                         !input.InputEnabled;

            if (modal)
            {
                ClearTarget();
                return;
            }

            Scan();

            if (input.ConsumeInteractPressed())
                ExecutePrimary();

            if (input.ConsumeAltInteractPressed())
                ExecuteSecondary();
        }

        private void Scan()
        {
            Ray ray = new Ray(playerCamera.transform.position, playerCamera.transform.forward);
            _context = InteractionContext.FromPlayer(player, ray, maxDistance);

            IInteractable found = null;
            Collider foundCollider = null;

            int count = Physics.RaycastNonAlloc(ray, _hits, maxDistance, interactionMask, triggerInteraction);
            if (count > 0)
            {
                // Find the nearest blocking hit. Triggers are ignored; the first
                // non-trigger collider decides whether an interactable is reachable.
                int nearestIndex = -1;
                float nearestDistance = float.MaxValue;
                for (int i = 0; i < count; i++)
                {
                    Collider collider = _hits[i].collider;
                    if (collider == null || IsPartOfPlayer(collider))
                        continue;
                    if (_hits[i].distance < nearestDistance)
                    {
                        nearestDistance = _hits[i].distance;
                        nearestIndex = i;
                    }
                }

                if (nearestIndex >= 0)
                {
                    Collider hit = _hits[nearestIndex].collider;
                    IInteractable interactable = hit.GetComponentInParent<IInteractable>();
                    if (interactable != null && interactable.CanInteract(_context))
                    {
                        found = interactable;
                        foundCollider = hit;
                    }
                    else if (!requireLineOfSight)
                    {
                        // Optional mode: allow interaction through thin blockers.
                        for (int i = 0; i < count; i++)
                        {
                            Collider other = _hits[i].collider;
                            if (other == null || IsPartOfPlayer(other))
                                continue;
                            IInteractable candidate = other.GetComponentInParent<IInteractable>();
                            if (candidate != null && candidate.CanInteract(_context))
                            {
                                found = candidate;
                                foundCollider = other;
                                break;
                            }
                        }
                    }
                }
            }

            if (found == null)
            {
                ClearTarget();
                return;
            }

            if (found != _current || foundCollider != _currentCollider)
            {
                _current = found;
                _currentCollider = foundCollider;
                GameplayEvents.RaiseInteractionTarget(found.DisplayName, true);
            }

            PublishPrompt();
        }

        private void PublishPrompt()
        {
            _actions.Clear();
            IReadOnlyList<InteractionAction> actions = _current.GetActions(_context);
            if (actions != null)
            {
                for (int i = 0; i < actions.Count; i++)
                {
                    if (actions[i].Enabled)
                        _actions.Add(actions[i]);
                }
                if (_actions.Count == 0 && actions.Count > 0)
                    _actions.Add(actions[0]); // Disabled: show the reason.
            }

            if (_actions.Count == 0)
            {
                GameplayEvents.RaiseInteractionPrompt(new InteractionPrompt(
                    _current.DisplayName, "Sin acciones", string.Empty, false, "No disponible", false, null));
                _promptSignature = "empty";
                return;
            }

            InteractionAction primary = _actions[0];
            string secondary = _actions.Count > 1 ? _actions[1].Label : null;
            string signature = _current.DisplayName + "|" + primary.Label + "|" + primary.Enabled +
                               "|" + primary.DisabledReason + "|" + secondary;
            if (signature == _promptSignature)
                return;

            _promptSignature = signature;
            GameplayEvents.RaiseInteractionPrompt(new InteractionPrompt(
                _current.DisplayName,
                primary.ActionLabelSafe(),
                primary.InputHint,
                primary.Enabled,
                primary.DisabledReason,
                secondary != null,
                secondary));
        }

        private void ExecutePrimary()
        {
            if (_current == null || _actions.Count == 0)
                return;

            InteractionAction action = _actions[0];
            if (!action.Enabled)
            {
                GameplayEvents.Message(string.IsNullOrWhiteSpace(action.DisabledReason)
                    ? "No se puede interactuar"
                    : action.DisabledReason);
                return;
            }

            if (_current.Interact(_context, action.Type))
                GameplayEvents.RaiseNoise(player.transform.position, 0.25f, player.gameObject);
        }

        private void ExecuteSecondary()
        {
            if (_current == null || _actions.Count < 2)
                return;

            InteractionAction action = _actions[1];
            if (!action.Enabled)
            {
                GameplayEvents.Message(string.IsNullOrWhiteSpace(action.DisabledReason)
                    ? "No se puede interactuar"
                    : action.DisabledReason);
                return;
            }

            if (_current.Interact(_context, action.Type))
                GameplayEvents.RaiseNoise(player.transform.position, 0.2f, player.gameObject);
        }

        private void ClearTarget()
        {
            if (_current != null)
                GameplayEvents.RaiseInteractionTarget(string.Empty, false);
            _current = null;
            _currentCollider = null;
            _actions.Clear();
            if (_promptSignature != null)
            {
                _promptSignature = null;
                GameplayEvents.RaiseInteractionPrompt(new InteractionPrompt(
                    string.Empty, string.Empty, string.Empty, false, null, false, null));
            }
        }

        private bool IsPartOfPlayer(Collider collider)
        {
            if (collider == null)
                return true;
            Transform target = collider.transform;
            return target == transform || target.IsChildOf(transform) || target == player.transform ||
                   target.IsChildOf(player.transform);
        }

        private void Resolve()
        {
            if (player == null)
                player = GetComponent<PlayerContext>();
            if (player == null)
                player = PlayerContext.Instance;
            if (input == null)
                input = GetComponent<PlayerInputHandler>();
            if (playerCamera == null)
                playerCamera = player != null ? player.Camera : GetComponentInChildren<Camera>();
        }

        private void OnDrawGizmosSelected()
        {
            if (!debugRay || playerCamera == null)
                return;
            Gizmos.color = Color.cyan;
            Gizmos.DrawRay(playerCamera.transform.position, playerCamera.transform.forward * maxDistance);
        }
    }

    internal static class InteractionActionExtensions
    {
        public static string ActionLabelSafe(this InteractionAction action) =>
            string.IsNullOrWhiteSpace(action.Label) ? action.Type.ToString() : action.Label;
    }
}
