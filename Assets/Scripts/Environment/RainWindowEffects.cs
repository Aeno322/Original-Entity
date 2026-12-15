using UnityEngine;

namespace OriginalEntity.Environment
{
    /// <summary>
    /// Spawns lightweight GPU-cheap falling rain streaks outside exterior windows
    /// in front of the dark rainy pine forest diorama backdrop.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class RainWindowEffects : MonoBehaviour
    {
        [SerializeField] private float width = 3.2f;
        [SerializeField] private float height = 2.4f;
        [SerializeField] private float rainRate = 55f;

        public void Configure(float w, float h)
        {
            width = w;
            height = h;
        }

        private void Start()
        {
            // Visual rain generation intentionally disabled.
            var ps = GetComponent<ParticleSystem>();
            if (ps != null)
            {
                ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                Destroy(ps);
            }
        }
    }
}
