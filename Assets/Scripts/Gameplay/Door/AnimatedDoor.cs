using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>Door driven by an Animator state/trigger for bespoke animations.</summary>
    [DisallowMultipleComponent]
    public sealed class AnimatedDoor : DoorController
    {
        [Header("Animator")]
        [SerializeField] private Animator animator;
        [SerializeField] private string openStateName = "Open";
        [SerializeField] private string closeStateName = "Close";
        [SerializeField] private string openBoolParameter = "IsOpen";
        [SerializeField] private bool useStatePlayback = true;

        private int _openBoolHash;

        protected override void Awake()
        {
            base.Awake();
            if (animator == null)
                animator = GetComponentInChildren<Animator>();
            if (!string.IsNullOrWhiteSpace(openBoolParameter))
                _openBoolHash = Animator.StringToHash(openBoolParameter);
            ApplyOpenState(_open, true);
        }

        protected override void UpdateMotion(float deltaTime)
        {
            _moving = false;
        }

        protected override void ApplyOpenState(bool open, bool instant)
        {
            _open = open;
            if (animator == null)
                return;

            if (_openBoolHash != 0)
                animator.SetBool(_openBoolHash, open);

            if (useStatePlayback)
            {
                string state = open ? openStateName : closeStateName;
                if (!string.IsNullOrWhiteSpace(state))
                {
                    int hash = Animator.StringToHash(state);
                    AnimatorStateInfo info = animator.GetCurrentAnimatorStateInfo(0);
                    if (instant)
                        animator.Play(hash, 0, open ? 1f : 0f);
                    else if (info.shortNameHash != hash)
                        animator.Play(hash, 0, 0f);
                }
            }
        }
    }
}
