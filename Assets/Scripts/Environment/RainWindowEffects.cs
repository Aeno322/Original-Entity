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
            var ps = GetComponent<ParticleSystem>();
            if (ps == null) ps = gameObject.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.startLifetime = 0.55f;
            main.startSpeed = 7.5f;
            main.startSize = 0.035f;
            main.startColor = new Color(0.62f, 0.72f, 0.78f, 0.38f);
            main.simulationSpace = ParticleSystemSimulationSpace.Local;
            main.maxParticles = 140;

            var emission = ps.emission;
            emission.rateOverTime = rainRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = new Vector3(width, 0.1f, 0.35f);
            shape.position = new Vector3(0f, height * 0.55f, 0f);

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;
            vel.x = -0.8f;
            vel.y = -7.2f;
            vel.z = 0f;

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Stretch;
            rend.lengthScale = 5.5f;
            rend.velocityScale = 0.05f;
            var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                var mat = new Material(shader);
                mat.SetColor("_BaseColor", new Color(0.65f, 0.75f, 0.80f, 0.35f));
                rend.sharedMaterial = mat;
            }
        }
    }
}
