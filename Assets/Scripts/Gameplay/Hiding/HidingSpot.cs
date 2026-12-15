using System;
using System.Collections.Generic;
using Bodycam.Player;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Universal hiding place (locker, cabinet, under desk, behind object). It owns
    /// only spatial data and occupancy state; the player controller handles movement.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class HidingSpot : MonoBehaviour, IInteractable, ISaveable
    {
        private static readonly List<HidingSpot> Registry = new List<HidingSpot>();

        [Header("Identity")]
        [SerializeField] private string spotId;
        [SerializeField] private string displayName = "Escondite";

        [Header("Points")]
        [SerializeField] private Transform cameraAnchor;
        [SerializeField] private Transform hidePosition;
        [SerializeField] private Transform exitPoint;
        [SerializeField] private float cameraHeight = 1.55f;

        [Header("Visibility")]
        [Tooltip("0 = completely hidden, 1 = as visible as standing in the open.")]
        [SerializeField, Range(0f, 1f)] private float visibilityFactor = 0f;
        [SerializeField] private bool blockSound;
        [SerializeField] private bool canBeSearched = true;

        [Header("Behaviour")]
        [SerializeField] private bool allowEnter = true;
        [SerializeField] private bool allowExitAnywhere;

        private bool _occupied;
        private UniqueId _uniqueId;

        public string SpotId => string.IsNullOrWhiteSpace(spotId)
            ? (_uniqueId != null ? _uniqueId.Id : name)
            : spotId;
        public string DisplayName => displayName;
        public bool IsOccupied => _occupied;
        public bool CanBeSearched => canBeSearched;
        public float VisibilityFactor => visibilityFactor;
        public bool BlockSound => blockSound;
        public bool AllowExitAnywhere => allowExitAnywhere;
        public Transform CameraAnchor => cameraAnchor;
        public Transform ExitPoint => exitPoint;
        public float CameraHeight => cameraHeight;
        public string SaveId => "hiding:" + SpotId;
        public static IReadOnlyList<HidingSpot> All => Registry;

        public Vector3 HidePosition => hidePosition != null ? hidePosition.position : transform.position;
        public Quaternion HideRotation => hidePosition != null ? hidePosition.rotation : transform.rotation;

        public void Configure(string id, string label, Transform hidePos, Transform camAnchor,
            Transform exit, float visibility = 0f, bool blocksSound = true)
        {
            if (!string.IsNullOrWhiteSpace(id)) spotId = id;
            if (!string.IsNullOrWhiteSpace(label)) displayName = label;
            hidePosition = hidePos != null ? hidePos : transform;
            cameraAnchor = camAnchor != null ? camAnchor : hidePosition;
            exitPoint = exit != null ? exit : transform;
            visibilityFactor = Mathf.Clamp01(visibility);
            blockSound = blocksSound;
            allowEnter = true;
        }

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            if (hidePosition == null)
                hidePosition = transform;
            if (cameraAnchor == null)
                cameraAnchor = hidePosition;
            if (exitPoint == null)
                exitPoint = transform;
        }

        private void OnEnable()
        {
            if (!Registry.Contains(this))
                Registry.Add(this);
            SaveManager.Register(this);
        }

        private void OnDisable()
        {
            Registry.Remove(this);
            SaveManager.Unregister(this);
        }

        public bool CanInteract(InteractionContext context) => allowEnter && (!_occupied || context?.Hiding?.CurrentSpot == this);
        public string DisplayNameForPrompt => displayName;

        public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
        {
            if (_occupied)
                return new[] { new InteractionAction(InteractionType.Custom, "Salir del escondite", "E") };
            return new[]
            {
                new InteractionAction(InteractionType.Custom, "Esconderse", "E", allowEnter,
                    allowEnter ? null : "No disponible")
            };
        }

        public bool Interact(InteractionContext context, InteractionType type)
        {
            PlayerHiding hiding = context?.Hiding;
            if (hiding == null)
                hiding = PlayerContext.Instance != null ? PlayerContext.Instance.Hiding : null;
            if (hiding == null)
                return false;

            if (hiding.IsHidden)
            {
                hiding.Exit();
                return true;
            }

            if (!allowEnter)
                return false;
            return hiding.Enter(this);
        }

        public bool TryOccupy()
        {
            if (_occupied)
                return false;
            _occupied = true;
            GameplayEvents.RaiseHideSpot(SpotId, true);
            return true;
        }

        public void Release()
        {
            if (!_occupied)
                return;
            _occupied = false;
            GameplayEvents.RaiseHideSpot(SpotId, false);
        }

        public string CaptureState() => JsonUtility.ToJson(new State { occupied = _occupied });
        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            _occupied = state != null && state.occupied;
        }

        [Serializable]
        private sealed class State
        {
            public bool occupied;
        }
    }

}
