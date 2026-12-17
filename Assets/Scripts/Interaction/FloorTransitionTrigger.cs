using Bodycam.Gameplay;
using UnityEngine;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Box trigger placed at a staircase landing to load the connected floor scene seamlessly.
    /// </summary>
    [RequireComponent(typeof(BoxCollider))]
    [DisallowMultipleComponent]
    public sealed class FloorTransitionTrigger : MonoBehaviour, IWatcherTerritoryExclusion
    {
        [SerializeField] private string targetSceneName;
        [SerializeField] private string targetSpawnId;

        public Bounds GetTerritoryExclusionBounds()
        {
            BoxCollider col = GetComponent<BoxCollider>();
            if (col != null) return col.bounds;
            return new Bounds(transform.position, Vector3.one);
        }

        public void Configure(string sceneName, string spawnId)
        {
            targetSceneName = sceneName;
            targetSpawnId = spawnId;
        }

        private void Reset()
        {
            var col = GetComponent<BoxCollider>();
            if (col != null)
                col.isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (FloorTransitionManager.IsBlocked || other == null)
                return;

            if (!IsPlayerCollider(other))
                return;

            FloorTransitionManager.TransitionTo(targetSceneName, targetSpawnId);
        }

        private static bool IsPlayerCollider(Collider other)
        {
            if (other.CompareTag("Player"))
                return true;

            if (other.GetComponentInParent<CharacterController>() != null)
                return true;

            Transform root = other.transform.root;
            return root != null && root.name == "Player";
        }
    }
}
