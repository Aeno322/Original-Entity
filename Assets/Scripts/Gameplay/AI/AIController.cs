using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

namespace Bodycam.Gameplay
{
    public enum AIStateId
    {
        Idle,
        Patrol,
        Investigate,
        Observe,
        Chase,
        Search,
        Attack,
        LoseTarget,
        Return
    }

    /// <summary>
    /// Generic NavMesh entity controller. It owns movement, state transitions,
    /// environment interaction and delegates perception to AIPerception. New
    /// profiles can change behaviour without touching the core.
    /// </summary>
    [RequireComponent(typeof(NavMeshAgent))]
    [DisallowMultipleComponent]
    public sealed class AIController : MonoBehaviour
    {
        [Header("References")]
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private AIPerception perception;
        [SerializeField] private AIProfile profile;
        [SerializeField] private Transform eye;
        [SerializeField] private Transform guardPoint;
        [SerializeField] private List<Transform> patrolPoints = new List<Transform>();

        [Header("Defaults")]
        [SerializeField, Min(0f)] private float idleDuration = 3f;
        [SerializeField, Min(0f)] private float patrolWait = 2f;
        [SerializeField, Min(0.1f)] private float investigateDuration = 5f;
        [SerializeField, Min(0.1f)] private float searchDuration = 8f;
        [SerializeField, Min(0.1f)] private float attackRange = 1.6f;
        [SerializeField] private bool canOpenDoors = true;
        [SerializeField, Min(0f)] private float doorOpenRadius = 2.2f;
        [SerializeField] private bool canSearchHidingSpots = true;
        [SerializeField] private bool debugState;

        private readonly Collider[] _environmentHits = new Collider[12];
        private AIStateBase _state;
        private bool _alerted;
        private float _stuckTime;
        private float _nextDoorAttempt;
        private Vector3 _guardPosition;
        private Quaternion _guardRotation;
        private bool _heldByPlayerView;

        public NavMeshAgent Agent => agent;
        public AIPerception Perception => perception;
        public AIProfile Profile => profile;
        public IReadOnlyList<Transform> PatrolPoints => patrolPoints;
        public Transform Eye => eye != null ? eye : transform;
        public AIStateId StateId => _state != null ? _state.Id : AIStateId.Idle;
        public string StateName => _state != null ? _state.DisplayName : "None";
        public float IdleDuration => profile != null ? profile.IdleDuration : idleDuration;
        public float PatrolWait => profile != null ? profile.PatrolWait : patrolWait;
        public float InvestigateDuration => profile != null ? profile.InvestigateDuration : investigateDuration;
        public float SearchDuration => profile != null ? profile.SearchDuration : searchDuration;
        public float AttackRange => profile != null ? profile.AttackRange : attackRange;
        public bool CanOpenDoors => profile != null ? profile.CanOpenDoors : canOpenDoors;
        public float DoorOpenRadius => profile != null ? profile.DoorOpenRadius : doorOpenRadius;
        public bool CanSearchHidingSpots => profile != null ? profile.CanSearchHidingSpots : canSearchHidingSpots;
        public Vector3 LastKnownPosition => perception != null ? perception.LastKnownPosition : transform.position;
        public bool PlayerVisible => perception != null && perception.TargetVisible;
        public bool HasMemory => perception != null && perception.HasMemory;
        public Vector3 GuardPosition => guardPoint != null ? guardPoint.position : _guardPosition;
        public Quaternion GuardRotation => guardPoint != null ? guardPoint.rotation : _guardRotation;

        private AIStateBase _idle;
        private AIStateBase _patrol;
        private AIStateBase _investigate;
        private AIStateBase _observe;
        private AIStateBase _chase;
        private AIStateBase _search;
        private AIStateBase _attack;
        private AIStateBase _loseTarget;
        private AIStateBase _return;

        public event Action<AIController, AIStateId> StateChanged;

        private void Awake()
        {
            if (agent == null)
                agent = GetComponent<NavMeshAgent>();
            if (perception == null)
                perception = GetComponent<AIPerception>();
            if (eye == null)
                eye = transform;

            _guardPosition = transform.position;
            _guardRotation = transform.rotation;

            _idle = new AIIdleState(this);
            _patrol = new AIPatrolState(this);
            _investigate = new AIInvestigateState(this);
            _observe = new AIObserveState(this);
            _chase = new AIChaseState(this);
            _search = new AISearchState(this);
            _attack = new AIAttackState(this);
            _loseTarget = new AILoseTargetState(this);
            _return = new AIReturnState(this);
        }

