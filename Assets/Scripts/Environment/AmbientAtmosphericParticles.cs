using UnityEngine;

namespace OriginalEntity.Environment
{
    /// <summary>
    /// Lightweight procedural atmospheric particle emitter aligned with Art Direction §3.2:
    /// - Dust: fine floating indoor motes (Level 0 — no global fog).
    /// - ColdMist: low creeping cryogenic vapor (Level -1 Cold Room).
    /// - PipeSteam: subtle escaping industrial pipe steam (Level -1 Utility Shaft & Wash Corridor).
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class AmbientAtmosphericParticles : MonoBehaviour
    {
        public enum EffectKind
        {
            Dust,
            ColdMist,
            PipeSteam
        }

        [SerializeField] private EffectKind kind = EffectKind.Dust;
        [SerializeField] private Vector3 volumeSize = new Vector3(6f, 2.4f, 6f);
        [SerializeField] private float emissionRate = 10f;

        public void Configure(EffectKind effectKind, Vector3 size, float rate)
        {
            kind = effectKind;
            volumeSize = size;
            emissionRate = rate;
        }

        private void Start()
        {
            ParticleSystem ps = GetComponent<ParticleSystem>();
            if (ps == null) ps = gameObject.AddComponent<ParticleSystem>();

            var main = ps.main;
            main.loop = true;
            main.simulationSpace = ParticleSystemSimulationSpace.Local;

            var emission = ps.emission;
            emission.rateOverTime = emissionRate;

            var shape = ps.shape;
            shape.shapeType = ParticleSystemShapeType.Box;
            shape.scale = volumeSize;

            var vel = ps.velocityOverLifetime;
            vel.enabled = true;

            Color baseColor;
            if (kind == EffectKind.Dust)
            {
                main.startLifetime = 6.5f;
                main.startSpeed = 0.04f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.015f, 0.035f);
                baseColor = new Color(0.84f, 0.86f, 0.85f, 0.16f); // #D8DCD6 subtle dust
                main.maxParticles = 90;
                vel.x = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.03f, 0.02f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.04f, 0.04f);
            }
            else if (kind == EffectKind.ColdMist)
            {
                main.startLifetime = 5.5f;
                main.startSpeed = 0.08f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.65f, 1.35f);
                baseColor = new Color(0.61f, 0.69f, 0.72f, 0.11f); // #9BAFB7 cold vapor
                main.maxParticles = 60;
                vel.x = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.02f, 0.05f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.08f, 0.08f);
            }
            else // PipeSteam
            {
                main.startLifetime = 2.4f;
                main.startSpeed = 0.45f;
                main.startSize = new ParticleSystem.MinMaxCurve(0.22f, 0.62f);
                baseColor = new Color(0.83f, 0.88f, 0.87f, 0.16f); // #D4E0DF steam
                main.maxParticles = 50;
                vel.x = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
                vel.y = new ParticleSystem.MinMaxCurve(-0.35f, -0.10f);
                vel.z = new ParticleSystem.MinMaxCurve(-0.06f, 0.06f);
            }

            main.startColor = baseColor;

            var colOverLife = ps.colorOverLifetime;
            colOverLife.enabled = true;
            Gradient g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.25f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) }
            );
            colOverLife.color = new ParticleSystem.MinMaxGradient(g);

            var rend = ps.GetComponent<ParticleSystemRenderer>();
            rend.renderMode = ParticleSystemRenderMode.Billboard;
            Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit") ?? Shader.Find("Particles/Standard Unlit");
            if (shader != null)
            {
                Material mat = new Material(shader);
                mat.SetColor("_BaseColor", baseColor);
                mat.SetFloat("_Surface", 1f);
                mat.SetInt("_ZWrite", 0);
                rend.sharedMaterial = mat;
            }
        }
    }
}
