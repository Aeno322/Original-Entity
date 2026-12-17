using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Implemented by scene triggers (such as FloorTransitionTrigger) that ENTITY 01
    /// must never enter, avoiding cross-assembly dependencies on interaction types.
    /// </summary>
    public interface IWatcherTerritoryExclusion
    {
        Bounds GetTerritoryExclusionBounds();
    }

    /// <summary>
    /// Strict Level -1 territory confinement for ENTITY 01 — THE WATCHER.
    /// Rejects destinations outside the main lab floor AABB, inside staircase ascent
    /// volumes, or inside any auto-discovered FloorTransitionTrigger exclusion box.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class WatcherTerritoryBounds : MonoBehaviour
    {
        [Header("Allowed Main Floor AABB (Nivel -1 default)")]
        [SerializeField] private Bounds allowedBounds = new Bounds(
            new Vector3(20.825f, 0.35f, 12.075f),
            new Vector3(40.95f, 1.70f, 20.15f));

        [Header("Static Exclusion Volumes")]
        [SerializeField] private List<Bounds> exclusionBounds = new List<Bounds>
        {
            // Staircase Ascent Box: min (20.50, 0.45, 20.20), max (23.70, 5.50, 24.50)
            new Bounds(new Vector3(22.10f, 2.975f, 22.35f), new Vector3(3.20f, 5.05f, 4.30f))
        };

        [Header("Auto-Discovery")]
        [SerializeField] private bool autoDiscoverFloorTransitions = true;
        [SerializeField] private Vector3 floorTransitionPadding = new Vector3(2.0f, 1.0f, 2.0f);

        private readonly List<Bounds> _runtimeExclusions = new List<Bounds>();

        public Bounds AllowedBounds => allowedBounds;
        public IReadOnlyList<Bounds> StaticExclusions => exclusionBounds;
        public IReadOnlyList<Bounds> RuntimeExclusions => _runtimeExclusions;

        private void Awake()
        {
            RefreshExclusions();
        }

        public void Configure(Bounds allowed, params Bounds[] staticExclusions)
        {
            allowedBounds = allowed;
            exclusionBounds.Clear();
            if (staticExclusions != null)
                exclusionBounds.AddRange(staticExclusions);
            RefreshExclusions();
        }

        public void RefreshExclusions()
        {
            _runtimeExclusions.Clear();
            if (!autoDiscoverFloorTransitions) return;

            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is IWatcherTerritoryExclusion exclusion)
                {
                    Bounds b = exclusion.GetTerritoryExclusionBounds();
                    if (b.size.sqrMagnitude > 0.0001f)
                    {
                        b.Expand(floorTransitionPadding);
                        _runtimeExclusions.Add(b);
                    }
                }
            }
        }

        public bool IsPointAllowed(Vector3 point)
        {
            if (!allowedBounds.Contains(point))
                return false;

            for (int i = 0; i < exclusionBounds.Count; i++)
            {
                if (exclusionBounds[i].Contains(point))
                    return false;
            }

            for (int i = 0; i < _runtimeExclusions.Count; i++)
            {
                if (_runtimeExclusions[i].Contains(point))
                    return false;
            }

            return true;
        }

        public Vector3 ClampToAllowedPoint(Vector3 point)
        {
            Vector3 clamped = new Vector3(
                Mathf.Clamp(point.x, allowedBounds.min.x + 0.1f, allowedBounds.max.x - 0.1f),
                Mathf.Clamp(point.y, allowedBounds.min.y + 0.05f, allowedBounds.max.y - 0.05f),
                Mathf.Clamp(point.z, allowedBounds.min.z + 0.1f, allowedBounds.max.z - 0.1f));

            clamped = PushOutOfExclusions(clamped, exclusionBounds);
            clamped = PushOutOfExclusions(clamped, _runtimeExclusions);
            return clamped;
        }

        private Vector3 PushOutOfExclusions(Vector3 point, List<Bounds> list)
        {
            for (int i = 0; i < list.Count; i++)
            {
                Bounds ex = list[i];
                if (!ex.Contains(point)) continue;

                // Push out along the nearest horizontal edge (keeping Y on the main floor).
                float distMinX = Mathf.Abs(point.x - ex.min.x);
                float distMaxX = Mathf.Abs(ex.max.x - point.x);
                float distMinZ = Mathf.Abs(point.z - ex.min.z);
                float distMaxZ = Mathf.Abs(ex.max.z - point.z);

                float minDist = Mathf.Min(Mathf.Min(distMinX, distMaxX), Mathf.Min(distMinZ, distMaxZ));
                if (Mathf.Approximately(minDist, distMinZ))
                    point.z = ex.min.z - 0.25f;
                else if (Mathf.Approximately(minDist, distMaxZ))
                    point.z = ex.max.z + 0.25f;
                else if (Mathf.Approximately(minDist, distMinX))
                    point.x = ex.min.x - 0.25f;
                else
                    point.x = ex.max.x + 0.25f;

                point.x = Mathf.Clamp(point.x, allowedBounds.min.x + 0.1f, allowedBounds.max.x - 0.1f);
                point.z = Mathf.Clamp(point.z, allowedBounds.min.z + 0.1f, allowedBounds.max.z - 0.1f);
            }
            return point;
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = new Color(0f, 1f, 0.5f, 0.35f);
            Gizmos.DrawWireCube(allowedBounds.center, allowedBounds.size);

            Gizmos.color = new Color(1f, 0.15f, 0.15f, 0.45f);
            for (int i = 0; i < exclusionBounds.Count; i++)
                Gizmos.DrawWireCube(exclusionBounds[i].center, exclusionBounds[i].size);
            for (int i = 0; i < _runtimeExclusions.Count; i++)
                Gizmos.DrawWireCube(_runtimeExclusions[i].center, _runtimeExclusions[i].size);
        }
    }
}
