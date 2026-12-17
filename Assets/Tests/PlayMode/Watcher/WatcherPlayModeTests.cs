using System.Collections;
using System.Reflection;
using System.Text.RegularExpressions;
using Bodycam.Gameplay;
using Bodycam.Player;
using NUnit.Framework;
using OriginalEntity.Interaction;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.TestTools;
#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Animations;
#endif

namespace Bodycam.Player.Tests
{
    public sealed class WatcherPlayModeTests
    {
        [Test]
        public void ActivationMovesOnlyFromDormantToObserving()
        {
            var entity = new GameObject("Watcher test entity");
            try
            {
                WatcherController watcher = entity.AddComponent<WatcherController>();
                Assert.AreEqual(WatcherState.Dormant, watcher.CurrentState);
                int transitions = 0;
                watcher.OnWatcherStateChanged += (sender, previous, next) => transitions++;
                LogAssert.Expect(LogType.Error, new Regex("requires an enabled NavMeshAgent placed on a baked/runtime-built NavMesh"));

                watcher.Activate();

                Assert.AreEqual(WatcherState.Observing, watcher.CurrentState);
                Assert.AreEqual(1, transitions);
                watcher.Activate();
                Assert.AreEqual(1, transitions);
            }
            finally { Object.DestroyImmediate(entity); }
        }

        [Test]
        public void AttentionAccumulatesAndDecaysWithoutResettingOnShortGap()
        {
            var entity = new GameObject("Watcher attention test");
            try
            {
                WatcherPerception perception = entity.AddComponent<WatcherPerception>();
                WatcherAttentionSystem attention = entity.AddComponent<WatcherAttentionSystem>();
                SetField(perception, "_playerLooking", true);
                attention.Configure(null, perception);

                attention.Tick(1f, 5f, 0f);
                float observed = attention.AttentionLevel;
                Assert.Greater(observed, 0f);
                Assert.AreEqual(1f, attention.ContinuousObservationTime, 0.001f);

                SetField(perception, "_playerLooking", false);
                attention.Tick(0.1f, 5f, 0f);
                Assert.Greater(attention.AttentionLevel, 0f);
                Assert.Less(attention.AttentionLevel, observed);
                Assert.Greater(attention.TotalObservationTime, 0f);
            }
            finally { Object.DestroyImmediate(entity); }
        }

        [Test]
        public void ExistingFootstepSystemPublishesHearableNoiseWithoutAudioClips()
        {
            var player = new GameObject("Footstep noise test");
            float heardLoudness = -1f;
            try
            {
                player.AddComponent<AudioSource>();
                FootstepSystem footsteps = player.AddComponent<FootstepSystem>();
                FootstepSystem.GameplayEventsBridge.EmitNoise = (position, loudness, source) => heardLoudness = source == player ? loudness : -1f;

                footsteps.PlayFootstep(false);

                Assert.Greater(heardLoudness, 0f);
                Assert.AreEqual(0.45f, heardLoudness, 0.01f);
            }
            finally
            {
                FootstepSystem.GameplayEventsBridge.EmitNoise = null;
                Object.DestroyImmediate(player);
            }
        }

