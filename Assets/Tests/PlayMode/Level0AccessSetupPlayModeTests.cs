using System.Collections;
using System.Collections.Generic;
using Bodycam.Gameplay;
using NUnit.Framework;
using OriginalEntity.Interaction;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace Bodycam.Gameplay.Tests
{
    /// <summary>
    /// Validates the Level 0 access setup that Level0GameplayBootstrap applies at
    /// runtime: unique key per keyed door, unique card per reader, reader-only
    /// doors and the two free doors.
    /// </summary>
    public sealed class Level0AccessSetupPlayModeTests
    {
        [UnityTest]
        public IEnumerator Level0_ConfiguresUniqueKeysCardsAndReaders()
        {
            yield return SceneManager.LoadSceneAsync("Nivel0_Administracion");
            yield return null;
            yield return null;

            InteractableDoor[] doors = Object.FindObjectsByType<InteractableDoor>(FindObjectsSortMode.None);
            Assert.AreEqual(18, doors.Length, "Level 0 must keep all 18 authored doors");

            string[] freeDoors =
            {
                "Door_Airlock_Entry", "Door_Lobby_DoubleS",
                "Door_Stall_Men", "Door_Stall_Women_1", "Door_Stall_Women_2"
            };
            for (int i = 0; i < freeDoors.Length; i++)
            {
                InteractableDoor door = FindDoor(doors, freeDoors[i]);
                Assert.IsNotNull(door, "Missing door " + freeDoors[i]);
                Assert.IsFalse(door.IsLocked, freeDoors[i] + " must be free and unlocked");
            }

            string[] readerDoors = { "Door_Utility_HVAC", "Door_CentralStair", "Door_IT_ServerRoom" };
            for (int i = 0; i < readerDoors.Length; i++)
            {
                InteractableDoor door = FindDoor(doors, readerDoors[i]);
                Assert.IsNotNull(door, "Missing door " + readerDoors[i]);
                Assert.IsTrue(door.IsLocked, readerDoors[i] + " must start locked");
                Assert.IsNotNull(door.Lock, readerDoors[i] + " must keep its access lock");
                Assert.IsTrue(door.Lock.RequiresReader, readerDoors[i] + " must be reader-only");
            }

            string[] keyDoors =
            {
                "Door_Lobby_DoubleN", "Door_Storage", "Door_Restroom_W", "Door_Restroom_E",
                "Door_Exec1", "Door_Exec2_Mercer", "Door_Conference", "Door_BreakRoom",
                "Door_Records_W", "Door_Records_E"
            };
            for (int i = 0; i < keyDoors.Length; i++)
            {
                InteractableDoor door = FindDoor(doors, keyDoors[i]);
                Assert.IsNotNull(door, "Missing door " + keyDoors[i]);
                Assert.IsTrue(door.IsLocked, keyDoors[i] + " must start locked");
                Assert.IsNotNull(door.Lock, keyDoors[i] + " must have an access lock");
                Assert.IsFalse(door.Lock.RequiresReader, keyDoors[i] + " must not be reader-only");
                Assert.AreEqual(AccessKind.Key, door.Lock.Kind);
                Assert.AreEqual(1, door.Lock.AcceptedItemIds.Count,
                    keyDoors[i] + " must accept exactly one key");
                Assert.AreEqual("KEY_" + keyDoors[i].ToUpperInvariant(), door.Lock.AcceptedItemIds[0]);
            }

            ItemPickup[] pickups = Object.FindObjectsByType<ItemPickup>(FindObjectsSortMode.None);
            var keyIds = new HashSet<string>();
            var cardIds = new HashSet<string>();
            var keyPositions = new List<Vector3>();
            var keyNames = new List<string>();
            for (int i = 0; i < pickups.Length; i++)
            {
                ItemDefinition definition = pickups[i].Definition;
                if (definition == null)
                    continue;

                if (definition.Category == ItemCategory.Key)
                {
                    keyIds.Add(definition.ItemId);
                    keyPositions.Add(pickups[i].transform.position);
                    keyNames.Add(pickups[i].name + " [" + definition.ItemId + "] " +
                                 pickups[i].transform.position);
                }
                else if (definition.Category == ItemCategory.Card)
                {
                    cardIds.Add(definition.ItemId);
                }
            }

            Assert.AreEqual(10, keyIds.Count, "One unique key per keyed door");
            Assert.AreEqual(3, cardIds.Count, "One unique card per reader");
            Assert.IsTrue(cardIds.Contains("CARD_UTILITY_HVAC"));
            Assert.IsTrue(cardIds.Contains("CARD_CENTRAL_STAIR"));
            Assert.IsTrue(cardIds.Contains("CARD_IT_SERVER"));

            Assert.AreEqual(10, keyPositions.Count);
            for (int i = 0; i < keyPositions.Count; i++)
            {
                Vector3 p = keyPositions[i];
                Assert.IsTrue(p.x > 0f && p.x < 40f && p.z > 1f && p.z < 24f && p.y >= 0f && p.y < 2f,
                    "Key outside the walkable level bounds: " + p);
                for (int j = i + 1; j < keyPositions.Count; j++)
                {
                    Assert.Greater(Vector3.Distance(p, keyPositions[j]), 1.5f,
                        "Keys must be spread across the level, not stacked: " +
                        keyNames[i] + " vs " + keyNames[j]);
                }
            }

            AccessReaderController[] readers =
                Object.FindObjectsByType<AccessReaderController>(FindObjectsSortMode.None);
            Assert.AreEqual(3, readers.Length, "Exactly one reader per card-only door");

            AssertReader(readers, "Reader_UtilityDoor", "CARD_UTILITY_HVAC", "Door_Utility_HVAC");
            AssertReader(readers, "Reader_MainElevator", "CARD_CENTRAL_STAIR", "Door_CentralStair");
            AssertReader(readers, "Reader_ITRoom", "CARD_IT_SERVER", "Door_IT_ServerRoom");

            for (int i = 0; i < readers.Length; i++)
            {
                Assert.Less(Vector3.Distance(readers[i].transform.position,
                        readers[i].TargetDoor.transform.position), 2.5f,
                    readers[i].name + " must be installed next to its door");
                Assert.AreEqual(1.25f, readers[i].MaxUseDistance, 0.01f);
                Assert.AreEqual(0.4f, readers[i].AimRadius, 0.01f);
            }

            DestroySceneObjects("Nivel0_Administracion");
            yield return null;
        }

        private static void AssertReader(AccessReaderController[] readers, string readerName,
            string cardId, string doorName)
        {
            AccessReaderController reader = null;
            for (int i = 0; i < readers.Length; i++)
            {
                if (readers[i].name == readerName)
                {
                    reader = readers[i];
                    break;
                }
            }

            Assert.IsNotNull(reader, "Missing reader " + readerName);
            Assert.AreEqual(cardId, reader.RequiredCardItemId);
            Assert.IsNotNull(reader.TargetDoor, readerName + " is not linked to a door");
            Assert.AreEqual(doorName, reader.TargetDoor.name);
        }

        private static InteractableDoor FindDoor(InteractableDoor[] doors, string objectName)
        {
            for (int i = 0; i < doors.Length; i++)
            {
                if (doors[i].name == objectName)
                    return doors[i];
            }
            return null;
        }

        private static void DestroySceneObjects(string sceneName)
        {
            Scene scene = SceneManager.GetSceneByName(sceneName);
            if (!scene.IsValid())
                return;

            GameObject[] roots = scene.GetRootGameObjects();
            for (int i = 0; i < roots.Length; i++)
            {
                Object.Destroy(roots[i]);
            }
        }
    }
}
