using System.Collections;
using System.Collections.Generic;
using System.Reflection;
using Bodycam.Gameplay;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.TestTools;

namespace Bodycam.Player.Tests
{
    public sealed class SectionPowerPlayModeTests
    {
        private static void SetPrivate(object target, string fieldName, object value)
        {
            FieldInfo field = target.GetType().GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Missing field: " + fieldName);
            field.SetValue(target, value);
        }

        private static AudioClip MakeClip(string name, float seconds = 0.05f)
        {
            int samples = Mathf.Max(64, Mathf.CeilToInt(44100 * seconds));
            return AudioClip.Create(name, samples, 1, 44100, false);
        }

        private static SectionGeneratorController CreateGenerator(string name, string sectionId, bool startsOn,
            AudioClip loopClip = null, AudioClip offClip = null)
        {
            var go = new GameObject(name);
            if (Object.FindAnyObjectByType<AudioListener>() == null)
                go.AddComponent<AudioListener>();
            go.SetActive(false);
            var generator = go.AddComponent<SectionGeneratorController>();
            generator.Configure(name, sectionId, "Generador", startsOn, 3f, false, loopClip, offClip);
            go.SetActive(true);
            return generator;
        }

        private static SectionPowerController CreateSection(string name, string sectionId, Transform root,
            params SectionGeneratorController[] generators)
        {
            var go = new GameObject(name);
            go.transform.SetParent(root, false);
            var controller = go.AddComponent<SectionPowerController>();
            controller.Configure(sectionId, sectionId, root, generators, true, false, 0f);
            return controller;
        }

        [UnityTest]
        public IEnumerator Generator_StartsRunning_AndInteractionWhileRunningDoesNothing()
        {
            AudioClip loop = MakeClip("loop");
            AudioClip off = MakeClip("off");
            SectionGeneratorController generator = CreateGenerator("gen_on", "s0", true, loop, off);
            try
            {
                yield return null;
                Assert.AreEqual(GeneratorState.Running, generator.State);
                Assert.IsTrue(generator.IsOnline);
                Assert.IsTrue(generator.GetComponents<AudioSource>().Length == 1);
                AudioSource source = generator.GetComponent<AudioSource>();
                Assert.IsTrue(source.isPlaying, "Running loop should be playing.");
                Assert.IsTrue(source.loop);
                Assert.AreEqual(1f, source.spatialBlend);
                Assert.AreEqual(loop, source.clip);

                IReadOnlyList<InteractionAction> actions = generator.GetActions(null);
                Assert.IsNotEmpty(actions);
                Assert.IsFalse(actions[0].Enabled);
                Assert.IsFalse(generator.Interact(null, InteractionType.Activate));
                Assert.IsFalse(generator.Interact(null, InteractionType.Deactivate));
                Assert.AreEqual(GeneratorState.Running, generator.State);
                Assert.AreEqual(1, generator.GetComponents<AudioSource>().Length);
            }
            finally
            {
                Object.Destroy(generator.gameObject);
                Object.Destroy(loop);
                Object.Destroy(off);
            }
        }

