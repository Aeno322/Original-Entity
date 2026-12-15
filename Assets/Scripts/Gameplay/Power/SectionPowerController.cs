using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Owns the electrical state of one section. Captures an exact snapshot of
    /// every Light and emissive material under its section root, cuts all of them
    /// when the section loses power and restores the original values/references
    /// exactly when power returns. Calls do not touch lightmaps or GI data.
    /// </summary>
    [DefaultExecutionOrder(-140)]
    [DisallowMultipleComponent]
    public sealed class SectionPowerController : MonoBehaviour
    {
        private sealed class LightSnapshot
        {
            public Light light;
            public bool enabled;
            public float intensity;
            public Color color;
            public float range;
            public float spotAngle;
            public float innerSpotAngle;
            public LightType type;
            public LightShadows shadows;
            public float shadowStrength;
            public float shadowBias;
            public float shadowNormalBias;
            public float shadowNearPlane;
            public LightRenderMode renderMode;
            public int cullingMask;
            public LightmapBakeType lightmapBakeType;
            public float bounceIntensity;
            public float colorTemperature;
            public bool useColorTemperature;
            public Vector2 areaSize;
        }

        private sealed class RendererSnapshot
        {
            public Renderer renderer;
            public Material[] originalMaterials;
            public Material[] outageMaterials;
            public bool hasEmissive;
        }

        [Header("Identity")]
        [SerializeField] private string sectionId = "section0";
        [SerializeField] private string displayName = "Sección";
        [SerializeField] private Transform sectionRoot;
        [SerializeField] private SectionGeneratorController[] generators;

        [Header("State")]
        [SerializeField] private bool startsPowered = true;
        [SerializeField] private bool dimAmbientDuringOutage = true;

        [Header("Controlled event (Administration)")]
        [SerializeField] private bool enableControlledShutdown;
        [SerializeField, Min(0f)] private float controlledShutdownDelay = 90f;

        private readonly List<LightSnapshot> _lightSnapshots = new List<LightSnapshot>(64);
        private readonly List<RendererSnapshot> _rendererSnapshots = new List<RendererSnapshot>(256);
        private readonly HashSet<Light> _capturedLights = new HashSet<Light>();
        private readonly HashSet<Renderer> _capturedRenderers = new HashSet<Renderer>();
        private readonly Dictionary<Material, Material> _materialClones = new Dictionary<Material, Material>();

        private AmbientMode _ambientMode;
        private Color _ambientSky;
        private Color _ambientEquator;
        private Color _ambientGround;
        private Color _ambientLight;
        private float _ambientIntensity;

        private bool _powered = true;
        private bool _outageApplied;
        private float _controlledShutdownElapsed;
        private bool _controlledShutdownFired;
        private bool _initialized;

        public string SectionId => sectionId;
        public string DisplayName => displayName;
        public bool IsPowered => _powered;
        public int CapturedLightCount => _lightSnapshots.Count;
        public int CapturedEmissiveRendererCount
        {
            get
            {
                int count = 0;
                for (int i = 0; i < _rendererSnapshots.Count; i++)
                    if (_rendererSnapshots[i].hasEmissive) count++;
                return count;
            }
        }
        public int CapturedEmissiveMaterialCount => _materialClones.Count;
        public IReadOnlyList<SectionGeneratorController> Generators => generators;

        public event Action<PowerSectionEvent> PowerLost;
        public event Action<PowerSectionEvent> PowerRestored;

        private void Awake()
        {
            if (sectionRoot == null)
                sectionRoot = transform;
            if (string.IsNullOrWhiteSpace(sectionId))
                sectionId = name;
            CaptureSnapshot();
            _powered = true;
            _initialized = true;
        }

        private void OnEnable()
        {
            if (generators == null)
                return;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null)
                    generators[i].StateChanged += OnGeneratorStateChanged;
            }
        }

        private void OnDisable()
        {
            if (generators == null)
                return;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null)
                    generators[i].StateChanged -= OnGeneratorStateChanged;
            }
        }

        private void Start()
        {
            bool desired = EvaluateDesiredPower();
            if (desired != _powered)
                ApplyPowerInternal(desired, true, null);
        }

        private void Update()
        {
            if (!enableControlledShutdown || _controlledShutdownFired)
                return;
            _controlledShutdownElapsed += Time.deltaTime;
            if (_controlledShutdownElapsed >= controlledShutdownDelay)
            {
                _controlledShutdownFired = true;
                TriggerControlledShutdown();
            }
        }

        private void OnDestroy()
        {
            if (_outageApplied)
                RestoreSnapshotState();
            foreach (KeyValuePair<Material, Material> pair in _materialClones)
            {
                if (pair.Value != null)
                    Destroy(pair.Value);
            }
            _materialClones.Clear();
        }

        /// <summary>Fires the configured Administration controlled shutdown event.</summary>
        public bool TriggerControlledShutdown()
        {
            SectionGeneratorController target = GetPrimaryGenerator();
            if (target == null)
                return false;
            return target.TriggerShutdown(GeneratorShutdownReason.ControlledEvent);
        }

        private SectionGeneratorController GetPrimaryGenerator()
        {
            if (generators == null)
                return null;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null && generators[i].IsOnline)
                    return generators[i];
            }
            return generators.Length > 0 ? generators[0] : null;
        }

        private void OnGeneratorStateChanged(SectionGeneratorController generator)
        {
            if (!_initialized)
                return;
            bool desired = EvaluateDesiredPower();
            if (desired != _powered)
                ApplyPowerInternal(desired, true, generator);
        }

        private bool EvaluateDesiredPower()
        {
            if (!startsPowered)
                return false;
            if (generators == null || generators.Length == 0)
                return true;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] != null && !generators[i].IsOnline)
                    return false;
            }
            return true;
        }

        private void ApplyPowerInternal(bool powered, bool fireEvents, SectionGeneratorController source)
        {
            if (_powered == powered)
                return;
            _powered = powered;
            if (powered)
                RestoreSnapshotState();
            else
                ApplyOutageState();

            if (!fireEvents)
                return;

            var evt = new PowerSectionEvent(sectionId,
                source != null ? source.GeneratorId : string.Empty,
                source != null ? source.transform.position : transform.position,
                GeneratorShutdownReason.External);
            GameplayEvents.RaiseCircuitPower(sectionId, powered);
            if (powered)
            {
                GameplayEvents.RaiseOnPowerRestored(evt);
                PowerRestored?.Invoke(evt);
            }
            else
            {
                GameplayEvents.RaiseOnPowerLost(evt);
                PowerLost?.Invoke(evt);
            }
        }

        private void CaptureSnapshot()
        {
            _lightSnapshots.Clear();
            _rendererSnapshots.Clear();
            _capturedLights.Clear();
            _capturedRenderers.Clear();
            foreach (Material clone in _materialClones.Values)
            {
                if (clone != null)
                    Destroy(clone);
            }
            _materialClones.Clear();

            if (sectionRoot == null)
                return;

            CaptureDynamicObjects();
            _ambientMode = RenderSettings.ambientMode;
            _ambientSky = RenderSettings.ambientSkyColor;
            _ambientEquator = RenderSettings.ambientEquatorColor;
            _ambientGround = RenderSettings.ambientGroundColor;
            _ambientLight = RenderSettings.ambientLight;
            _ambientIntensity = RenderSettings.ambientIntensity;
        }

        /// <summary>
        /// Captures authored objects plus objects spawned at runtime under the
        /// section root (e.g. electronic reader indicator LEDs) that were created
        /// after this controller's Awake. Called at snapshot time and before an
        /// outage, never per frame.
        /// </summary>
        private void CaptureDynamicObjects()
        {
            if (sectionRoot == null)
                return;

            Light[] lights = sectionRoot.GetComponentsInChildren<Light>(true);
            for (int i = 0; i < lights.Length; i++)
            {
                Light light = lights[i];
                if (light != null && light.name == "IdentificationGlow")
                    continue; // Keep tiny access-item markers readable during an outage.
                if (light == null || !_capturedLights.Add(light))
                    continue;
                _lightSnapshots.Add(new LightSnapshot
                {
                    light = light,
                    enabled = light.enabled,
                    intensity = light.intensity,
                    color = light.color,
                    range = light.range,
                    spotAngle = light.spotAngle,
                    innerSpotAngle = light.innerSpotAngle,
                    type = light.type,
                    shadows = light.shadows,
                    shadowStrength = light.shadowStrength,
                    shadowBias = light.shadowBias,
                    shadowNormalBias = light.shadowNormalBias,
                    shadowNearPlane = light.shadowNearPlane,
                    renderMode = light.renderMode,
                    cullingMask = light.cullingMask,
                    lightmapBakeType = light.lightmapBakeType,
                    bounceIntensity = light.bounceIntensity,
                    colorTemperature = light.colorTemperature,
                    useColorTemperature = light.useColorTemperature,
                    areaSize = light.areaSize
                });
            }

            Renderer[] renderers = sectionRoot.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < renderers.Length; i++)
            {
                Renderer renderer = renderers[i];
                if (renderer == null || !_capturedRenderers.Add(renderer))
                    continue;
                Material[] originals = renderer.sharedMaterials;
                Material[] outage = new Material[originals.Length];
                bool hasEmissive = false;
                for (int m = 0; m < originals.Length; m++)
                {
                    Material material = originals[m];
                    outage[m] = material;
                    if (!IsOutageControlledMaterial(material))
                        continue;
                    hasEmissive = true;
                    if (!_materialClones.TryGetValue(material, out Material clone))
                    {
                        clone = new Material(material)
                        {
                            name = material.name + " (Outage)",
                            hideFlags = HideFlags.HideAndDontSave
                        };
                        _materialClones[material] = clone;
                    }
                    outage[m] = clone;
                }
                _rendererSnapshots.Add(new RendererSnapshot
                {
                    renderer = renderer,
                    originalMaterials = originals,
                    outageMaterials = outage,
                    hasEmissive = hasEmissive
                });
            }
        }

        private static bool IsOutageControlledMaterial(Material material)
        {
            if (material == null)
                return false;
            if (material.HasProperty("_EmissionColor"))
            {
                Color emission = material.GetColor("_EmissionColor");
                if (emission.maxColorComponent > 0.0001f || material.IsKeywordEnabled("_EMISSION"))
                    return true;
                if (material.HasProperty("_EmissionMap") && material.GetTexture("_EmissionMap") != null)
                    return true;
            }
            // Unlit LED/indicator and glow shaders do not use an emission
            // property; they must also go black while the section is unpowered.
            if (material.shader != null &&
                material.shader.name.IndexOf("Unlit", StringComparison.OrdinalIgnoreCase) >= 0)
            {
                return material.HasProperty("_BaseColor") || material.HasProperty("_Color");
            }
            return false;
        }

        private void ApplyOutageState()
        {
            // Pick up lights/renderers instantiated at runtime after scene load
            // (for example reader status LEDs and their point lights).
            CaptureDynamicObjects();

            for (int i = 0; i < _lightSnapshots.Count; i++)
            {
                LightSnapshot snapshot = _lightSnapshots[i];
                if (snapshot.light != null)
                    snapshot.light.enabled = false;
            }

            for (int i = 0; i < _rendererSnapshots.Count; i++)
            {
                RendererSnapshot snapshot = _rendererSnapshots[i];
                if (!snapshot.hasEmissive || snapshot.renderer == null)
                    continue;
                snapshot.renderer.sharedMaterials = snapshot.outageMaterials;
            }

            foreach (Material clone in _materialClones.Values)
            {
                if (clone == null)
                    continue;
                if (clone.HasProperty("_EmissionColor"))
                    clone.SetColor("_EmissionColor", Color.black);
                clone.DisableKeyword("_EMISSION");
                if (clone.HasProperty("_BaseColor"))
                    clone.SetColor("_BaseColor", Color.black);
                if (clone.HasProperty("_Color"))
                    clone.SetColor("_Color", Color.black);
            }

            if (dimAmbientDuringOutage)
            {
                RenderSettings.ambientMode = AmbientMode.Flat;
                RenderSettings.ambientLight = Color.black;
                RenderSettings.ambientSkyColor = Color.black;
                RenderSettings.ambientEquatorColor = Color.black;
                RenderSettings.ambientGroundColor = Color.black;
                RenderSettings.ambientIntensity = 0f;
            }

            _outageApplied = true;
        }

        private void RestoreSnapshotState()
        {
            for (int i = 0; i < _lightSnapshots.Count; i++)
            {
                LightSnapshot snapshot = _lightSnapshots[i];
                Light light = snapshot.light;
                if (light == null)
                    continue;
                light.type = snapshot.type;
                light.color = snapshot.color;
                light.intensity = snapshot.intensity;
                light.range = snapshot.range;
                light.spotAngle = snapshot.spotAngle;
                light.innerSpotAngle = snapshot.innerSpotAngle;
                light.shadows = snapshot.shadows;
                light.shadowStrength = snapshot.shadowStrength;
                light.shadowBias = snapshot.shadowBias;
                light.shadowNormalBias = snapshot.shadowNormalBias;
                light.shadowNearPlane = snapshot.shadowNearPlane;
                light.renderMode = snapshot.renderMode;
                light.cullingMask = snapshot.cullingMask;
                light.lightmapBakeType = snapshot.lightmapBakeType;
                light.bounceIntensity = snapshot.bounceIntensity;
                light.colorTemperature = snapshot.colorTemperature;
                light.useColorTemperature = snapshot.useColorTemperature;
                if (snapshot.type == LightType.Rectangle)
                    light.areaSize = snapshot.areaSize;
                light.enabled = snapshot.enabled;
            }

            for (int i = 0; i < _rendererSnapshots.Count; i++)
            {
                RendererSnapshot snapshot = _rendererSnapshots[i];
                if (!snapshot.hasEmissive || snapshot.renderer == null)
                    continue;
                snapshot.renderer.sharedMaterials = snapshot.originalMaterials;
            }

            RenderSettings.ambientMode = _ambientMode;
            RenderSettings.ambientSkyColor = _ambientSky;
            RenderSettings.ambientEquatorColor = _ambientEquator;
            RenderSettings.ambientGroundColor = _ambientGround;
            RenderSettings.ambientLight = _ambientLight;
            RenderSettings.ambientIntensity = _ambientIntensity;
            _outageApplied = false;
        }

        public void Configure(string id, string label, Transform root, SectionGeneratorController[] sectionGenerators,
            bool poweredAtStart, bool controlledShutdown, float controlledDelay)
        {
            sectionId = id;
            displayName = label;
            sectionRoot = root;
            generators = sectionGenerators;
            startsPowered = poweredAtStart;
            enableControlledShutdown = controlledShutdown;
            controlledShutdownDelay = Mathf.Max(0f, controlledDelay);
        }

        private void OnValidate()
        {
            controlledShutdownDelay = Mathf.Max(0f, controlledShutdownDelay);
        }
    }
}
