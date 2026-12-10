using System.Reflection;
using System.Text.RegularExpressions;
using Bodycam.Gameplay;
using Bodycam.Player;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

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

        private static void Invoke(object target, string methodName, params object[] arguments)
        {
            MethodInfo method = target.GetType().GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(method, "Expected test method was not found: " + methodName);
            method.Invoke(target, arguments);
        }

        private static void SetField(object target, string name, object value)
        {
            FieldInfo field = target.GetType().GetField(name, BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.IsNotNull(field, "Expected perception test seam was not found.");
            field.SetValue(target, value);
        }
    }
}
