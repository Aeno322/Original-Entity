using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Placed on the child GameObject hosting the Animator when the Animator is not on
    /// the Watcher root, so Unity Animation Events forward cleanly to WatcherAudioController.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherAnimationEventRelay : MonoBehaviour
    {
        [SerializeField] private WatcherAudioController audioController;

        private WatcherAudioController Resolve()
        {
            if (audioController == null)
                audioController = GetComponentInParent<WatcherAudioController>();
            return audioController;
        }

        public void OnWatcherFootstep() => Resolve()?.OnWatcherFootstep();
        public void OnWatcherAttackHit() => Resolve()?.OnWatcherAttackHit();
        public void OnWatcherClosetScrape() => Resolve()?.OnWatcherClosetScrape();
    }
}
