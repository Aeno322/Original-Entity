using UnityEngine;

namespace OriginalEntity.Interaction
{
    /// <summary>
    /// Marks the arrival transform in a floor scene when arriving via stairs or elevator from another level.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class FloorSpawnPoint : MonoBehaviour
    {
        [SerializeField] private string spawnId;
        [SerializeField] private string unlockDoorOnArrival;

        public string SpawnId => spawnId;
        public string UnlockDoorOnArrival => unlockDoorOnArrival;

        public void Configure(string id, string unlockDoor = null)
        {
            spawnId = id;
            unlockDoorOnArrival = unlockDoor;
        }
    }
}
