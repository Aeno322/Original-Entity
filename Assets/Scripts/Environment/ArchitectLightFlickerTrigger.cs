using System.Collections;
using UnityEngine;

namespace OriginalEntity.Environment
{
    /// <summary>
    /// Narrative lighting cue (Trigger_03_ArchitectLightGuide): triggers a subtle,
    /// physically grounded fluorescent ballast flicker on the nearest overhead corridor
    /// light when the player enters the trigger volume.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class ArchitectLightFlickerTrigger : MonoBehaviour
    {
        [SerializeField] private Light targetLight;
        [SerializeField] private float searchRadius = 8f;
        [SerializeField] private float flickerDuration = 4.5f;

        private bool _triggered;
        private float _baseIntensity;

        public void Configure(Light lightToFlicker)
        {
            targetLight = lightToFlicker;
        }

        private void Start()
        {
            if (targetLight == null)
                targetLight = FindNearestLight();
            if (targetLight != null)
                _baseIntensity = targetLight.intensity;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (_triggered || other == null)
                return;
            if (!other.CompareTag("Player") && other.GetComponentInParent<CharacterController>() == null)
                return;

            if (targetLight == null)
                targetLight = FindNearestLight();
            if (targetLight == null)
                return;

            _triggered = true;
            _baseIntensity = targetLight.intensity;
            StartCoroutine(FlickerRoutine());
        }

        private Light FindNearestLight()
        {
            Light best = null;
            float bestDistSq = searchRadius * searchRadius;
            Light[] lights = FindObjectsByType<Light>(FindObjectsSortMode.None);
            Vector3 origin = transform.position;
            for (int i = 0; i < lights.Length; i++)
            {
                Light l = lights[i];
                if (l == null || l.type == LightType.Directional) continue;
                float d2 = (l.transform.position - origin).sqrMagnitude;
                if (d2 < bestDistSq)
                {
                    bestDistSq = d2;
                    best = l;
                }
            }
            return best;
        }

        private IEnumerator FlickerRoutine()
        {
            float elapsed = 0f;
            while (elapsed < flickerDuration && targetLight != null)
            {
                float burst = Mathf.PerlinNoise(Time.time * 18f, 0.37f);
                float factor = burst < 0.35f ? 0.12f : (burst < 0.55f ? 0.55f : 1.0f);
                targetLight.intensity = _baseIntensity * factor;
                yield return new WaitForSeconds(Random.Range(0.04f, 0.11f));
                elapsed += 0.08f;
            }
            if (targetLight != null)
                targetLight.intensity = _baseIntensity;
        }
    }
}