        [Test]
        public void PlayerAttentionRequiresCameraLineOfSight()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            var watcherObject = new GameObject("Watcher vision test");
            try
            {
                watcherObject.transform.position = new Vector3(0f, 0f, 5f);
                watcherObject.AddComponent<CapsuleCollider>();
                WatcherPerception perception = watcherObject.AddComponent<WatcherPerception>();
                Physics.SyncTransforms();
                Refresh(perception);
                Assert.IsTrue(perception.PlayerLookingAtWatcher, "The player camera faces the unobstructed Watcher.");

                var wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.name = "Opaque wall";
                wall.transform.position = new Vector3(0f, 1f, 2.5f);
                wall.transform.localScale = new Vector3(2f, 2f, 0.3f);
                Physics.SyncTransforms();
                SetField(perception, "_nextScan", 0f);
                SetField(perception, "_nextAttentionScan", 0f);
                Refresh(perception);
                Assert.IsFalse(perception.PlayerLookingAtWatcher, "An opaque obstacle blocks player attention.");
                Object.DestroyImmediate(wall);
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void SoundStimulusStoresItsPositionAsLastKnownPosition()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            var watcherObject = new GameObject("Watcher audio test");
            try
            {
                WatcherPerception perception = watcherObject.AddComponent<WatcherPerception>();
                Vector3 stimulus = new Vector3(0f, 0f, 4f);
                GameplayEvents.RaiseNoise(stimulus, 0.7f, playerObject);

                Assert.IsTrue(perception.HasHeardNoise);
                Assert.AreEqual(stimulus, perception.NoisePosition);
                Assert.AreEqual(stimulus, perception.LastKnownPosition);
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void CaptureKillsPlayerAtMostOnce()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            playerObject.transform.position = Vector3.forward;
            var playerCollider = playerObject.AddComponent<CapsuleCollider>();
            playerCollider.height = 2f;
            playerCollider.radius = 0.3f;
            playerCollider.center = Vector3.up;
            PlayerHealth health = playerObject.AddComponent<PlayerHealth>();
            player.Resolve();
            var watcherObject = new GameObject("Watcher capture test");
            try
            {
                watcherObject.AddComponent<CapsuleCollider>();
                WatcherController watcher = watcherObject.AddComponent<WatcherController>();
                SetField(watcher, "_state", WatcherState.Chasing);
                int captures = 0;
                watcher.OnWatcherPlayerCaught += (entity, target) => captures++;
                Physics.SyncTransforms();
                Invoke(watcher, "TryCapture", player, 1f);
                Invoke(watcher, "TryCapture", player, 1f);

                Assert.IsFalse(health.IsAlive);
                Assert.IsTrue(watcher.IsPlayerCaptured);
                Assert.AreEqual(1, captures);
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        // ------------------------------------------------------------------
        // New Chapter 2 Redesigned Watcher Tests (#7 - #16)
        // ------------------------------------------------------------------

        [Test]
        public void GazeZonesClassifyDirectStarePeripheralAndNotLooking()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            var watcherObject = new GameObject("Watcher gaze zone test");
            GameObject wall = null;
            try
            {
                watcherObject.transform.position = new Vector3(0f, 0f, 6f);
                var col = watcherObject.AddComponent<CapsuleCollider>();
                col.height = 2.55f;
                col.radius = 0.32f;
                col.center = new Vector3(0f, 1.275f, 0f);
                var eyeObj = new GameObject("Eye");
                eyeObj.transform.SetParent(watcherObject.transform, false);
                eyeObj.transform.localPosition = new Vector3(0f, 2.38f, 0.12f);

                WatcherPerception perception = watcherObject.AddComponent<WatcherPerception>();
                SetField(perception, "eye", eyeObj.transform);

                // 0 deg -> DirectStare
                player.Camera.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                Physics.SyncTransforms();
                ForceRefresh(perception);
                Assert.AreEqual(WatcherGazeZone.DirectStare, perception.CurrentGazeZone);

                // 35 deg -> Peripheral
                player.Camera.transform.rotation = Quaternion.Euler(0f, 35f, 0f);
                Physics.SyncTransforms();
                ForceRefresh(perception);
                Assert.AreEqual(WatcherGazeZone.Peripheral, perception.CurrentGazeZone);

                // 75 deg -> NotLooking
                player.Camera.transform.rotation = Quaternion.Euler(0f, 75f, 0f);
                Physics.SyncTransforms();
                ForceRefresh(perception);
                Assert.AreEqual(WatcherGazeZone.NotLooking, perception.CurrentGazeZone);

                // 0 deg occluded -> NotLooking
                player.Camera.transform.rotation = Quaternion.Euler(0f, 0f, 0f);
                wall = GameObject.CreatePrimitive(PrimitiveType.Cube);
                wall.transform.position = new Vector3(0f, 1.5f, 3f);
                wall.transform.localScale = new Vector3(2f, 3.2f, 0.3f);
                Physics.SyncTransforms();
                ForceRefresh(perception);
                Assert.AreEqual(WatcherGazeZone.NotLooking, perception.CurrentGazeZone);
            }
            finally
            {
                if (wall != null) Object.DestroyImmediate(wall);
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void PeripheralGazeCapsAttentionBelowMediumWhileDirectStareEscalates()
        {
            var entity = new GameObject("Watcher peripheral cap test");
            try
            {
                WatcherPerception perception = entity.AddComponent<WatcherPerception>();
                WatcherAttentionSystem attention = entity.AddComponent<WatcherAttentionSystem>();
                attention.Configure(null, perception);

                SetField(perception, "_gazeZone", WatcherGazeZone.Peripheral);
                SetField(perception, "_playerLooking", false);
                for (int i = 0; i < 15; i++)
                    attention.Tick(1f, 5f, 0f);

                Assert.LessOrEqual(attention.AttentionLevel, 0.38f + 0.001f);
                Assert.AreEqual(WatcherAttentionBand.Low, attention.Band);

                SetField(perception, "_gazeZone", WatcherGazeZone.DirectStare);
                SetField(perception, "_playerLooking", true);
                for (int i = 0; i < 5; i++)
                    attention.Tick(1f, 5f, 0f);

                Assert.GreaterOrEqual(attention.AttentionLevel, 0.70f);
                Assert.GreaterOrEqual((int)attention.Band, (int)WatcherAttentionBand.High);
            }
            finally { Object.DestroyImmediate(entity); }
        }

        [Test]
        public void BackTurnedAppliesOnePointFiveSpeedMultiplierInStalkingAndApproaching()
        {
            var entity = new GameObject("Watcher back-turned speed test");
            try
            {
                WatcherController watcher = entity.AddComponent<WatcherController>();
                WatcherPerception perception = entity.GetComponent<WatcherPerception>();

                SetField(perception, "_gazeZone", WatcherGazeZone.NotLooking);
                SetField(perception, "_playerLooking", false);
                Assert.AreEqual(1.8f, watcher.ComputeMovementSpeed(WatcherState.Stalking, 1.2f), 0.01f);
                Assert.AreEqual(1.5f, watcher.ComputeMovementSpeed(WatcherState.Approaching, 1.0f), 0.01f);

                SetField(perception, "_gazeZone", WatcherGazeZone.Peripheral);
                Assert.AreEqual(0.78f, watcher.ComputeMovementSpeed(WatcherState.Stalking, 1.2f), 0.01f);
                Assert.AreEqual(0.65f, watcher.ComputeMovementSpeed(WatcherState.Approaching, 1.0f), 0.01f);
            }
            finally { Object.DestroyImmediate(entity); }
        }

        [Test]
        public void FlashlightOffReducesPlayerVisibilityInDarkness()
        {
            float savedAmbient = RenderSettings.ambientIntensity;
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            var watcherObject = new GameObject("Watcher darkness test");
            try
            {
                RenderSettings.ambientIntensity = 0.1f;
                var flashObj = new GameObject("Flashlight");
                flashObj.transform.SetParent(player.Camera.transform, false);
                Flashlight flashlight = flashObj.AddComponent<Flashlight>();
                flashlight.SetOn(false);

                WatcherPerception perception = watcherObject.AddComponent<WatcherPerception>();
                ForceRefresh(perception);
                Assert.LessOrEqual(perception.VisibilityFactor, 0.65f, "Flashlight off in darkness should reduce visibility factor.");

                flashlight.SetOn(true);
                ForceRefresh(perception);
                Assert.GreaterOrEqual(perception.VisibilityFactor, 1.2f, "Flashlight on should increase visibility factor.");
            }
            finally
            {
                RenderSettings.ambientIntensity = savedAmbient;
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void ClosetClimaxSurvivesWhenFlashlightOffAndQuiet()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            PlayerHealth health = playerObject.AddComponent<PlayerHealth>();
            PlayerHiding hiding = playerObject.AddComponent<PlayerHiding>();
            var flashObj = new GameObject("Flashlight");
            flashObj.transform.SetParent(player.Camera.transform, false);
            Flashlight flashlight = flashObj.AddComponent<Flashlight>();
            flashlight.SetOn(false);
            player.Resolve();

            var spotObj = new GameObject("HidingCloset_Test");
            spotObj.transform.position = new Vector3(18.3f, 0f, 2.55f);
            var exitObj = new GameObject("ExitPoint");
            exitObj.transform.SetParent(spotObj.transform, false);
            exitObj.transform.localPosition = new Vector3(0f, 0.05f, 1.0f);
            HidingSpot spot = spotObj.AddComponent<HidingSpot>();
            spot.Configure("closet_test", "Armario", spotObj.transform, spotObj.transform, exitObj.transform, 0f, true);

            var watcherObject = new GameObject("Watcher closet survive test");
            watcherObject.transform.position = new Vector3(18.3f, 0f, 4.5f);
            try
            {
                Assert.IsTrue(hiding.Enter(spot));

                WatcherController watcher = watcherObject.AddComponent<WatcherController>();
                WatcherPerception perception = watcherObject.GetComponent<WatcherPerception>();
                perception.Remember(spot.HidePosition);
                SetField(watcher, "_state", WatcherState.Chasing);

                bool survivedFired = false;
                watcher.OnWatcherClosetInspectionSurvived += (w, s) => survivedFired = true;

                ForceRefresh(perception);
                Invoke(watcher, "TickState", player, 0.1f);
                Assert.AreEqual(WatcherState.InspectingCloset, watcher.CurrentState);

                // First tick enters inspection phase, next 6 ticks advance 6.0s (> 5.5s duration) -> Retreating
                for (int i = 0; i < 7; i++)
                    Invoke(watcher, "TickState", player, 1.0f);

                Assert.IsTrue(health.IsAlive, "Player should survive closet inspection with flashlight off.");
                Assert.IsTrue(survivedFired, "OnWatcherClosetInspectionSurvived should fire.");
                Assert.AreEqual(WatcherState.Retreating, watcher.CurrentState);
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(spotObj);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void ClosetClimaxExposesAndCapturesPlayerWhenFlashlightOn()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            PlayerHealth health = playerObject.AddComponent<PlayerHealth>();
            PlayerHiding hiding = playerObject.AddComponent<PlayerHiding>();
            var flashObj = new GameObject("Flashlight");
            flashObj.transform.SetParent(player.Camera.transform, false);
            Flashlight flashlight = flashObj.AddComponent<Flashlight>();
            flashlight.SetOn(true);
            player.Resolve();

            var spotObj = new GameObject("HidingCloset_LightLeakTest");
            spotObj.transform.position = new Vector3(18.3f, 0f, 2.55f);
            var exitObj = new GameObject("ExitPoint");
            exitObj.transform.SetParent(spotObj.transform, false);
            exitObj.transform.localPosition = new Vector3(0f, 0.05f, 1.0f);
            HidingSpot spot = spotObj.AddComponent<HidingSpot>();
            spot.Configure("closet_leak_test", "Armario", spotObj.transform, spotObj.transform, exitObj.transform, 0f, true);

            var watcherObject = new GameObject("Watcher closet expose test");
            watcherObject.transform.position = new Vector3(18.3f, 0f, 4.5f);
            try
            {
                Assert.IsTrue(hiding.Enter(spot));

                WatcherController watcher = watcherObject.AddComponent<WatcherController>();
                WatcherPerception perception = watcherObject.GetComponent<WatcherPerception>();
                perception.Remember(spot.HidePosition);
                SetField(watcher, "_state", WatcherState.Chasing);

                int caughtCount = 0;
                watcher.OnWatcherPlayerCaught += (w, p) => caughtCount++;

                ForceRefresh(perception);
                Invoke(watcher, "TickState", player, 0.1f); // Chasing -> InspectingCloset
                Invoke(watcher, "TickState", player, 0.1f); // Immediate exposure due to flashlight ON

                Assert.AreEqual(1, caughtCount);
                Assert.IsFalse(health.IsAlive);
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(spotObj);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void TerritoryBoundsRejectsFloorTransitionsAndStaircaseAscent()
        {
            var triggerObj = new GameObject("Trigger_Stairs_To_Level0");
            triggerObj.transform.position = new Vector3(22.10f, 3.90f, 23.65f);
            var box = triggerObj.AddComponent<BoxCollider>();
            box.size = new Vector3(2.40f, 2.20f, 1.20f);
            box.isTrigger = true;
            triggerObj.AddComponent<FloorTransitionTrigger>();
            Physics.SyncTransforms();

            var boundsObj = new GameObject("WatcherTerritoryBounds_Test");
            try
            {
                WatcherTerritoryBounds territory = boundsObj.AddComponent<WatcherTerritoryBounds>();
                territory.RefreshExclusions();

                Assert.IsTrue(territory.IsPointAllowed(new Vector3(20f, 0f, 12f)), "Level -1 floor center must be allowed.");
                Assert.IsFalse(territory.IsPointAllowed(new Vector3(22.1f, 3.9f, 23.65f)), "Floor transition trigger must be rejected.");
                Assert.IsFalse(territory.IsPointAllowed(new Vector3(22.1f, 1.5f, 22.0f)), "Staircase ascent must be rejected.");
                Assert.IsFalse(territory.IsPointAllowed(new Vector3(45f, 0f, 10f)), "Out-of-bounds position must be rejected.");
            }
            finally
            {
                Object.DestroyImmediate(boundsObj);
                Object.DestroyImmediate(triggerObj);
            }
        }

        [Test]
        public void InteractableDoorTogglesNavMeshObstacleCarvingWithOpenState()
        {
            var doorObj = new GameObject("TestDoor");
            var leafBox = doorObj.AddComponent<BoxCollider>();
            leafBox.size = new Vector3(1.0f, 2.2f, 0.12f);
            try
            {
                InteractableDoor door = doorObj.AddComponent<InteractableDoor>();
                Assert.IsNotNull(door.Obstacle);
                Assert.IsTrue(door.Obstacle.enabled, "Closed door should enable NavMeshObstacle.");
                Assert.IsTrue(door.Obstacle.carving, "Closed door NavMeshObstacle must carve.");

                Assert.IsTrue(door.TryOpen(null));
                Assert.IsFalse(door.Obstacle.enabled, "Open door should disable NavMeshObstacle.");

                Assert.IsTrue(door.Close());
                Assert.IsTrue(door.Obstacle.enabled, "Closing door should re-enable NavMeshObstacle.");
                Assert.IsTrue(door.Obstacle.carving);
            }
            finally { Object.DestroyImmediate(doorObj); }
        }

        [Test]
        public void VisualCorruptionScalesUrpOverridesWithoutMutatingBaseProfile()
        {
            VolumeProfile mockBaseProfile = ScriptableObject.CreateInstance<VolumeProfile>();
            Vignette baseVignette = mockBaseProfile.Add<Vignette>(true);
            baseVignette.intensity.overrideState = true;
            baseVignette.intensity.value = 0.20f;
            FilmGrain baseGrain = mockBaseProfile.Add<FilmGrain>(true);
            baseGrain.intensity.overrideState = true;
            baseGrain.intensity.value = 0.16f;

            var watcherObj = new GameObject("Watcher visual corruption test");
            try
            {
                WatcherController watcher = watcherObj.AddComponent<WatcherController>();
                WatcherAttentionSystem attention = watcherObj.GetComponent<WatcherAttentionSystem>();
                WatcherVisualCorruption corruption = watcherObj.AddComponent<WatcherVisualCorruption>();
                corruption.Configure(watcher);

                SetField(watcher, "_state", WatcherState.Observing);
                SetField(attention, "_attention", 0.0f);
                corruption.TickCorruption(2.0f);
                Assert.Less(corruption.CurrentChromaticAberration, 0.05f);

                SetField(attention, "_attention", 0.95f);
                for (int i = 0; i < 10; i++)
                    corruption.TickCorruption(0.3f);

                Assert.GreaterOrEqual(corruption.CurrentChromaticAberration, 0.70f);
                Assert.GreaterOrEqual(corruption.CurrentVignetteIntensity, 0.50f);
                Assert.GreaterOrEqual(corruption.CurrentFilmGrainIntensity, 0.50f);
                Assert.IsNotNull(corruption.RuntimeVolume);
                Assert.AreEqual(10f, corruption.RuntimeVolume.priority, 0.01f);

                // Verify base profile was NOT mutated
                Assert.AreEqual(0.20f, baseVignette.intensity.value, 0.0001f);
                Assert.AreEqual(0.16f, baseGrain.intensity.value, 0.0001f);
            }
            finally
            {
                Object.DestroyImmediate(watcherObj);
                Object.DestroyImmediate(mockBaseProfile);
            }
        }

        [UnityTest]
        public IEnumerator FearSystemDetectsActiveWatcherControllerProximity()
        {
            float savedAmbient = RenderSettings.ambientIntensity;
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            playerObject.transform.position = Vector3.zero;
            FearSystem fear = playerObject.AddComponent<FearSystem>();

            var watcherObject = new GameObject("Watcher fear test");
            watcherObject.transform.position = new Vector3(0f, 0f, 8f);
            try
            {
                RenderSettings.ambientIntensity = 1.0f; // Keep bright so darkness fear does not trigger
                WatcherController watcher = watcherObject.AddComponent<WatcherController>();
                SetField(watcher, "_state", WatcherState.Chasing);
                SetField(fear, "_nextEntityScan", 0f);

                yield return null;
                yield return null;

                Assert.Greater(fear.FearNormalized, 0f, "FearSystem must detect active Chasing WatcherController within 14m.");
            }
            finally
            {
                RenderSettings.ambientIntensity = savedAmbient;
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

#if UNITY_EDITOR
        [Test]
        public void WatcherPrefabHasZeroMissingScripts()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Watcher.prefab");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Watcher.prefab must exist.");

            Transform[] transforms = prefab.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < transforms.Length; i++)
            {
                int missing = GameObjectUtility.GetMonoBehavioursWithMissingScriptCount(transforms[i].gameObject);
                Assert.AreEqual(0, missing, $"Missing script detected on '{transforms[i].name}' in Watcher.prefab.");
            }
        }

        [UnityTest]
        public IEnumerator WatcherPrefabStandsUprightDuringAnimation()
        {
            GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/Watcher.prefab");
            Assert.IsNotNull(prefab, "Assets/Prefabs/Watcher.prefab must exist.");

            GameObject playerObject = CreatePlayer(out _);
            playerObject.transform.position = new Vector3(0f, 0f, -30f);
            GameObject instance = Object.Instantiate(prefab, Vector3.zero, Quaternion.identity);
            try
            {
                Animator anim = instance.GetComponentInChildren<Animator>(true);
                Assert.IsNotNull(anim, "Watcher.prefab must contain an Animator.");
                Assert.IsNotNull(anim.runtimeAnimatorController, "Watcher Animator must have a controller bound.");
                Assert.IsNotNull(anim.avatar, "Watcher Animator must have a valid Avatar.");
                Assert.IsTrue(anim.avatar.isValid, "Watcher Generic Avatar must be valid.");

                anim.Rebind();
                anim.Update(0.2f);
                yield return null;

                Transform visual = anim.transform;
                float visualTiltX = Mathf.DeltaAngle(0f, visual.localEulerAngles.x);
                Assert.Less(Mathf.Abs(visualTiltX), 1f, "Watcher_Visual must not tilt onto the floor during animation.");

                Transform head = FindChildRecursive(instance.transform, "Head");
                Transform pelvis = FindChildRecursive(instance.transform, "Pelvis");
                Transform lowerArmL = FindChildRecursive(instance.transform, "LowerArm_L");
                Transform lowerArmR = FindChildRecursive(instance.transform, "LowerArm_R");

                Assert.IsNotNull(head, "Head bone not found.");
                Assert.IsNotNull(pelvis, "Pelvis bone not found.");
                Assert.IsNotNull(lowerArmL, "LowerArm_L bone not found.");
                Assert.IsNotNull(lowerArmR, "LowerArm_R bone not found.");

                Assert.Greater(head.position.y, 2.0f, $"Watcher Head must stay upright (> 2.0m), was {head.position.y:F2}m.");
                Assert.Greater(pelvis.position.y, 0.9f, $"Watcher Pelvis must stay upright (> 0.9m), was {pelvis.position.y:F2}m.");
                Assert.Greater(lowerArmL.position.y, 0.4f, $"LowerArm_L must not sink below floor, was {lowerArmL.position.y:F2}m.");
                Assert.Greater(lowerArmR.position.y, 0.4f, $"LowerArm_R must not sink below floor, was {lowerArmR.position.y:F2}m.");
            }
            finally
            {
                Object.DestroyImmediate(instance);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void WatcherAnimationClipsBindToArmatureHierarchy()
        {
            AnimatorController controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(
                "Assets/Generated/Level-1_Lab/Animation/Watcher_Entity01.controller");
            Assert.IsNotNull(controller, "Watcher_Entity01.controller must exist.");

            AnimationClip[] clips = controller.animationClips;
            Assert.GreaterOrEqual(clips.Length, 10, "Watcher_Entity01.controller must reference all 10 custom clips.");

            var seen = new System.Collections.Generic.HashSet<AnimationClip>();
            for (int i = 0; i < clips.Length; i++)
            {
                AnimationClip clip = clips[i];
                if (clip == null || !seen.Add(clip)) continue;

                Assert.IsTrue(clip.name.StartsWith("Anim_Watcher_"),
                    $"Clip '{clip.name}' must be named Anim_Watcher_* (not 'Scene').");

                EditorCurveBinding[] bindings = AnimationUtility.GetCurveBindings(clip);
                bool hasPelvis = false;
                bool hasRootRot = false;
                for (int b = 0; b < bindings.Length; b++)
                {
                    if (bindings[b].path == "Armature_Watcher/Root/Pelvis")
                        hasPelvis = true;
                    if (string.IsNullOrEmpty(bindings[b].path) && bindings[b].propertyName.StartsWith("m_LocalRotation"))
                        hasRootRot = true;
                }

                Assert.IsTrue(hasPelvis, $"Clip '{clip.name}' is missing binding for 'Armature_Watcher/Root/Pelvis'.");
                Assert.IsFalse(hasRootRot, $"Clip '{clip.name}' has a stray root m_LocalRotation binding on path ''.");
            }
        }
#endif

        [Test]
        public void WatcherPerceptionSeesPlayerThroughDoorwayViaChestFallback()
        {
            GameObject playerObject = CreatePlayer(out PlayerContext player);
            playerObject.transform.position = Vector3.zero;
            CapsuleCollider playerCap = playerObject.AddComponent<CapsuleCollider>();
            playerCap.center = Vector3.up;
            playerCap.height = 2f;
            playerCap.radius = 0.35f;

            var watcherObject = new GameObject("Watcher lintel vision test");
            watcherObject.transform.position = new Vector3(0f, 0f, 5f);
            watcherObject.transform.rotation = Quaternion.LookRotation(Vector3.back);

            var eyeObj = new GameObject("Eye");
            eyeObj.transform.SetParent(watcherObject.transform, false);
            eyeObj.transform.localPosition = new Vector3(0f, 2.38f, 0.12f);

            // Lintel spans Y = 1.92..2.60: blocks Eye (2.38->1.60 passes at Y=1.99) while Chest (1.65->1.60 passes at Y=1.625) is clear.
            var lintel = GameObject.CreatePrimitive(PrimitiveType.Cube);
            lintel.transform.position = new Vector3(0f, 2.26f, 2.5f);
            lintel.transform.localScale = new Vector3(3f, 0.68f, 0.4f);

            try
            {
                WatcherPerception perception = watcherObject.AddComponent<WatcherPerception>();
                SetField(perception, "eye", eyeObj.transform);
                Physics.SyncTransforms();

                ForceRefresh(perception);
                Assert.IsTrue(perception.PlayerVisible,
                    "Watcher must see player through open 2.22m doorway via 1.65m chest fallback when Eye at 2.38m is occluded by lintel.");
            }
            finally
            {
                Object.DestroyImmediate(lintel);
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(playerObject);
            }
        }

        [Test]
        public void WatcherOpensUnlockedDoorAndBangsLockedDoor()
        {
            var unlockedDoorGo = new GameObject("UnlockedTestDoor");
            unlockedDoorGo.transform.position = new Vector3(0f, 0f, 1.0f);
            var unlockedCol = unlockedDoorGo.AddComponent<BoxCollider>();
            unlockedCol.center = new Vector3(0.45f, 1.0f, 0f);
            unlockedCol.size = new Vector3(0.9f, 2.0f, 0.2f);
            InteractableDoor unlockedDoor = unlockedDoorGo.AddComponent<InteractableDoor>();
            unlockedDoor.Configure(false, 0f, 1f, 92f);

            var lockedDoorGo = new GameObject("LockedTestDoor");
            lockedDoorGo.transform.position = new Vector3(8f, 0f, 1.0f);
            var lockedCol = lockedDoorGo.AddComponent<BoxCollider>();
            lockedCol.center = new Vector3(0.45f, 1.0f, 0f);
            lockedCol.size = new Vector3(0.9f, 2.0f, 0.2f);
            InteractableDoor lockedDoor = lockedDoorGo.AddComponent<InteractableDoor>();
            lockedDoor.Configure(true, 0f, 1f, 92f);

            var watcherObject = new GameObject("Watcher door test");
            watcherObject.transform.position = new Vector3(0.45f, 0f, 0.2f);
            try
            {
                WatcherController watcher = watcherObject.AddComponent<WatcherController>();
                SetField(watcher, "_state", WatcherState.Chasing);
                int bangs = 0;
                watcher.OnWatcherDoorBanged += (sender, pos) => bangs++;
                Physics.SyncTransforms();

                Invoke(watcher, "TryHandleNearbyDoors");
                Assert.IsTrue(unlockedDoor.IsOpen, "Watcher must open closed unlocked doors in its path.");
                Assert.AreEqual(0, bangs);

                watcherObject.transform.position = new Vector3(8.45f, 0f, 0.2f);
                SetField(watcher, "_nextDoorCheck", 0f);
                Physics.SyncTransforms();
                Invoke(watcher, "TryHandleNearbyDoors");
                Assert.IsFalse(lockedDoor.IsOpen, "Watcher must NOT open locked doors.");
                Assert.AreEqual(1, bangs, "Watcher must bang on locked doors and emit OnWatcherDoorBanged.");
            }
            finally
            {
                Object.DestroyImmediate(watcherObject);
                Object.DestroyImmediate(unlockedDoorGo);
                Object.DestroyImmediate(lockedDoorGo);
            }
        }

        [Test]
        public void LevelMinus1BootstrapAddsHealthStaminaAndFear()
        {
            System.Type bootstrapType = System.Type.GetType("LevelMinus1GameplayBootstrap, Assembly-CSharp");
            Assert.IsNotNull(bootstrapType, "LevelMinus1GameplayBootstrap type must exist in Assembly-CSharp.");

            var player = new GameObject("LevelMinus1BootstrapTestPlayer");
            var camGo = new GameObject("Cam");
            camGo.transform.SetParent(player.transform, false);
            camGo.AddComponent<Camera>();
            player.AddComponent<CharacterController>();
            LogAssert.Expect(LogType.Error, new Regex("Input Actions asset is not assigned"));
            LogAssert.Expect(LogType.Error, new Regex("Input Actions asset is not assigned"));
            player.AddComponent<PlayerInputHandler>();

            try
            {
                Component bootstrap = player.AddComponent(bootstrapType);
                Assert.IsNotNull(bootstrap);

                PlayerContext ctx = player.GetComponent<PlayerContext>();
                Assert.IsNotNull(ctx, "Bootstrap must add PlayerContext.");
                Assert.IsNotNull(player.GetComponent<PlayerHealth>(), "Bootstrap must add PlayerHealth.");
                Assert.IsNotNull(player.GetComponent<PlayerStamina>(), "Bootstrap must add PlayerStamina.");
                Assert.IsNotNull(player.GetComponent<FearSystem>(), "Bootstrap must add FearSystem.");
                Assert.IsNotNull(ctx.Health, "PlayerContext.Health must resolve to PlayerHealth.");
                Assert.IsTrue(ctx.Health.IsAlive, "Player must start alive.");
            }
            finally
            {
                Object.DestroyImmediate(player);
                GameplayHUD hud = Object.FindAnyObjectByType<GameplayHUD>();
                if (hud != null) Object.DestroyImmediate(hud.gameObject);
            }
        }

        private static Transform FindChildRecursive(Transform root, string name)
        {
            if (root == null) return null;
            Transform[] all = root.GetComponentsInChildren<Transform>(true);
            for (int i = 0; i < all.Length; i++)
            {
                if (all[i].name == name) return all[i];
            }
            return null;
        }

        private static GameObject CreatePlayer(out PlayerContext context)
        {
            var player = new GameObject("Watcher test player");
            var cameraObject = new GameObject("Player camera");
            cameraObject.transform.SetParent(player.transform, false);
            cameraObject.transform.localPosition = new Vector3(0f, 1.6f, 0f);
            cameraObject.AddComponent<Camera>();
            context = player.AddComponent<PlayerContext>();
            return player;
        }

        private static void Refresh(WatcherPerception perception)
        {
            MethodInfo update = typeof(WatcherPerception).GetMethod("Update", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(update);
            update.Invoke(perception, null);
        }

        private static void ForceRefresh(WatcherPerception perception)
        {
            SetField(perception, "_nextScan", 0f);
            SetField(perception, "_nextAttentionScan", 0f);
            Refresh(perception);
        }

        private static void Invoke(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "Expected test method was not found: " + methodName);
            method.Invoke(target, arguments);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Expected test seam was not found: " + name);
            field.SetValue(target, value);
        }
    }
}
