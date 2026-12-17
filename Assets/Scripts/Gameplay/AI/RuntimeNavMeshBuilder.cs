using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Implemented by dynamic obstacles (such as InteractableDoor) that must be excluded
    /// from static RuntimeNavMeshBuilder baking and instead carve dynamically via NavMeshObstacle.
    /// </summary>
    public interface INavMeshBuildIgnored
    {
        Transform NavMeshIgnoredRoot { get; }
    }

    /// <summary>
    /// Builds a NavMesh at runtime from the scene's physics colliders. The project
    /// does not depend on the AI Navigation package, so this keeps the validation
    /// lab self-contained. It runs before any AIController Start and enables agents
    /// that were left disabled in the scene to avoid "not on NavMesh" warnings.
    /// </summary>
    [DefaultExecutionOrder(-500)]
    [DisallowMultipleComponent]
    public sealed class RuntimeNavMeshBuilder : MonoBehaviour
    {
        [Header("Bounds")]
        [SerializeField] private Vector3 boundsCenter = Vector3.zero;
        [SerializeField] private Vector3 boundsSize = new Vector3(120f, 40f, 120f);
        [SerializeField] private LayerMask geometryMask = ~0;

        [Header("Agent")]
        [SerializeField, Min(0.05f)] private float agentRadius = 0.35f;
        [SerializeField, Min(0.5f)] private float agentHeight = 1.85f;
        [SerializeField, Min(0.05f)] private float agentClimb = 0.4f;
        [SerializeField, Range(1f, 89f)] private float agentSlope = 45f;

        [Header("Behaviour")]
        [SerializeField] private bool enableAgentsAfterBuild = true;
        [SerializeField] private bool logResult = true;

        private NavMeshData _data;
        private NavMeshDataInstance _instance;

        public NavMeshData Data => _data;
        public bool Built => _instance.valid;

        private void Awake()
        {
            Build();
        }

        private void OnDestroy()
        {
            if (_instance.valid)
                _instance.Remove();
            if (_data != null)
                Destroy(_data);
        }

        public bool Build()
        {
            List<NavMeshBuildSource> sources = new List<NavMeshBuildSource>(256);
            List<NavMeshBuildMarkup> markups = new List<NavMeshBuildMarkup>();
            MonoBehaviour[] behaviours = FindObjectsByType<MonoBehaviour>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            for (int i = 0; i < behaviours.Length; i++)
            {
                if (behaviours[i] is INavMeshBuildIgnored ignored && ignored.NavMeshIgnoredRoot != null)
                {
                    markups.Add(new NavMeshBuildMarkup
                    {
                        root = ignored.NavMeshIgnoredRoot,
                        ignoreFromBuild = true
                    });
                }
            }
            Bounds bounds = new Bounds(transform.position + boundsCenter, boundsSize);

            NavMeshBuilder.CollectSources(bounds, geometryMask, NavMeshCollectGeometry.PhysicsColliders,
                0, markups, sources);

            if (sources.Count == 0)
            {
                if (logResult)
                    Debug.LogWarning("[NavMesh] No geometry sources found for runtime build.");
                return false;
            }

            NavMeshBuildSettings settings = NavMesh.GetSettingsByID(0);
            settings.agentRadius = agentRadius;
            settings.agentHeight = agentHeight;
            settings.agentClimb = agentClimb;
            settings.agentSlope = agentSlope;

            _data = NavMeshBuilder.BuildNavMeshData(settings, sources, bounds, Vector3.zero, Quaternion.identity);
            if (_data == null)
                return false;

            if (_instance.valid)
                _instance.Remove();
            _instance = NavMesh.AddNavMeshData(_data);

            if (enableAgentsAfterBuild)
            {
                NavMeshAgent[] agents = FindObjectsByType<NavMeshAgent>(FindObjectsSortMode.None);
                for (int i = 0; i < agents.Length; i++)
                {
                    if (agents[i] != null && !agents[i].enabled)
                        agents[i].enabled = true;
                }
            }

            if (logResult)
                Debug.Log($"[NavMesh] Runtime NavMesh built from {sources.Count} sources.");
            return _instance.valid;
        }
    }
}
