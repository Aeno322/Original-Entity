using System.Collections;
using System.Collections.Generic;
using Bodycam.Gameplay;
using NUnit.Framework;
using OriginalEntity.Interaction;
using UnityEngine;
using UnityEngine.TestTools;

namespace Bodycam.Gameplay.Tests
{
    /// <summary>
    /// Integration tests for the framework dependencies that matter most:
    /// power/locks/fuses, pickup physics, AI vision/hearing while hidden and save
    /// round-tripping. They build minimal scenes so they run quickly and isolate
    /// the system under test.
    /// </summary>
    public sealed class GameplayFrameworkPlayModeTests
    {
        private readonly List<GameObject> _created = new List<GameObject>();
        private readonly List<ScriptableObject> _assets = new List<ScriptableObject>();

        [UnityTearDown]
        public IEnumerator TearDown()
        {
            for (int i = 0; i < _created.Count; i++)
            {
                if (_created[i] != null)
                    Object.Destroy(_created[i]);
            }
            _created.Clear();

            for (int i = 0; i < _assets.Count; i++)
            {
                if (_assets[i] != null)
                    Object.Destroy(_assets[i]);
            }
            _assets.Clear();

            SaveManager.DeleteSave(997);
            yield return null;
        }

        [UnityTest]
        public IEnumerator PoweredDoor_BlocksUntilPowerRestored()
        {
            GameObject root = Track(new GameObject("door"));
            GameObject pivot = Track(new GameObject("pivot"));
            pivot.transform.SetParent(root.transform, false);

            HingeDoor door = root.AddComponent<HingeDoor>();
            door.Configure(pivot.transform, "door_power_test", 90f);
            SetField(door, "requiresPower", true);
            SetField(door, "startsLocked", false);
            door.SetPowered(false);

            Assert.IsFalse(door.TryOpen(null), "Door must stay closed without power");
            Assert.IsFalse(door.IsOpen);

            door.SetPowered(true);
            Assert.IsTrue(door.TryOpen(null), "Door must open when powered");
            Assert.IsTrue(door.IsOpen);
            yield return null;
        }

        [UnityTest]
        public IEnumerator CardDoor_RejectsWrongCard_AcceptsValidCard()
        {
            GameObject root = Track(new GameObject("card_door"));
            GameObject pivot = Track(new GameObject("pivot"));
            pivot.transform.SetParent(root.transform, false);

            AccessLock accessLock = root.AddComponent<AccessLock>();
            accessLock.Configure("lock_test", AccessKind.Key, string.Empty, "keycard_security");

            HingeDoor door = root.AddComponent<HingeDoor>();
            door.Configure(pivot.transform, "door_card_test", 90f);
            SetField(door, "accessLock", accessLock);
            SetField(door, "startsLocked", true);
            SetField(door, "requiresPower", false);

            Inventory wrongInventory = CreateInventory();
            wrongInventory.TryAdd(MakeItem("wrong_card"), 1);
            InteractionContext wrong = new InteractionContext { Inventory = wrongInventory };
            Assert.IsFalse(door.TryOpen(wrong), "Wrong credential must be rejected");
            Assert.IsTrue(accessLock.IsLocked);

            Inventory validInventory = CreateInventory();
            validInventory.TryAdd(MakeItem("keycard_security"), 1);
            InteractionContext valid = new InteractionContext { Inventory = validInventory };
            Assert.IsTrue(door.TryOpen(valid), "Valid credential must unlock and open");
            Assert.IsFalse(accessLock.IsLocked);
            yield return null;
        }

        [UnityTest]
        public IEnumerator KeyLock_OnlyAcceptsItsOwnKey()
        {
            GameObject root = Track(new GameObject("key_lock"));
            AccessLock accessLock = root.AddComponent<AccessLock>();
            accessLock.Configure("lock_key_test", AccessKind.Key, string.Empty, 0, "KEY_DOOR_A");
            accessLock.SetLocked(true);

            Inventory inventory = CreateInventory();
            inventory.TryAdd(MakeItem("KEY_DOOR_B"), 1);
            Assert.IsFalse(accessLock.TryAutoUnlock(inventory, out string wrongReason),
                "A key for another door must be rejected");
            Assert.AreEqual("Se requiere una credencial válida", wrongReason);
            Assert.IsTrue(accessLock.IsLocked);

            inventory.TryAdd(MakeItem("KEY_DOOR_A"), 1);
            Assert.IsTrue(accessLock.TryAutoUnlock(inventory, out _),
                "The exact key for this door must unlock it");
            Assert.IsFalse(accessLock.IsLocked);
            yield return null;
        }

