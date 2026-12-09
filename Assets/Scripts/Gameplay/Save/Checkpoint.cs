using Bodycam.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Gameplay
{

    /// <summary>Interactable checkpoint that writes a dedicated checkpoint save slot.</summary>
    [DisallowMultipleComponent]
    public sealed class Checkpoint : MonoBehaviour, IInteractable
    {
        [SerializeField] private string displayName = "Punto de control";
        [SerializeField] private int slot = 99;
        [SerializeField] private bool saveOnTrigger = true;

        private bool _savedThisVisit;

        public string DisplayName => displayName;

        public bool CanInteract(InteractionContext context) => true;

        public System.Collections.Generic.IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Activate, "Guardar punto de control", "E")
            };
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            return SaveManager.SaveCheckpoint(slot);
        }

        private void OnTriggerEnter(Collider other)
        {
            if (!saveOnTrigger || _savedThisVisit)
                return;
            if (other.GetComponentInParent<PlayerContext>() == null)
                return;
            _savedThisVisit = true;
            SaveManager.SaveCheckpoint(slot);
        }

        private void OnTriggerExit(Collider other)
        {
            if (other.GetComponentInParent<PlayerContext>() != null)
                _savedThisVisit = false;
        }
    }

}
