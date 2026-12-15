using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Activates the scene's Watcher when the player enters its authored encounter
    /// volume. Polling the volume avoids depending on trigger callback/Rigidbody setup.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(BoxCollider))]
    public sealed class WatcherActivationTrigger : MonoBehaviour
    {
        [SerializeField] private WatcherController watcher;
        [SerializeField] private string watcherObjectName = "Watcher_Entity01";

        private BoxCollider _trigger;
        private bool _activated;

        private void Awake()
        {
            _trigger = GetComponent<BoxCollider>();
            _trigger.isTrigger = true;
            if (watcher == null)
            {
                GameObject watcherObject = GameObject.Find(watcherObjectName);
                if (watcherObject != null)
                    watcher = watcherObject.GetComponent<WatcherController>();
            }
        }

        private void Update()
        {
            if (_activated || watcher == null || watcher.CurrentState != WatcherState.Dormant)
                return;

            PlayerContext player = PlayerContext.Instance;
            if (player == null || !player.gameObject.activeInHierarchy)
                return;

            bool playerInside = player.Controller != null
                ? _trigger.bounds.Intersects(player.Controller.bounds)
                : _trigger.bounds.Contains(player.transform.position);
            if (playerInside)
            {
                _activated = true;
                watcher.Activate();
            }
        }

        private void OnValidate()
        {
            BoxCollider box = GetComponent<BoxCollider>();
            if (box != null)
                box.isTrigger = true;
        }
    }
}