        [UnityTest]
        public IEnumerator ReaderOnlyLock_RejectsDirectUnlock()
        {
            GameObject root = Track(new GameObject("reader_lock"));
            AccessLock accessLock = root.AddComponent<AccessLock>();
            accessLock.Configure("lock_reader_test", AccessKind.Card, string.Empty, 1, "CARD_READER_A");
            accessLock.SetRequiresReader(true, "Usa el lector");
            accessLock.SetLocked(true);

            Inventory inventory = CreateInventory();
            inventory.TryAdd(MakeItem("CARD_READER_A"), 1);

            Assert.IsFalse(accessLock.TryAutoUnlock(inventory, out string reason),
                "A reader-controlled door must not accept direct card use");
            Assert.AreEqual("Usa el lector", reason);
            Assert.IsTrue(accessLock.IsLocked);

            accessLock.Unlock();
            Assert.IsFalse(accessLock.IsLocked, "The reader can explicitly unlock the door");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Reader_RequiresProximityAimAndExactCard()
        {
            GameObject doorObject = Track(new GameObject("reader_door"));
            InteractableDoor door = doorObject.AddComponent<InteractableDoor>();
            door.ConfigureReaderOnly("Sala técnica", 1, "CARD_A");

            GameObject readerObject = Track(new GameObject("reader"));
            readerObject.transform.position = Vector3.zero;
            AccessReaderController reader = readerObject.AddComponent<AccessReaderController>();
            reader.Configure("Lector de prueba", 1, door);
            reader.ConfigureCardId("CARD_A");
            reader.ConfigureUseRange(1.25f, 0.4f);

            Inventory inventory = CreateInventory();
            inventory.TryAdd(MakeCard("CARD_B", 1), 1);

            InteractionContext closeAndAimed = new InteractionContext
            {
                Inventory = inventory,
                RayOrigin = new Vector3(0f, 0f, -0.8f),
                RayDirection = Vector3.forward
            };

            // Too far: the prompt must explain that the player has to approach.
            InteractionContext far = new InteractionContext
            {
                Inventory = inventory,
                RayOrigin = new Vector3(0f, 0f, -4f),
                RayDirection = Vector3.forward
            };
            Assert.IsFalse(reader.GetActions(far)[0].Enabled, "Far reader use must be disabled");
            Assert.AreEqual("Acércate al lector", reader.GetActions(far)[0].DisabledReason);
            Assert.IsFalse(reader.Interact(far, InteractionType.Activate), "Far use must be rejected");

            // Aiming at the door (past the reader) must not operate the reader.
            InteractionContext aimedPast = new InteractionContext
            {
                Inventory = inventory,
                RayOrigin = new Vector3(0f, 0.9f, -0.8f),
                RayDirection = Vector3.forward
            };
            Assert.IsFalse(reader.GetActions(aimedPast)[0].Enabled,
                "Looking above the reader must not target it");

            // Wrong card, even nearby and aimed, must be rejected. The reader
            // starts processing first, so the rejection is observed once the
            // processing window elapses.
            reader.Interact(closeAndAimed, InteractionType.Activate);
            yield return new WaitForSeconds(0.3f);
            Assert.IsTrue(door.IsLocked, "A different card must not unlock the reader door");

            // The exact card opens the door only through the reader.
            inventory.TryAdd(MakeCard("CARD_A", 1), 1);
            Assert.IsTrue(reader.GetActions(closeAndAimed)[0].Enabled);
            Assert.IsTrue(reader.Interact(closeAndAimed, InteractionType.Activate));
            yield return new WaitForSeconds(0.3f);
            Assert.IsFalse(door.IsLocked, "The exact card near the aimed reader must unlock the door");
            Assert.IsTrue(door.IsOpen, "The reader opens the door after unlocking it");
        }

        [UnityTest]
        public IEnumerator FuseBox_RestoresCircuitPower()
        {
            GameObject managerObject = Track(new GameObject("power"));
            managerObject.AddComponent<PowerManager>();
            managerObject.AddComponent<MainsPower>();

            GameObject circuitObject = Track(new GameObject("lighting"));
            PowerCircuit circuit = circuitObject.AddComponent<PowerCircuit>();
            circuit.Configure("lighting", 100f, 5, false);

            GameObject fuseObject = Track(new GameObject("fusebox"));
            FuseBox fuseBox = fuseObject.AddComponent<FuseBox>();
            fuseBox.Configure(circuit, "fuse_15a", false);

            Inventory inventory = CreateInventory();
            inventory.TryAdd(MakeItem("fuse_15a"), 1);
            InteractionContext context = new InteractionContext { Inventory = inventory };

            yield return null;
            Assert.IsFalse(circuit.IsPowered, "Circuit starts without fuse");

            Assert.IsTrue(fuseBox.InsertFuse(context), "Compatible fuse must be accepted");
            yield return null;
            Assert.IsTrue(circuit.IsActive);
            Assert.IsTrue(circuit.IsPowered, "Circuit is powered after inserting the fuse");
            Assert.IsFalse(inventory.Has("fuse_15a"), "Fuse was consumed");
        }

        [UnityTest]
        public IEnumerator Generator_RestoresPowerAfterRepair()
        {
            GameObject managerObject = Track(new GameObject("power"));
            managerObject.AddComponent<PowerManager>();
            MainsPower mains = managerObject.AddComponent<MainsPower>();
            mains.SetGridOnline(false);

            GameObject circuitObject = Track(new GameObject("main"));
            PowerCircuit circuit = circuitObject.AddComponent<PowerCircuit>();
            circuit.Configure("main", 120f, 10, true);

            GameObject generatorObject = Track(new GameObject("generator"));
            Generator generator = generatorObject.AddComponent<Generator>();

            generator.SetBroken(true);
            generator.StartGenerator();
            Assert.IsFalse(generator.IsRunning, "Broken generator cannot start");

            generator.Restore();
            generator.StartGenerator();
            yield return new WaitForSecondsRealtime(1.5f);

            Assert.IsTrue(generator.IsOnline, "Repaired generator comes online");
            Assert.IsTrue(circuit.IsPowered, "Circuit is served by the generator");
        }

        [UnityTest]
        public IEnumerator Pickup_DisablesPhysicsAndCollider()
        {
            GameObject pickupObject = Track(GameObject.CreatePrimitive(PrimitiveType.Cube));
            pickupObject.AddComponent<Rigidbody>();
            ItemPickup pickup = pickupObject.AddComponent<ItemPickup>();
            pickup.Configure(MakeItem("test_item"), 1);

            Inventory inventory = CreateInventory();
            InteractionContext context = new InteractionContext { Inventory = inventory };

            yield return null;
            Assert.IsTrue(pickup.Interact(context, InteractionType.PickUp), "Pickup succeeds");
            Assert.IsTrue(pickup.IsCollected);
            Assert.IsTrue(inventory.Has("test_item"));

            Rigidbody body = pickupObject.GetComponent<Rigidbody>();
            Collider collider = pickupObject.GetComponent<Collider>();
            Assert.IsTrue(body.isKinematic, "Rigidbody becomes kinematic when collected");
            Assert.IsFalse(body.detectCollisions, "Collected pickup stops colliding");
            Assert.IsFalse(collider.enabled, "Collected pickup disables its collider");
        }

        [UnityTest]
        public IEnumerator HiddenPlayer_IsInvisible_ButAiStillHearsNoise()
        {
            GameObject player = Track(new GameObject("player"));
            player.transform.position = new Vector3(0f, 0f, 2f);
            PlayerContext context = player.AddComponent<PlayerContext>();
            PlayerHiding hiding = player.AddComponent<PlayerHiding>();
            context.Resolve();

            GameObject guard = Track(new GameObject("guard"));
            guard.transform.position = new Vector3(0f, 0f, 6f);
            guard.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            GameObject eye = new GameObject("eye");
            eye.transform.SetParent(guard.transform, false);
            eye.transform.localPosition = new Vector3(0f, 1.6f, 0.2f);
            AIPerception perception = guard.AddComponent<AIPerception>();
            SetField(perception, "eye", eye.transform);
            SetField(perception, "visionRange", 15f);
            SetField(perception, "fieldOfView", 120f);
            SetField(perception, "hearingRange", 15f);

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsTrue(perception.TargetVisible, "Player is visible while standing");

            GameObject spotObject = Track(new GameObject("hiding_spot"));
            spotObject.transform.position = Vector3.zero;
            HidingSpot spot = spotObject.AddComponent<HidingSpot>();
            SetField(spot, "visibilityFactor", 0f);

            Assert.IsTrue(hiding.Enter(spot), "Player can hide");
            Assert.IsTrue(hiding.IsHidden);

            yield return new WaitForSecondsRealtime(0.3f);
            Assert.IsFalse(perception.TargetVisible, "Hidden player is not visible to AI");

            GameplayEvents.RaiseNoise(guard.transform.position + Vector3.back, 1f, null);
            Assert.IsTrue(perception.HasHeardNoise, "AI still reacts to noises while player is hidden");
            yield return null;
        }

        [UnityTest]
        public IEnumerator SaveManager_RoundTripsRegisteredState()
        {
            Track(new GameObject("save_manager")).AddComponent<SaveManager>();
            TestSaveable saveable = Track(new GameObject("state")).AddComponent<TestSaveable>();
            saveable.Value = "before";
            SaveManager.Register(saveable);

            yield return null;
            Assert.IsTrue(SaveManager.Save(997), "Save succeeds");
            saveable.Value = "after";
            Assert.IsTrue(SaveManager.Load(997), "Load succeeds");
            Assert.AreEqual("before", saveable.Value, "State restored from disk");
            yield return null;
        }

        [UnityTest]
        public IEnumerator Z_GameplayTestScene_InitializesEverySystem()
        {
            if (SystemInfo.graphicsDeviceType == UnityEngine.Rendering.GraphicsDeviceType.Null)
            {
                Assert.Ignore("The full scene smoke test needs a graphics device (not -nographics).");
                yield break;
            }

            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync("Gameplay_Test");
            yield return new WaitForSecondsRealtime(1.6f);

            Assert.IsNotNull(PlayerContext.Instance, "Player context initialised");
            Assert.IsNotNull(PowerManager.Instance, "Power manager initialised");
            Assert.IsNotNull(AudioManager.Instance, "Audio manager initialised");
            Assert.IsNotNull(GameplayHUD.Instance, "HUD built at runtime");
            Assert.IsNotNull(PlayerContext.Instance.Inventory, "Inventory wired");
            Assert.IsNotNull(PlayerContext.Instance.Health, "Health wired");
            Assert.IsNotNull(PlayerContext.Instance.Hiding, "Hiding wired");
            Assert.IsNotNull(PlayerContext.Instance.GetComponent<InteractionScanner>(), "Interaction scanner wired");

            Assert.IsNotNull(Object.FindAnyObjectByType<ComputerTerminal>(), "Terminal present");
            Assert.IsNotNull(Object.FindAnyObjectByType<CameraMonitor>(), "CCTV monitor present");
            Assert.IsNotNull(Object.FindAnyObjectByType<AlarmSystem>(), "Alarm present");
            Assert.IsNotNull(Object.FindAnyObjectByType<SequencePuzzle>(), "Sequence puzzle present");
            Assert.IsNotNull(Object.FindAnyObjectByType<CodePuzzle>(), "Code puzzle present");
            Assert.IsNotNull(Object.FindAnyObjectByType<HidingSpot>(), "Hiding spot present");
            Assert.IsNotNull(Object.FindAnyObjectByType<ObjectiveManager>(), "Objective manager present");
            Assert.IsNotNull(Object.FindAnyObjectByType<FuseBox>(), "Fuse box present");
            Assert.IsNotNull(Object.FindAnyObjectByType<GrabbableInteractable>(), "Grabbable crate present");
            Assert.GreaterOrEqual(Object.FindObjectsByType<PhysicalObject>(FindObjectsSortMode.None).Length, 3,
                "Physics props present");
            Assert.IsNotNull(Object.FindAnyObjectByType<HingeDoor>(), "Hinged door present");
            Assert.IsNotNull(Object.FindAnyObjectByType<SlidingDoor>(), "Sliding door present");
            Assert.IsNotNull(Object.FindAnyObjectByType<ItemPickup>(), "Item pickups present");

            AIController[] agents = Object.FindObjectsByType<AIController>(FindObjectsSortMode.None);
            Assert.AreEqual(1, agents.Length, "One AI guard in the lab");
            Assert.IsTrue(UnityEngine.AI.NavMesh.SamplePosition(agents[0].transform.position, out _,
                3f, UnityEngine.AI.NavMesh.AllAreas), "Runtime NavMesh covers the guard");
            Assert.IsTrue(agents[0].Agent.isOnNavMesh, "Guard agent is on the NavMesh");

            PowerCircuit lighting = PowerManager.Instance.GetCircuit("lighting");
            Assert.IsNotNull(lighting, "Lighting circuit exists");
            Assert.IsFalse(lighting.IsPowered, "Lighting starts without the fuse");

            // Tear the loaded lab down so it cannot leak into other tests.
            DestroySceneObjects("Gameplay_Test");
            if (SaveManager.Instance != null)
                Object.Destroy(SaveManager.Instance.gameObject);
            yield return null;
        }

        private static void DestroySceneObjects(string sceneName)
        {
            UnityEngine.SceneManagement.Scene scene =
                UnityEngine.SceneManagement.SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid() || !scene.isLoaded)
                return;
            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
                Object.Destroy(roots[i]);
        }