        [UnityTest]
        public IEnumerator Generator_StartupCancelRestart_AndSpatialAudioStopsOnShutdown()
        {
            AudioClip loop = MakeClip("loop");
            AudioClip off = MakeClip("off");
            SectionGeneratorController generator = CreateGenerator("gen_off", "s0", false, loop, off);
            try
            {
                yield return null;
                Assert.AreEqual(GeneratorState.Off, generator.State);
                AudioSource source = generator.GetComponent<AudioSource>();

                Assert.IsTrue(generator.Interact(null, InteractionType.Activate));
                Assert.AreEqual(GeneratorState.Starting, generator.State);
                Assert.IsTrue(source.isPlaying);
                Assert.IsTrue(source.loop);

                // Interacting again during startup cancels it and returns to Off.
                Assert.IsTrue(generator.Interact(null, InteractionType.Deactivate));
                Assert.AreEqual(GeneratorState.Off, generator.State);
                Assert.IsFalse(source.loop);
                Assert.IsNull(source.clip);

                // Restart and complete the 3 s startup sequence immediately for the test.
                Assert.IsTrue(generator.Interact(null, InteractionType.Activate));
                SetPrivate(generator, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.AreEqual(GeneratorState.Running, generator.State);
                Assert.IsTrue(source.isPlaying);
                Assert.IsTrue(source.loop);
                Assert.AreEqual(loop, source.clip);

                // Shutdown stops the loop, plays the shutdown clip once and does not duplicate.
                Assert.IsTrue(generator.TriggerShutdown(GeneratorShutdownReason.ControlledEvent));
                Assert.AreEqual(GeneratorState.Off, generator.State);
                Assert.IsFalse(generator.IsOnline);
                Assert.IsFalse(source.loop);
                Assert.IsNull(source.clip);
                Assert.IsFalse(generator.TriggerShutdown(GeneratorShutdownReason.ControlledEvent));
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.IsFalse(source.isPlaying, "No generator sound should remain active after shutdown finishes.");
            }
            finally
            {
                Object.Destroy(generator.gameObject);
                Object.Destroy(loop);
                Object.Destroy(off);
            }
        }

        [UnityTest]
        public IEnumerator SectionPower_CutsAndRestoresLightsAndEmissivesExactly()
        {
            var root = new GameObject("SectionRoot");
            var lightGo = new GameObject("MainLight");
            lightGo.transform.SetParent(root.transform, false);
            Light mainLight = lightGo.AddComponent<Light>();
            mainLight.type = LightType.Spot;
            mainLight.color = new Color(0.3f, 0.6f, 0.9f, 1f);
            mainLight.intensity = 7.5f;
            mainLight.range = 9f;
            mainLight.spotAngle = 120f;
            mainLight.innerSpotAngle = 40f;
            mainLight.shadows = LightShadows.Hard;
            mainLight.shadowStrength = 0.7f;
            mainLight.enabled = true;

            var disabledLightGo = new GameObject("DisabledLight");
            disabledLightGo.transform.SetParent(root.transform, false);
            Light disabledLight = disabledLightGo.AddComponent<Light>();
            disabledLight.type = LightType.Point;
            disabledLight.color = Color.red;
            disabledLight.intensity = 2f;
            disabledLight.range = 4f;
            disabledLight.enabled = false;

            var rendererGo = new GameObject("EmissivePanel");
            rendererGo.transform.SetParent(root.transform, false);
            MeshRenderer renderer = rendererGo.AddComponent<MeshRenderer>();
            Shader shader = Shader.Find("Universal Render Pipeline/Lit");
            Material originalMaterial = new Material(shader);
            originalMaterial.SetColor("_EmissionColor", new Color(2f, 1f, 0.5f, 1f));
            originalMaterial.EnableKeyword("_EMISSION");
            renderer.sharedMaterial = originalMaterial;

            Color ambientSkyBefore = RenderSettings.ambientSkyColor;
            Color ambientEquatorBefore = RenderSettings.ambientEquatorColor;
            Color ambientGroundBefore = RenderSettings.ambientGroundColor;
            AmbientMode ambientModeBefore = RenderSettings.ambientMode;

            GameObject genGo = new GameObject("gen");
            genGo.transform.SetParent(root.transform, false);
            genGo.SetActive(false);
            var generator = genGo.AddComponent<SectionGeneratorController>();
            generator.Configure("gen", "section_test", "Generador", true, 3f, false, null, null);
            genGo.SetActive(true);

            var controllerGo = new GameObject("SectionController");
            controllerGo.transform.SetParent(root.transform, false);
            var controller = controllerGo.AddComponent<SectionPowerController>();
            controller.Configure("section_test", "Test", root.transform, new[] { generator }, true, false, 0f);
            controller.gameObject.SetActive(false); // Force Awake after Configure.
            controller.gameObject.SetActive(true);
            // AddComponent already called Awake before Configure; re-seat controller by recreating.
            Object.Destroy(controllerGo);

            var controllerGo2 = new GameObject("SectionController2");
            controllerGo2.transform.SetParent(root.transform, false);
            controllerGo2.SetActive(false);
            controllerGo2.AddComponent<SectionPowerController>();
            // Component exists inactive, so Awake has not run yet; configure then activate.
            var controller2 = controllerGo2.GetComponent<SectionPowerController>();
            controller2.Configure("section_test", "Test", root.transform, new[] { generator }, true, false, 0f);
            controllerGo2.SetActive(true);
            yield return null;

            try
            {
                Assert.IsTrue(controller2.IsPowered);
                Assert.AreEqual(2, controller2.CapturedLightCount);
                Assert.AreEqual(1, controller2.CapturedEmissiveRendererCount);
                Assert.IsTrue(mainLight.enabled);
                Assert.IsFalse(disabledLight.enabled);
                Assert.AreSame(originalMaterial, renderer.sharedMaterial);

                Assert.IsTrue(generator.TriggerShutdown(GeneratorShutdownReason.ControlledEvent));
                yield return null;
                Assert.IsFalse(controller2.IsPowered);
                Assert.IsFalse(mainLight.enabled);
                Assert.IsFalse(disabledLight.enabled);
                Assert.AreNotSame(originalMaterial, renderer.sharedMaterial);
                Material outageMaterial = renderer.sharedMaterial;
                Assert.AreEqual(Color.black, outageMaterial.GetColor("_EmissionColor"));
                Assert.IsFalse(outageMaterial.IsKeywordEnabled("_EMISSION"));

                Assert.IsTrue(generator.Interact(null, InteractionType.Activate));
                SetPrivate(generator, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.IsTrue(controller2.IsPowered);
                Assert.IsTrue(mainLight.enabled);
                Assert.AreEqual(LightType.Spot, mainLight.type);
                Assert.AreEqual(new Color(0.3f, 0.6f, 0.9f, 1f), mainLight.color);
                Assert.AreEqual(7.5f, mainLight.intensity, 0.0001f);
                Assert.AreEqual(9f, mainLight.range, 0.0001f);
                Assert.AreEqual(120f, mainLight.spotAngle, 0.0001f);
                Assert.AreEqual(40f, mainLight.innerSpotAngle, 0.0001f);
                Assert.AreEqual(LightShadows.Hard, mainLight.shadows);
                Assert.AreEqual(0.7f, mainLight.shadowStrength, 0.0001f);
                Assert.IsFalse(disabledLight.enabled);
                Assert.AreEqual(LightType.Point, disabledLight.type);
                Assert.AreEqual(Color.red, disabledLight.color);
                Assert.AreEqual(2f, disabledLight.intensity, 0.0001f);
                Assert.AreEqual(4f, disabledLight.range, 0.0001f);
                Assert.AreSame(originalMaterial, renderer.sharedMaterial);
                Assert.AreEqual(new Color(2f, 1f, 0.5f, 1f), originalMaterial.GetColor("_EmissionColor"));
                Assert.IsTrue(originalMaterial.IsKeywordEnabled("_EMISSION"));
                Assert.AreEqual(ambientModeBefore, RenderSettings.ambientMode);
                Assert.AreEqual(ambientSkyBefore, RenderSettings.ambientSkyColor);
                Assert.AreEqual(ambientEquatorBefore, RenderSettings.ambientEquatorColor);
                Assert.AreEqual(ambientGroundBefore, RenderSettings.ambientGroundColor);
            }
            finally
            {
                Object.Destroy(root);
                Object.Destroy(originalMaterial);
            }
        }

        [UnityTest]
        public IEnumerator LabScheduler_ShutsOnlyOneAtATime_AndReschedulesAfterRestart()
        {
            var root = new GameObject("LabRoot");
            SectionGeneratorController g1 = CreateGenerator("lab1", "section1", true);
            SectionGeneratorController g2 = CreateGenerator("lab2", "section1", true);
            SectionGeneratorController g3 = CreateGenerator("lab3", "section1", true);
            g1.transform.SetParent(root.transform, false);
            g2.transform.SetParent(root.transform, false);
            g3.transform.SetParent(root.transform, false);
            var schedulerGo = new GameObject("Scheduler");
            schedulerGo.transform.SetParent(root.transform, false);
            schedulerGo.SetActive(false);
            var scheduler = schedulerGo.AddComponent<LabGeneratorScheduler>();
            scheduler.Configure(new[] { g1, g2, g3 }, 0.08f, 0.12f, false, false);
            schedulerGo.SetActive(true);
            yield return null;

            try
            {
                Assert.IsTrue(scheduler.TriggerRandomShutdownNow());
                yield return null;
                int offCount = 0;
                SectionGeneratorController offGenerator = null;
                foreach (SectionGeneratorController g in new[] { g1, g2, g3 })
                {
                    if (g.State == GeneratorState.Off) { offCount++; offGenerator = g; }
                    else Assert.AreEqual(GeneratorState.Running, g.State);
                }
                Assert.AreEqual(1, offCount);
                Assert.IsNotNull(offGenerator);
                Assert.AreSame(offGenerator, scheduler.ActiveOutageGenerator);
                Assert.IsTrue(scheduler.IsWaitingForRestart);
                Assert.IsFalse(scheduler.HasScheduledShutdown);

                // Never shuts a second generator while one is off.
                Assert.IsFalse(scheduler.TriggerRandomShutdownNow());
                Assert.AreEqual(1, CountOff(g1, g2, g3));

                // Interacting with any running generator is a no-op.
                foreach (SectionGeneratorController g in new[] { g1, g2, g3 })
                {
                    if (g == offGenerator) continue;
                    Assert.IsFalse(g.Interact(null, InteractionType.Activate));
                    Assert.AreEqual(GeneratorState.Running, g.State);
                }

                // Cancel the startup: stays off and scheduler keeps waiting.
                Assert.IsTrue(offGenerator.Interact(null, InteractionType.Activate));
                Assert.AreEqual(GeneratorState.Starting, offGenerator.State);
                Assert.IsTrue(offGenerator.Interact(null, InteractionType.Deactivate));
                Assert.AreEqual(GeneratorState.Off, offGenerator.State);
                Assert.IsTrue(scheduler.IsWaitingForRestart);
                Assert.IsFalse(scheduler.HasScheduledShutdown);

                // Complete restart: generator online and next random shutdown scheduled.
                Assert.IsTrue(offGenerator.Interact(null, InteractionType.Activate));
                SetPrivate(offGenerator, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.AreEqual(GeneratorState.Running, offGenerator.State);
                Assert.IsFalse(scheduler.IsWaitingForRestart);
                Assert.IsTrue(scheduler.HasScheduledShutdown);
                Assert.Greater(scheduler.NextShutdownTime, Time.time);
                Assert.LessOrEqual(scheduler.SecondsUntilNextShutdown, 0.15f);

                // The scheduler fires automatically after its configured delay.
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.AreEqual(1, CountOff(g1, g2, g3));
                Assert.IsTrue(scheduler.IsWaitingForRestart);
            }
            finally
            {
                Object.Destroy(root);
            }
        }

        private static int CountOff(params SectionGeneratorController[] generators)
        {
            int count = 0;
            foreach (SectionGeneratorController g in generators)
                if (g.State == GeneratorState.Off) count++;
            return count;
        }

        [UnityTest]
        public IEnumerator Sections_AreIndependent_AndPublishEvents()
        {
            var adminRoot = new GameObject("AdminRoot");
            var adminLightGo = new GameObject("AdminLight");
            adminLightGo.transform.SetParent(adminRoot.transform, false);
            Light adminLight = adminLightGo.AddComponent<Light>();
            adminLight.intensity = 5f;
            adminLight.enabled = true;

            var labRoot = new GameObject("LabRoot");
            var labLightGo = new GameObject("LabLight");
            labLightGo.transform.SetParent(labRoot.transform, false);
            Light labLight = labLightGo.AddComponent<Light>();
            labLight.intensity = 6f;
            labLight.enabled = true;

            GameObject adminGenGo = new GameObject("AdminGen");
            adminGenGo.transform.SetParent(adminRoot.transform, false);
            adminGenGo.SetActive(false);
            var adminGen = adminGenGo.AddComponent<SectionGeneratorController>();
            adminGen.Configure("admin_gen", "section0", "Admin", true, 3f, false, null, null);
            adminGenGo.SetActive(true);

            GameObject labGenGo = new GameObject("LabGen");
            labGenGo.transform.SetParent(labRoot.transform, false);
            labGenGo.SetActive(false);
            var labGen = labGenGo.AddComponent<SectionGeneratorController>();
            labGen.Configure("lab_gen", "section1", "Lab", true, 3f, false, null, null);
            labGenGo.SetActive(true);

            GameObject adminCtrlGo = new GameObject("AdminCtrl");
            adminCtrlGo.transform.SetParent(adminRoot.transform, false);
            adminCtrlGo.SetActive(false);
            var adminCtrl = adminCtrlGo.AddComponent<SectionPowerController>();
            adminCtrl.Configure("section0", "Administración", adminRoot.transform, new[] { adminGen }, true, false, 0f);
            adminCtrlGo.SetActive(true);

            GameObject labCtrlGo = new GameObject("LabCtrl");
            labCtrlGo.transform.SetParent(labRoot.transform, false);
            labCtrlGo.SetActive(false);
            var labCtrl = labCtrlGo.AddComponent<SectionPowerController>();
            labCtrl.Configure("section1", "Laboratorios", labRoot.transform, new[] { labGen }, true, false, 0f);
            labCtrlGo.SetActive(true);
            yield return null;

            int powerLost = 0, powerRestored = 0, genShutdown = 0, genRestarted = 0;
            var lostSections = new List<string>();
            System.Action<PowerSectionEvent> onLost = e => { powerLost++; lostSections.Add(e.SectionId); };
            System.Action<PowerSectionEvent> onRestored = e => powerRestored++;
            System.Action<PowerSectionEvent> onGenShutdown = e => genShutdown++;
            System.Action<PowerSectionEvent> onGenRestarted = e => genRestarted++;
            GameplayEvents.OnPowerLost += onLost;
            GameplayEvents.OnPowerRestored += onRestored;
            GameplayEvents.OnGeneratorShutdown += onGenShutdown;
            GameplayEvents.OnGeneratorRestarted += onGenRestarted;

            try
            {
                Assert.IsTrue(adminCtrl.IsPowered);
                Assert.IsTrue(labCtrl.IsPowered);
                Assert.IsTrue(adminLight.enabled);
                Assert.IsTrue(labLight.enabled);

                Assert.IsTrue(adminGen.TriggerShutdown(GeneratorShutdownReason.ControlledEvent));
                yield return null;
                Assert.IsFalse(adminCtrl.IsPowered);
                Assert.IsFalse(adminLight.enabled);
                Assert.IsTrue(labCtrl.IsPowered, "Admin outage must not affect Labs.");
                Assert.IsTrue(labLight.enabled);
                Assert.AreEqual(1, powerLost);
                Assert.AreEqual("section0", lostSections[0]);
                Assert.AreEqual(1, genShutdown);
                Assert.AreEqual(0, powerRestored);

                Assert.IsTrue(labGen.TriggerShutdown(GeneratorShutdownReason.RandomSchedule));
                yield return null;
                Assert.IsFalse(labCtrl.IsPowered);
                Assert.IsFalse(labLight.enabled);
                Assert.AreEqual(2, powerLost);
                Assert.AreEqual(2, genShutdown);

                Assert.IsTrue(adminGen.Interact(null, InteractionType.Activate));
                SetPrivate(adminGen, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.IsTrue(adminCtrl.IsPowered);
                Assert.IsTrue(adminLight.enabled);
                Assert.IsFalse(labCtrl.IsPowered, "Restoring Admin must not restore Labs.");
                Assert.IsFalse(labLight.enabled);
                Assert.AreEqual(1, powerRestored);
                Assert.AreEqual(1, genRestarted);

                Assert.IsTrue(labGen.Interact(null, InteractionType.Activate));
                SetPrivate(labGen, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.IsTrue(labCtrl.IsPowered);
                Assert.IsTrue(labLight.enabled);
                Assert.AreEqual(2, powerRestored);
                Assert.AreEqual(2, genRestarted);
            }
            finally
            {
                GameplayEvents.OnPowerLost -= onLost;
                GameplayEvents.OnPowerRestored -= onRestored;
                GameplayEvents.OnGeneratorShutdown -= onGenShutdown;
                GameplayEvents.OnGeneratorRestarted -= onGenRestarted;
                Object.Destroy(adminRoot);
                Object.Destroy(labRoot);
            }
        }

        [UnityTest]
        public IEnumerator AdminControlledShutdown_FiresAtConfiguredTime_AndNotAgainAfterRestart()
        {
            var root = new GameObject("AdminRoot");
            var lightGo = new GameObject("AdminLight");
            lightGo.transform.SetParent(root.transform, false);
            Light light = lightGo.AddComponent<Light>();
            light.enabled = true;
            light.intensity = 3f;

            GameObject genGo = new GameObject("AdminGen");
            genGo.transform.SetParent(root.transform, false);
            genGo.SetActive(false);
            var gen = genGo.AddComponent<SectionGeneratorController>();
            gen.Configure("admin_gen", "section0", "Admin", true, 3f, false, null, null);
            genGo.SetActive(true);

            var ctrlGo = new GameObject("AdminCtrl");
            ctrlGo.transform.SetParent(root.transform, false);
            ctrlGo.SetActive(false);
            var ctrl = ctrlGo.AddComponent<SectionPowerController>();
            ctrl.Configure("section0", "Administración", root.transform, new[] { gen }, true, true, 0.08f);
            ctrlGo.SetActive(true);
            yield return null;

            try
            {
                Assert.IsTrue(gen.IsRunning);
                yield return new WaitForSecondsRealtime(0.25f);
                Assert.IsFalse(gen.IsRunning);
                Assert.IsFalse(ctrl.IsPowered);
                Assert.IsFalse(light.enabled);

                Assert.IsTrue(gen.Interact(null, InteractionType.Activate));
                SetPrivate(gen, "_startupEndsAt", Time.time - 0.01f);
                yield return null;
                Assert.IsTrue(ctrl.IsPowered);
                Assert.IsTrue(light.enabled);
                yield return new WaitForSecondsRealtime(0.2f);
                Assert.IsTrue(gen.IsRunning, "Controlled shutdown fires once, not repeatedly after restart.");
                Assert.IsTrue(light.enabled);
            }
            finally
            {
                Object.Destroy(root);
            }
        }
    }
}
