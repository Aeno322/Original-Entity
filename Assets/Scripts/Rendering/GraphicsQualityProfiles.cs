using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Bodycam.Rendering
{
    /// <summary>
    /// Runtime graphics presets for the project's URP quality assets.
    /// A settings screen can call Apply(GraphicsProfile) and read CurrentProfile.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class GraphicsQualityProfiles : MonoBehaviour
    {
        public enum GraphicsProfile { Low, Medium, High }

        private const string PreferenceKey = "graphics.profile";
        private static GraphicsQualityProfiles instance;

        public static GraphicsProfile CurrentProfile { get; private set; } = GraphicsProfile.High;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void Bootstrap()
        {
            if (instance != null) return;
            var host = new GameObject("Graphics Quality Profiles");
            DontDestroyOnLoad(host);
            instance = host.AddComponent<GraphicsQualityProfiles>();
        }

        private void Awake()
        {
            if (instance != null && instance != this)
            {
                Destroy(gameObject);
                return;
            }

            instance = this;
            DontDestroyOnLoad(gameObject);
            int saved = PlayerPrefs.GetInt(PreferenceKey, (int)GraphicsProfile.High);
            Apply((GraphicsProfile)Mathf.Clamp(saved, 0, 2), false);
        }

        public static void Apply(GraphicsProfile profile) => Apply(profile, true);

        private static void Apply(GraphicsProfile profile, bool save)
        {
            CurrentProfile = profile;

            switch (profile)
            {
                case GraphicsProfile.Low:
                    SelectBaseQuality("Mobile");
                    ApplyUrp(0.80f, 1024, 512, 30f);
                    QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Low;
                    QualitySettings.shadowCascades = 0;
                    QualitySettings.vSyncCount = 1;
                    break;
                case GraphicsProfile.Medium:
                    SelectBaseQuality("PC");
                    ApplyUrp(0.90f, 2048, 1024, 40f);
                    QualitySettings.shadowResolution = UnityEngine.ShadowResolution.Medium;
                    QualitySettings.shadowCascades = 2;
                    QualitySettings.vSyncCount = 1;
                    break;
                default:
                    SelectBaseQuality("PC");
                    ApplyUrp(1f, 2048, 2048, 50f);
                    QualitySettings.shadowResolution = UnityEngine.ShadowResolution.High;
                    QualitySettings.shadowCascades = 4;
                    QualitySettings.vSyncCount = 1;
                    break;
            }

            if (save)
            {
                PlayerPrefs.SetInt(PreferenceKey, (int)profile);
                PlayerPrefs.Save();
            }
        }

        private static void ApplyUrp(float scale, int mainShadowResolution,
            int additionalShadowResolution, float shadowDistance)
        {
            if (!(GraphicsSettings.currentRenderPipeline is UniversalRenderPipelineAsset urp))
                return;

            urp.renderScale = scale;
            // The PC renderer is deferred; URP MSAA does not apply to deferred rendering.
            urp.msaaSampleCount = 1;
            urp.mainLightShadowmapResolution = mainShadowResolution;
            urp.additionalLightsShadowmapResolution = additionalShadowResolution;
            urp.shadowDistance = shadowDistance;
        }

        private static void SelectBaseQuality(string preferredName)
        {
            string[] available = QualitySettings.names;
            for (int i = 0; i < available.Length; i++)
            {
                if (available[i] == preferredName)
                {
                    QualitySettings.SetQualityLevel(i, true);
                    return;
                }
            }

            if (available.Length > 0)
                QualitySettings.SetQualityLevel(Mathf.Clamp(QualitySettings.GetQualityLevel(), 0, available.Length - 1), true);
        }
    }
}
