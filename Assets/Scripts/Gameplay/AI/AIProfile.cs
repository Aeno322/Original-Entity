using UnityEngine;

namespace Bodycam.Gameplay
{
    [CreateAssetMenu(menuName = "Bodycam/AI Profile", fileName = "AIProfile")]
    public sealed class AIProfile : ScriptableObject
    {
        [Header("Movement")]
        [SerializeField, Min(0.1f)] private float patrolSpeed = 1.4f;
        [SerializeField, Min(0.1f)] private float investigateSpeed = 2f;
        [SerializeField, Min(0.1f)] private float chaseSpeed = 3.6f;
        [SerializeField, Min(0.1f)] private float angularSpeed = 220f;
        [SerializeField, Min(0.1f)] private float acceleration = 12f;
        [SerializeField, Min(0.1f)] private float stoppingDistance = 0.7f;

        [Header("Vision")]
        [SerializeField, Min(0.5f)] private float visionRange = 12f;
        [SerializeField, Range(10f, 360f)] private float fieldOfView = 110f;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField, Min(0.05f)] private float visionScanInterval = 0.12f;

        [Header("Hearing")]
        [SerializeField, Min(0f)] private float hearingRange = 14f;

        [Header("Memory")]
        [SerializeField, Min(0.1f)] private float memoryDuration = 6f;
        [SerializeField, Min(0.1f)] private float investigateDuration = 5f;
        [SerializeField, Min(0.1f)] private float searchDuration = 8f;
        [SerializeField, Min(0f)] private float patrolWait = 2f;
        [SerializeField, Min(0f)] private float idleDuration = 3f;
        [SerializeField, Min(0f)] private float attackRange = 1.6f;

        [Header("Environment")]
        [SerializeField] private bool canOpenDoors = true;
        [SerializeField, Min(0f)] private float doorOpenRadius = 2.2f;
        [SerializeField] private bool canSearchHidingSpots = true;

        public float PatrolSpeed => patrolSpeed;
        public float InvestigateSpeed => investigateSpeed;
        public float ChaseSpeed => chaseSpeed;
        public float AngularSpeed => angularSpeed;
        public float Acceleration => acceleration;
        public float StoppingDistance => stoppingDistance;
        public float VisionRange => visionRange;
        public float FieldOfView => fieldOfView;
        public LayerMask ObstacleMask => obstacleMask;
        public float VisionScanInterval => visionScanInterval;
        public float HearingRange => hearingRange;
        public float MemoryDuration => memoryDuration;
        public float InvestigateDuration => investigateDuration;
        public float SearchDuration => searchDuration;
        public float PatrolWait => patrolWait;
        public float IdleDuration => idleDuration;
        public float AttackRange => attackRange;
        public bool CanOpenDoors => canOpenDoors;
        public float DoorOpenRadius => doorOpenRadius;
        public bool CanSearchHidingSpots => canSearchHidingSpots;
    }
}