        private Inventory CreateInventory()
        {
            GameObject gameObject = Track(new GameObject("inventory"));
            Inventory inventory = gameObject.AddComponent<Inventory>();
            inventory.Configure(10, false, 100f);
            return inventory;
        }

        private ItemDefinition MakeItem(string id)
        {
            ItemDefinition definition = ScriptableObject.CreateInstance<ItemDefinition>();
            definition.Configure(id, id);
            _assets.Add(definition);
            return definition;
        }

        private ItemDefinition MakeCard(string id, int level)
        {
            ItemDefinition definition = ScriptableObject.CreateInstance<ItemDefinition>();
            definition.Configure(id, id, id, ItemCategory.Card, level, null, 0.2f);
            definition.ConfigureIcon(null);
            _assets.Add(definition);
            return definition;
        }

        private GameObject Track(GameObject gameObject)
        {
            _created.Add(gameObject);
            return gameObject;
        }

        private static void SetField(Object target, string field, object value)
        {
#if UNITY_EDITOR
            UnityEditor.SerializedObject serializedObject = new UnityEditor.SerializedObject(target);
            UnityEditor.SerializedProperty property = serializedObject.FindProperty(field);
            Assert.IsNotNull(property, "Serialized field not found: " + field);
            switch (value)
            {
                case bool boolean: property.boolValue = boolean; break;
                case float single: property.floatValue = single; break;
                case int integer: property.intValue = integer; break;
                case string text: property.stringValue = text; break;
                case Object reference: property.objectReferenceValue = reference; break;
                default: Assert.Fail("Unsupported field value type: " + value.GetType()); break;
            }
            serializedObject.ApplyModifiedPropertiesWithoutUndo();
#endif
        }

        public sealed class TestSaveable : MonoBehaviour, ISaveable
        {
            public string Value = "none";
            public string SaveId => "test:roundtrip";

            public string CaptureState() => JsonUtility.ToJson(new State { value = Value });

            public void RestoreState(string json)
            {
                State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
                if (state != null)
                    Value = state.value;
            }

            [System.Serializable]
            private sealed class State
            {
                public string value;
            }
        }
    }
}
