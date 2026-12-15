using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Bodycam.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bodycam.Player.Tests
{
    /// <summary>
    /// Functional PlayMode validation against the real scenes: verifies the power
    /// network wiring, total light/emissive outage and exact restoration, lab
    /// scheduler rules, spatial audio and the Watcher placement/NavMesh.
    /// </summary>
    public sealed class ScenePowerIntegrationPlayModeTests
    {
        private const string AdminScene = "Nivel0_Administracion";
        private const string LabsScene = "Nivel-1_Laboratorios";

        private sealed class LightState
        {
            public Light light;
            public bool enabled;
            public LightType type;
            public Color color;
            public float intensity;
            public float range;
            public float spotAngle;
            public float innerSpotAngle;
            public LightShadows shadows;
            public float shadowStrength;
            public float shadowBias;
            public float shadowNormalBias;
            public float shadowNearPlane;
            public LightRenderMode renderMode;
            public int cullingMask;
            public LightmapBakeType bakeType;
            public float bounceIntensity;
            public float colorTemperature;
            public bool useColorTemperature;

            public static LightState Capture(Light light)
            {
                return new LightState
                {
                    light = light,
                    enabled = light.enabled,
                    type = light.type,
                    color = light.color,
                    intensity = light.intensity,
                    range = light.range,
                    spotAngle = light.spotAngle,
                    innerSpotAngle = light.innerSpotAngle,
                    shadows = light.shadows,
                    shadowStrength = light.shadowStrength,
                    shadowBias = light.shadowBias,
                    shadowNormalBias = light.shadowNormalBias,
                    shadowNearPlane = light.shadowNearPlane,
                    renderMode = light.renderMode,
                    cullingMask = light.cullingMask,
                    bakeType = light.lightmapBakeType,
                    bounceIntensity = light.bounceIntensity,
                    colorTemperature = light.colorTemperature,
                    useColorTemperature = light.useColorTemperature
                };
            }

            public void AssertRestored()
            {
                Assert.IsNotNull(light);
                Assert.AreEqual(enabled, light.enabled, "enabled " + light.name);
                Assert.AreEqual(type, light.type, "type " + light.name);
                Assert.AreEqual(color, light.color, "color " + light.name);
                Assert.AreEqual(intensity, light.intensity, 0.0001f, "intensity " + light.name);
                Assert.AreEqual(range, light.range, 0.0001f, "range " + light.name);
                Assert.AreEqual(spotAngle, light.spotAngle, 0.0001f, "spotAngle " + light.name);
                Assert.AreEqual(innerSpotAngle, light.innerSpotAngle, 0.0001f, "innerSpotAngle " + light.name);
                Assert.AreEqual(shadows, light.shadows, "shadows " + light.name);
                Assert.AreEqual(shadowStrength, light.shadowStrength, 0.0001f, "shadowStrength " + light.name);
                Assert.AreEqual(shadowBias, light.shadowBias, 0.000001f, "shadowBias " + light.name);
                Assert.AreEqual(shadowNormalBias, light.shadowNormalBias, 0.000001f, "shadowNormalBias " + light.name);
                Assert.AreEqual(shadowNearPlane, light.shadowNearPlane, 0.0001f, "shadowNearPlane " + light.name);
                Assert.AreEqual(renderMode, light.renderMode, "renderMode " + light.name);
                Assert.AreEqual(cullingMask, light.cullingMask, "cullingMask " + light.name);
                Assert.AreEqual(bakeType, light.lightmapBakeType, "lightmapBakeType " + light.name);
                Assert.AreEqual(bounceIntensity, light.bounceIntensity, 0.0001f, "bounceIntensity " + light.name);
                Assert.AreEqual(colorTemperature, light.colorTemperature, 0.0001f, "colorTemperature " + light.name);
                Assert.AreEqual(useColorTemperature, light.useColorTemperature, "useColorTemperature " + light.name);
            }
        }

        private sealed class EmissiveRendererState
        {
            public Renderer renderer;
            public Material[] originalMaterials;
            public int[] emissiveIndices;
            public Color[] originalEmissiveColors;
            public bool[] originalEmissionKeywords;
        }

        private sealed class AmbientState
        {
            public AmbientMode mode;
            public Color sky;
            public Color equator;
            public Color ground;
            public Color light;
            public float intensity;

            public static AmbientState Capture()
            {
                return new AmbientState
                {
                    mode = RenderSettings.ambientMode,
                    sky = RenderSettings.ambientSkyColor,
                    equator = RenderSettings.ambientEquatorColor,
                    ground = RenderSettings.ambientGroundColor,
                    light = RenderSettings.ambientLight,
                    intensity = RenderSettings.ambientIntensity
                };
            }

            public void AssertRestored()
            {
                Assert.AreEqual(mode, RenderSettings.ambientMode);
                Assert.AreEqual(sky, RenderSettings.ambientSkyColor);
                Assert.AreEqual(equator, RenderSettings.ambientEquatorColor);
                Assert.AreEqual(ground, RenderSettings.ambientGroundColor);
                Assert.AreEqual(light, RenderSettings.ambientLight);
                Assert.AreEqual(intensity, RenderSettings.ambientIntensity, 0.00001f);
            }
        }

        private static object GetPrivate(object target, string fieldName)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing private field " + fieldName);
            return field.GetValue(target);
        }

        private static void SetPrivate(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing private field " + fieldName);
            field.SetValue(target, value);
        }

        [UnityTearDown]
        public IEnumerator TearDownScene()
        {
            Time.timeScale = 1f;
            Scene scene = SceneManager.GetActiveScene();
            if (scene.IsValid() && scene.isLoaded)
            {
                GameObject[] roots = scene.GetRootGameObjects();
                for (int i = 0; i < roots.Length; i++)
                {
                    if (roots[i] != null)
                        Object.Destroy(roots[i]);
                }
            }
            yield return null;
        }

        private static List<LightState> CaptureLights(Transform root)
        {
            Light[] lights = root.GetComponentsInChildren<Light>(true);
            var result = new List<LightState>(lights.Length);
            for (int i = 0; i < lights.Length; i++)
                result.Add(LightState.Capture(lights[i]));
            return result;
        }

        private static List<EmissiveRendererState> CaptureEmissiveRenderers(Transform root)
        {
            var result = new List<EmissiveRendererState>();
            Renderer[] renderers = root.GetComponentsInChildren<Renderer>(true);
            for (int r = 0; r < renderers.Length; r++)
            {
                Renderer renderer = renderers[r];
                if (renderer == null)
                    continue;
                Material[] shared = renderer.sharedMaterials;
                var indices = new List<int>();
                var colors = new List<Color>();
                var keywords = new List<bool>();
                for (int m = 0; m < shared.Length; m++)
                {
                    Material material = shared[m];
                    if (material == null || !material.HasProperty("_EmissionColor"))
                        continue;
                    Color emission = material.GetColor("_EmissionColor");
                    bool keyword = material.IsKeywordEnabled("_EMISSION");
                    bool hasEmissionMap = material.HasProperty("_EmissionMap") && material.GetTexture("_EmissionMap") != null;
                    if (emission.maxColorComponent > 0.0001f || keyword || hasEmissionMap)
                    {
                        indices.Add(m);
                        colors.Add(emission);
                        keywords.Add(keyword);
                    }
                }
                if (indices.Count == 0)
                    continue;
                result.Add(new EmissiveRendererState
                {
                    renderer = renderer,
                    originalMaterials = shared,
                    emissiveIndices = indices.ToArray(),
                    originalEmissiveColors = colors.ToArray(),
                    originalEmissionKeywords = keywords.ToArray()
                });
            }
            return result;
        }

        private static void AssertAllLightsOff(List<LightState> lights)
        {
            for (int i = 0; i < lights.Count; i++)
            {
                Assert.IsFalse(lights[i].light.enabled,
                    "Light must be disabled during outage: " + lights[i].light.name);
            }
        }

        private static void AssertEmissivesOff(Transform root, List<EmissiveRendererState> emissives)
        {
            // Original assets must not be mutated.
            for (int i = 0; i < emissives.Count; i++)
            {
                EmissiveRendererState state = emissives[i];
                for (int e = 0; e < state.emissiveIndices.Length; e++)
                {
                    Material original = state.originalMaterials[state.emissiveIndices[e]];
                    Assert.AreEqual(state.originalEmissiveColors[e], original.GetColor("_EmissionColor"),
                        "Original asset emission must stay untouched: " + original.name);
                    Assert.AreEqual(state.originalEmissionKeywords[e], original.IsKeywordEnabled("_EMISSION"),
                        "Original asset keyword must stay untouched: " + original.name);
                }

                Material[] current = state.renderer.sharedMaterials;
                for (int e = 0; e < state.emissiveIndices.Length; e++)
                {
                    int index = state.emissiveIndices[e];
                    Material material = current[index];
                    Assert.IsFalse(material.IsKeywordEnabled("_EMISSION"),
                        "Emissive keyword must be disabled during outage: " + state.renderer.name);
                    if (material.HasProperty("_EmissionColor"))
                        Assert.AreEqual(0f, material.GetColor("_EmissionColor").maxColorComponent, 0.0001f,
                            "Emission must be black during outage: " + state.renderer.name);
                }
            }

            // No extra emissive renderer in the section may stay lit.
            Renderer[] all = root.GetComponentsInChildren<Renderer>(true);
            for (int i = 0; i < all.Length; i++)
            {
                Material[] mats = all[i].sharedMaterials;
                for (int m = 0; m < mats.Length; m++)
                {
                    Material mat = mats[m];
                    if (mat == null || !mat.HasProperty("_EmissionColor"))
                        continue;
                    if (mat.IsKeywordEnabled("_EMISSION"))
                        Assert.Fail("Renderer stayed emissive during outage: " + all[i].name + " / " + mat.name);
                    if (mat.shader != null && mat.shader.name.ToLowerInvariant().Contains("unlit"))
                    {
                        if (mat.HasProperty("_BaseColor"))
                            Assert.AreEqual(0f, mat.GetColor("_BaseColor").maxColorComponent, 0.0001f,
                                "Unlit base color must be black during outage: " + all[i].name + " / " + mat.name);
                        if (mat.HasProperty("_Color"))
                            Assert.AreEqual(0f, mat.GetColor("_Color").maxColorComponent, 0.0001f,
                                "Unlit color must be black during outage: " + all[i].name + " / " + mat.name);
                    }
                }
            }
        }

        private static void AssertEmissivesRestored(List<EmissiveRendererState> emissives)
        {
            for (int i = 0; i < emissives.Count; i++)
            {
                EmissiveRendererState state = emissives[i];
                Material[] current = state.renderer.sharedMaterials;
                Assert.AreEqual(state.originalMaterials.Length, current.Length);
                for (int m = 0; m < current.Length; m++)
                {
                    Assert.AreSame(state.originalMaterials[m], current[m],
                        "Original material reference must be restored on " + state.renderer.name);
                }
            }
        }

        private static void AssertAmbientBlack()
        {
            Assert.AreEqual(AmbientMode.Flat, RenderSettings.ambientMode);
            Assert.AreEqual(Color.black, RenderSettings.ambientLight);
            Assert.AreEqual(0f, RenderSettings.ambientIntensity, 0.00001f);
        }

        [UnityTest]
        public IEnumerator AdministrationScene_PowerOutageAndExactRestore()
        {
            yield return SceneManager.LoadSceneAsync(AdminScene);
            yield return null;

            Transform root = GameObject.Find("Level0_SectorA_Administration").transform;
            SectionPowerController controller = Object.FindAnyObjectByType<SectionPowerController>();
            Assert.IsNotNull(controller, "Administration must have a section power controller.");
            Assert.AreEqual("Section0_Administracion", controller.SectionId);
            Assert.IsTrue(controller.IsPowered);
            Assert.GreaterOrEqual(controller.CapturedLightCount, 27,
                "All 27 authored Administration lights plus runtime indicators must be captured.");
            Assert.Greater(controller.CapturedEmissiveRendererCount, 50);
            Assert.AreEqual(true, GetPrivate(controller, "enableControlledShutdown"));
            Assert.AreEqual(90f, (float)GetPrivate(controller, "controlledShutdownDelay"), 0.01f);
            Assert.IsNull(Object.FindAnyObjectByType<LabGeneratorScheduler>(),
                "Administration must not own the laboratory scheduler.");

            SectionGeneratorController generator = Object.FindAnyObjectByType<SectionGeneratorController>();
            Assert.IsNotNull(generator);
            Assert.AreEqual("admin_generator", generator.GeneratorId);
            Assert.IsFalse(generator.ManagedByLabScheduler);
            Assert.IsTrue(generator.IsRunning, "Administration generator starts running.");
            Assert.GreaterOrEqual(generator.StartupDuration, 3f);
            Assert.LessOrEqual(generator.StartupDuration, 5f);

            AudioSource[] sources = generator.GetComponents<AudioSource>();
            Assert.AreEqual(1, sources.Length, "Generator must own exactly one spatial AudioSource.");
            AudioSource audio = sources[0];
            Assert.AreEqual(1f, audio.spatialBlend, 0.0001f);
            Assert.IsTrue(audio.loop);
            Assert.IsTrue(audio.isPlaying);
            Assert.IsNotNull(audio.clip);
            StringAssert.Contains("Generador on", audio.clip.name);

            List<LightState> lights = CaptureLights(root);
            Assert.GreaterOrEqual(lights.Count, 27);
            List<EmissiveRendererState> emissives = CaptureEmissiveRenderers(root);
            Assert.Greater(emissives.Count, 50);
            AmbientState ambient = AmbientState.Capture();

            int powerLost = 0, powerRestored = 0, generatorShutdown = 0, generatorRestarted = 0;
            System.Action<PowerSectionEvent> onLost = e => { if (e.SectionId == "Section0_Administracion") powerLost++; };
            System.Action<PowerSectionEvent> onRestored = e => { if (e.SectionId == "Section0_Administracion") powerRestored++; };
            System.Action<PowerSectionEvent> onShutdown = e => { if (e.GeneratorId == "admin_generator") generatorShutdown++; };
            System.Action<PowerSectionEvent> onRestarted = e => { if (e.GeneratorId == "admin_generator") generatorRestarted++; };
            GameplayEvents.OnPowerLost += onLost;
            GameplayEvents.OnPowerRestored += onRestored;
            GameplayEvents.OnGeneratorShutdown += onShutdown;
            GameplayEvents.OnGeneratorRestarted += onRestarted;
            try
            {
                Assert.IsTrue(generator.TriggerShutdown(GeneratorShutdownReason.ControlledEvent));
                Assert.IsFalse(controller.IsPowered);
                Assert.IsFalse(generator.IsOnline);
                Assert.AreEqual(GeneratorState.Off, generator.State);
                AssertAllLightsOff(lights);
                AssertEmissivesOff(root, emissives);
                AssertAmbientBlack();
                Assert.IsFalse(audio.loop);
                Assert.IsNull(audio.clip);
                Assert.AreEqual(1, powerLost, "OnPowerLost must fire once.");
                Assert.AreEqual(1, generatorShutdown, "OnGeneratorShutdown must fire once.");

                Assert.IsTrue(generator.Interact(null, InteractionType.Activate));
                Assert.AreEqual(GeneratorState.Starting, generator.State);
                SetPrivate(generator, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.IsTrue(generator.IsRunning);
                Assert.IsTrue(controller.IsPowered);
                Assert.AreEqual(GeneratorState.Running, generator.State);
                for (int i = 0; i < lights.Count; i++)
                    lights[i].AssertRestored();
                AssertEmissivesRestored(emissives);
                ambient.AssertRestored();
                Assert.IsTrue(audio.loop);
                Assert.IsTrue(audio.isPlaying);
                Assert.IsNotNull(audio.clip);
                Assert.AreEqual(1, powerRestored, "OnPowerRestored must fire once.");
                Assert.AreEqual(1, generatorRestarted, "OnGeneratorRestarted must fire once.");
            }
            finally
            {
                GameplayEvents.OnPowerLost -= onLost;
                GameplayEvents.OnPowerRestored -= onRestored;
                GameplayEvents.OnGeneratorShutdown -= onShutdown;
                GameplayEvents.OnGeneratorRestarted -= onRestarted;
            }
        }

        [UnityTest]
        public IEnumerator LaboratoriesScene_GeneratorRules_Lights_WatcherAndNavMesh()
        {
            yield return SceneManager.LoadSceneAsync(LabsScene);
            yield return null;
            yield return null;

            Transform root = GameObject.Find("LevelMinus1_SectorB_Laboratories").transform;
            SectionPowerController controller = Object.FindAnyObjectByType<SectionPowerController>();
            Assert.IsNotNull(controller);
            Assert.AreEqual("Section1_Laboratorios", controller.SectionId);
            Assert.IsTrue(controller.IsPowered);
            Assert.GreaterOrEqual(controller.CapturedLightCount, 37,
                "All 37 authored Laboratory lights plus runtime indicators must be captured.");
            Assert.Greater(controller.CapturedEmissiveRendererCount, 50);

            LabGeneratorScheduler scheduler = Object.FindAnyObjectByType<LabGeneratorScheduler>();
            Assert.IsNotNull(scheduler, "Laboratories must have the central generator scheduler.");
            SectionGeneratorController[] generators = Object.FindObjectsByType<SectionGeneratorController>(FindObjectsInactive.Exclude);
            Assert.AreEqual(3, generators.Length, "Laboratories must contain exactly three section generators.");
            Assert.AreEqual(3, scheduler.Generators.Length);
            Assert.AreEqual(60f, scheduler.MinDelay, 0.01f);
            Assert.AreEqual(180f, scheduler.MaxDelay, 0.01f);
            Assert.IsTrue(scheduler.HasScheduledShutdown);
            Assert.IsNull(scheduler.ActiveOutageGenerator);
            Assert.Greater(scheduler.SecondsUntilNextShutdown, 55f);
            Assert.LessOrEqual(scheduler.SecondsUntilNextShutdown, 180.01f);

            var ids = new HashSet<string>();
            for (int i = 0; i < generators.Length; i++)
            {
                SectionGeneratorController generator = generators[i];
                Assert.IsTrue(ids.Add(generator.GeneratorId), "Generator ids must be unique: " + generator.GeneratorId);
                Assert.IsTrue(generator.IsRunning, generator.GeneratorId + " starts running.");
                Assert.IsTrue(generator.ManagedByLabScheduler);
                Assert.GreaterOrEqual(generator.StartupDuration, 3f);
                Assert.LessOrEqual(generator.StartupDuration, 5f);
                AudioSource[] audioSources = generator.GetComponents<AudioSource>();
                Assert.AreEqual(1, audioSources.Length, "One spatial AudioSource per generator.");
                Assert.AreEqual(1f, audioSources[0].spatialBlend, 0.0001f);
                Assert.IsTrue(audioSources[0].loop);
                Assert.IsTrue(audioSources[0].isPlaying);
                Assert.IsNotNull(audioSources[0].clip);
            }

            RuntimeNavMeshBuilder navBuilder = Object.FindAnyObjectByType<RuntimeNavMeshBuilder>();
            Assert.IsNotNull(navBuilder, "Laboratories must build a runtime NavMesh.");
            Assert.IsTrue(navBuilder.Built, "Runtime NavMesh must be built on scene start.");

            GameObject watcherObject = GameObject.Find("Watcher_Entity01");
            Assert.IsNotNull(watcherObject, "The Watcher must be present in Section 1.");
            WatcherController watcher = watcherObject.GetComponent<WatcherController>();
            Assert.IsNotNull(watcher);
            Assert.IsNotNull((WatcherProfile)GetPrivate(watcher, "profile"));
            Assert.IsFalse((bool)GetPrivate(watcher, "activateOnStart"),
                "The Watcher must stay dormant until scene events activate it.");
            Assert.AreEqual(WatcherState.Dormant, watcher.CurrentState);
            Assert.IsNotNull(watcherObject.GetComponent<CapsuleCollider>());
            Assert.IsNotNull(watcherObject.GetComponent<Rigidbody>(), "Watcher must have physics body.");
            Assert.IsTrue(watcherObject.GetComponent<Rigidbody>().isKinematic);
            Animator animator = watcherObject.GetComponent<Animator>();
            Assert.IsNotNull(animator);
            Assert.IsNotNull(animator.runtimeAnimatorController);
            Assert.IsNotNull(watcherObject.GetComponent<WatcherAnimationController>());
            Renderer watcherRenderer = watcherObject.GetComponentInChildren<Renderer>(true);
            Assert.IsNotNull(watcherRenderer);
            Assert.IsNotNull(watcherRenderer.sharedMaterial);
            Assert.AreEqual("Mat_Watcher_Entity01", watcherRenderer.sharedMaterial.name);
            Assert.IsNotNull(watcherRenderer.sharedMaterial.GetTexture("_BaseMap"));
            Assert.IsNotNull(watcherRenderer.sharedMaterial.GetTexture("_BumpMap"));
            Assert.IsNotNull(watcherRenderer.sharedMaterial.GetTexture("_MetallicGlossMap"));
            NavMeshAgent agent = watcherObject.GetComponent<NavMeshAgent>();
            Assert.IsNotNull(agent);
            Assert.IsTrue(agent.enabled, "RuntimeNavMeshBuilder enables the Watcher agent.");
            Assert.IsTrue(agent.isOnNavMesh, "Watcher must be placed over the built NavMesh.");

            // The authored spawn point must be clear of props and on the floor.
            Physics.SyncTransforms();
            Vector3 spawn = watcherObject.transform.position;
            Assert.Less(Mathf.Abs(spawn.y), 0.15f, "Watcher must spawn on the laboratory floor.");
            NavMeshHit sampleHit;
            Assert.IsTrue(NavMesh.SamplePosition(spawn, out sampleHit, 0.25f, NavMesh.AllAreas),
                "Watcher spawn must sit on the built NavMesh.");
            Assert.Less(Mathf.Abs(sampleHit.position.y), 0.15f,
                "Watcher's NavMesh surface must be the laboratory floor, not a prop or ceiling.");
            Collider[] spawnOverlaps = Physics.OverlapCapsule(
                spawn + Vector3.up * 0.35f, spawn + Vector3.up * 0.95f, 0.3f,
                ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < spawnOverlaps.Length; i++)
            {
                Collider other = spawnOverlaps[i];
                if (other.name.StartsWith("Zone_"))
                    continue; // floor/wall architecture contact is expected
                Assert.IsTrue(other.transform == watcherObject.transform ||
                              other.transform.IsChildOf(watcherObject.transform),
                    "Watcher spawn overlaps prop/architecture: " + other.name);
            }

            List<LightState> lights = CaptureLights(root);
            Assert.GreaterOrEqual(lights.Count, 37);
            List<EmissiveRendererState> emissives = CaptureEmissiveRenderers(root);
            AmbientState ambient = AmbientState.Capture();

            Assert.IsTrue(scheduler.TriggerRandomShutdownNow(),
                "Scheduler must shut down one random online generator.");
            Assert.IsNotNull(scheduler.ActiveOutageGenerator);
            Assert.IsTrue(scheduler.IsWaitingForRestart);
            Assert.IsFalse(scheduler.HasScheduledShutdown);
            Assert.IsFalse(controller.IsPowered);
            AssertAllLightsOff(lights);
            AssertEmissivesOff(root, emissives);
            AssertAmbientBlack();

            int offCount = 0;
            SectionGeneratorController offGenerator = null;
            for (int i = 0; i < generators.Length; i++)
            {
                SectionGeneratorController generator = generators[i];
                if (generator.State == GeneratorState.Off)
                {
                    offCount++;
                    offGenerator = generator;
                }
                else
                {
                    Assert.AreEqual(GeneratorState.Running, generator.State);
                    // Interacting with a running generator does nothing.
                    Assert.IsFalse(generator.Interact(null, InteractionType.Activate));
                    Assert.AreEqual(GeneratorState.Running, generator.State);
                }
            }
            Assert.AreEqual(1, offCount, "Never two generators off at once.");
            Assert.AreSame(offGenerator, scheduler.ActiveOutageGenerator);
            AudioSource offAudio = offGenerator.GetComponent<AudioSource>();
            Assert.IsFalse(offAudio.loop);
            Assert.IsNull(offAudio.clip);
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i] == offGenerator)
                    continue;
                Assert.IsTrue(generators[i].GetComponent<AudioSource>().isPlaying,
                    "Still-running generators keep their spatial loop.");
            }

            // A second shutdown cannot happen until the active one is restored.
            Assert.IsFalse(scheduler.TriggerRandomShutdownNow());
            Assert.AreEqual(1, CountOff(generators));

            // Startup can be cancelled; outage and scheduler keep waiting.
            Assert.IsTrue(offGenerator.Interact(null, InteractionType.Activate));
            Assert.AreEqual(GeneratorState.Starting, offGenerator.State);
            Assert.IsTrue(offGenerator.Interact(null, InteractionType.Deactivate));
            Assert.AreEqual(GeneratorState.Off, offGenerator.State);
            Assert.IsFalse(controller.IsPowered);
            Assert.IsTrue(scheduler.IsWaitingForRestart);
            Assert.IsFalse(scheduler.HasScheduledShutdown);

            // Complete the 3-5 s startup: power restores exactly and a new random delay is scheduled.
            Assert.IsTrue(offGenerator.Interact(null, InteractionType.Activate));
            SetPrivate(offGenerator, "_startupEndsAt", Time.time - 0.01f);
            yield return null;
            Assert.AreEqual(GeneratorState.Running, offGenerator.State);
            Assert.IsTrue(controller.IsPowered);
            for (int i = 0; i < lights.Count; i++)
                lights[i].AssertRestored();
            AssertEmissivesRestored(emissives);
            ambient.AssertRestored();
            Assert.IsFalse(scheduler.IsWaitingForRestart);
            Assert.IsTrue(scheduler.HasScheduledShutdown);
            Assert.Greater(scheduler.SecondsUntilNextShutdown, 55f);
            Assert.LessOrEqual(scheduler.SecondsUntilNextShutdown, 180.01f);
        }

        private static int CountOff(SectionGeneratorController[] generators)
        {
            int count = 0;
            for (int i = 0; i < generators.Length; i++)
            {
                if (generators[i].State == GeneratorState.Off)
                    count++;
            }
            return count;
        }
    }
}