        private void Start()
        {
            ConfigureAgent();
            SetState(_idle);
        }

        private void ConfigureAgent()
        {
            if (agent == null)
                return;

            if (profile != null)
            {
                agent.speed = profile.PatrolSpeed;
                agent.angularSpeed = profile.AngularSpeed;
                agent.acceleration = profile.Acceleration;
                agent.stoppingDistance = profile.StoppingDistance;
            }

            agent.autoBraking = true;
            agent.autoRepath = true;
            agent.obstacleAvoidanceType = ObstacleAvoidanceType.GoodQualityObstacleAvoidance;
            if (perception != null && profile != null)
                perception.SetProfile(profile);
        }

        private void Update()
        {
            if (agent == null)
                return;

            bool held = perception != null && (perception.IsInPlayerViewNow || perception.IsLitByFlashlight);
            if (held)
            {
                _heldByPlayerView = true;
                Stop();
                return;
            }

            if (_heldByPlayerView)
            {
                _heldByPlayerView = false;
                if (agent.isOnNavMesh)
                    agent.isStopped = false;
                if (_state is AIPatrolState)
                    BeginPatrol();
                else if (_state is AIChaseState && PlayerVisible)
                    BeginChase();
                else if (_state is AIChaseState && HasMemory)
                    BeginChase();
            }

            if (perception != null)
            {
                if (perception.TargetVisible &&
                    StateId != AIStateId.Chase && StateId != AIStateId.Attack && StateId != AIStateId.Observe)
                {
                    if (!_alerted)
                    {
                        _alerted = true;
                        GameplayEvents.RaiseEntityDetected(name, transform.position);
                    }
                    SetState(_chase);
                }
                else if (!perception.TargetVisible && perception.HasHeardNoise &&
                         StateId != AIStateId.Chase && StateId != AIStateId.Attack &&
                         StateId != AIStateId.Investigate)
                {
                    perception.ConsumeNoise();
                    SetState(_investigate);
                }
            }

            _state?.Tick();
            DetectStuckAndOpenDoor();
        }

        private void LateUpdate()
        {
            // PlayerCamera rotates in LateUpdate. Check again afterward so the
            // agent is stopped in the same rendered frame the player looks back.
            if (perception == null || !perception.IsInPlayerViewNow)
                return;

            _heldByPlayerView = true;
            Stop();
        }

        public void SetState(AIStateBase next)
        {
            if (next == null || next == _state)
                return;
            _state?.Exit();
            _state = next;
            if (debugState)
                Debug.Log($"[AI] {name}: {_state.DisplayName}");
            StateChanged?.Invoke(this, _state.Id);
            _state.Enter();
        }

        public void BeginIdle() => SetState(_idle);
        public void BeginPatrol() => SetState(_patrol);
        public void BeginInvestigate() => SetState(_investigate);
        public void BeginObserve() => SetState(_observe);
        public void BeginChase() => SetState(_chase);
        public void BeginSearch() => SetState(_search);
        public void BeginAttack() => SetState(_attack);
        public void BeginLoseTarget() => SetState(_loseTarget);
        public void BeginReturn() => SetState(_return);

        public bool IsState<T>() where T : AIStateBase => _state is T;

        public void SetSpeed(float speed)
        {
            if (agent != null)
                agent.speed = speed;
        }

        public bool MoveTo(Vector3 destination)
        {
            if (agent == null || !agent.isOnNavMesh)
                return false;
            agent.isStopped = false;
            return agent.SetDestination(destination);
        }

        public void Stop()
        {
            if (agent == null)
                return;
            if (agent.isOnNavMesh)
                agent.isStopped = true;
            agent.velocity = Vector3.zero;
        }

        public bool ReachedDestination()
        {
            if (agent == null || !agent.isOnNavMesh)
                return true;
            if (agent.pathPending)
                return false;
            return agent.remainingDistance <= Mathf.Max(0.2f, agent.stoppingDistance + 0.15f);
        }

