using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Stable identifier used by the save system instead of scene references.
    /// A GUID is generated once and serialized; it survives prefab instancing
    /// because each instance receives its own serialized copy from the scene.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class UniqueId : MonoBehaviour
    {
        [SerializeField, HideInInspector] private string id;

        public string Id => id;

        private void Awake()
        {
            EnsureId();
        }

        public string EnsureId()
        {
            if (string.IsNullOrWhiteSpace(id))
                id = Guid.NewGuid().ToString("N");
            return id;
        }

        public void ForceNewId()
        {
            id = Guid.NewGuid().ToString("N");
        }

        /// <summary>Assigns a stable, authored identifier (used by runtime wiring).</summary>
        public void SetId(string value)
        {
            if (!string.IsNullOrWhiteSpace(value))
                id = value;
        }

        private void OnValidate()
        {
            if (string.IsNullOrWhiteSpace(id))
                id = Guid.NewGuid().ToString("N");
        }
    }
}