        public bool TryGetRandomPointNear(Vector3 center, float radius, out Vector3 point)
        {
            for (int attempt = 0; attempt < 8; attempt++)
            {
                Vector3 candidate = center + UnityEngine.Random.insideUnitSphere * radius;
                candidate.y = center.y;
                if (NavMesh.SamplePosition(candidate, out NavMeshHit hit, 2f, NavMesh.AllAreas))
                {
                    point = hit.position;
                    return true;
                }
            }
            point = center;
            return false;
        }

        public void FaceTowards(Vector3 position)
        {
            Vector3 direction = Vector3.ProjectOnPlane(position - transform.position, Vector3.up);
            if (direction.sqrMagnitude < 0.001f)
                return;
            Quaternion target = Quaternion.LookRotation(direction.normalized, Vector3.up);
            transform.rotation = Quaternion.RotateTowards(transform.rotation, target, 180f * Time.deltaTime);
        }

        public void SearchHidingSpots()
        {
            if (!CanSearchHidingSpots)
                return;

            IReadOnlyList<HidingSpot> spots = HidingSpot.All;
            for (int i = 0; i < spots.Count; i++)
            {
                HidingSpot spot = spots[i];
                if (spot == null || !spot.CanBeSearched)
                    continue;
                if (Vector3.Distance(transform.position, spot.transform.position) > 2.2f)
                    continue;

                if (spot.IsOccupied)
                {
                    PlayerContext player = PlayerContext.Instance;
                    if (player != null && player.Hiding != null && player.Hiding.CurrentSpot == spot)
                    {
                        GameplayEvents.Message("La entidad ha revisado el escondite");
                        player.Hiding.Exit();
                        perception?.ForceDetection(player.transform.position);
                        BeginChase();
                    }
                }
                else
                {
                    GameplayEvents.Message("La entidad registra el escondite vacío");
                }
                return;
            }
        }

        public void TryOpenNearbyDoor()
        {
            if (!CanOpenDoors || Time.time < _nextDoorAttempt)
                return;
            _nextDoorAttempt = Time.time + 1.5f;

            int count = Physics.OverlapSphereNonAlloc(transform.position + Vector3.up, DoorOpenRadius,
                _environmentHits, ~0, QueryTriggerInteraction.Ignore);
            for (int i = 0; i < count; i++)
            {
                DoorController door = _environmentHits[i] != null
                    ? _environmentHits[i].GetComponentInParent<DoorController>()
                    : null;
                if (door == null || door.IsOpen)
                    continue;

                InteractionContext context = new InteractionContext
                {
                    Actor = gameObject,
                    Camera = null,
                    Inventory = null,
                    RayOrigin = transform.position,
                    RayDirection = transform.forward,
                    Distance = DoorOpenRadius
                };
                door.TryOpen(context);
                return;
            }
        }

        private void DetectStuckAndOpenDoor()
        {
            if (!CanOpenDoors || agent == null || !agent.isOnNavMesh || agent.isStopped)
                return;

            bool wantsToMove = agent.hasPath && agent.remainingDistance > agent.stoppingDistance + 0.4f;
            bool stuck = wantsToMove && agent.velocity.sqrMagnitude < 0.04f;
            if (stuck)
            {
                _stuckTime += Time.deltaTime;
                if (_stuckTime > 1.1f)
                {
                    _stuckTime = 0f;
                    TryOpenNearbyDoor();
                }
            }
            else
            {
                _stuckTime = 0f;
            }
        }

        public void ResetAlert()
        {
            _alerted = false;
        }

        public void Configure(AIProfile aiProfile, List<Transform> routes)
        {
            profile = aiProfile;
            patrolPoints = routes ?? new List<Transform>();
            ConfigureAgent();
        }

        private void OnDrawGizmosSelected()
        {
            if (patrolPoints == null)
                return;
            Gizmos.color = Color.green;
            for (int i = 0; i < patrolPoints.Count; i++)
            {
                if (patrolPoints[i] == null)
                    continue;
                Gizmos.DrawWireSphere(patrolPoints[i].position, 0.25f);
                int next = (i + 1) % patrolPoints.Count;
                if (patrolPoints[next] != null)
                    Gizmos.DrawLine(patrolPoints[i].position, patrolPoints[next].position);
            }
        }
    }
}
