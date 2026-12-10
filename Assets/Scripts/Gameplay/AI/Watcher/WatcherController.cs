using System;
using UnityEngine;
using UnityEngine.AI;

namespace Bodycam.Gameplay
{
    public enum WatcherState
    {
        Dormant, Observing, Stalking, Repositioning, Approaching, Exposed,
        Aggressive, Chasing, LostTarget, Searching, Retreating, Cooldown
    }

    public enum WatcherAttentionBand { Low, Medium, High, Critical }

    /// <summary>
    /// ENTITY 01 finite state machine. This is the sole owner of the NavMeshAgent
    /// while attached; perception and attention are independent, read-only inputs.
    /// </summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(NavMeshAgent), typeof(WatcherPerception), typeof(WatcherAttentionSystem))]
    public sealed class WatcherController : MonoBehaviour
    {
        [Header("Configuration")]
        [SerializeField] private WatcherProfile profile;
        [SerializeField] private NavMeshAgent agent;
        [SerializeField] private WatcherPerception perception;
        [SerializeField] private WatcherAttentionSystem attention;
        [SerializeField] private Animator animator;
        [SerializeField] private Transform eye;
        [SerializeField] private bool activateOnStart;
        [SerializeField] private bool activateWhenPlayerInRange;
        [SerializeField] private bool debugOverride;

        private WatcherState _state = WatcherState.Dormant;
        private float _stateTime;
        private float _nextReposition;
        private float _nextRepath;
        private float _nextCapture;
        private float _aggression;
        private bool _wasVisible;
        private bool _captured;
        private bool _aggressiveEventRaised;
        private bool _navMeshErrorLogged;
        private bool _playerReferenceErrorLogged;
        private Vector3 _destination;
        private bool _hasDestination;
        private NavMeshPath _path;
        private readonly RaycastHit[] _captureHits = new RaycastHit[8];

        public WatcherState CurrentState => _state;
        public string StateName => _state.ToString();
        public float TimeInState => _stateTime;
        public float AttentionLevel => attention != null ? attention.AttentionLevel : 0f;
        public float AggressionLevel => _aggression;
        public bool PlayerVisible => perception != null && perception.PlayerVisible;
        public bool PlayerLookingAtWatcher => perception != null && perception.PlayerLookingAtWatcher;
        public Vector3 LastKnownPosition => perception != null ? perception.LastKnownPosition : transform.position;
        public float DistanceToPlayer => PlayerContext.Instance != null ? Vector3.Distance(transform.position, PlayerContext.Instance.transform.position) : float.PositiveInfinity;
        public bool IsPlayerCaptured => _captured;
        public bool HasDestination => _hasDestination;
        public Vector3 CurrentDestination => _destination;
        public NavMeshAgent Agent => agent;
        /// <summary>Optional game-specific predicate applied after the built-in chase/range/line-of-sight checks.</summary>
        public Func<WatcherController, PlayerContext, bool> CaptureCondition { get; set; }

        public event Action<WatcherController> OnWatcherActivated;
        public event Action<WatcherController, WatcherState, WatcherState> OnWatcherStateChanged;
        public event Action<WatcherController> OnPlayerDetected;
        public event Action<WatcherController> OnPlayerLost;
        public event Action<WatcherController> OnWatcherStartedObserving;
        public event Action<WatcherController, float> OnAttentionChanged;
        public event Action<WatcherController, WatcherAttentionBand> OnAttentionLevelChanged;
        public event Action<WatcherController, float> OnAggressionChanged;
        public event Action<WatcherController> OnWatcherBecameAggressive;
        public event Action<WatcherController> OnWatcherStartedChasing;
        public event Action<WatcherController> OnWatcherStoppedChasing;
        public event Action<WatcherController, Vector3> OnWatcherRepositioned;
        public event Action<WatcherController> OnWatcherStartedSearching;
        public event Action<WatcherController, PlayerContext> OnWatcherPlayerCaught;

        private void Awake()
        {
            _path = new NavMeshPath();
            if (agent == null) agent = GetComponent<NavMeshAgent>();
            if (perception == null) perception = GetComponent<WatcherPerception>();
            if (attention == null) attention = GetComponent<WatcherAttentionSystem>();
            if (animator == null) animator = GetComponentInChildren<Animator>();
            if (eye == null) eye = transform;
            if (perception != null) perception.Configure(profile);
            if (attention != null) attention.Configure(profile, perception);
            if (agent != null && profile != null)
            {
                agent.speed = profile.ObservationSpeed;
                agent.acceleration = profile.Acceleration;
                agent.stoppingDistance = profile.StoppingDistance;
                agent.autoBraking = true;
                agent.autoRepath = true;
            }
            CacheAnimatorParameters();
        }

        private void OnEnable()
        {
            if (attention != null)
            {
                attention.AttentionChanged += HandleAttentionChanged;
                attention.BandChanged += HandleAttentionBandChanged;
            }
        }

        private void OnDisable()
        {
            if (attention != null)
            {
                attention.AttentionChanged -= HandleAttentionChanged;
                attention.BandChanged -= HandleAttentionBandChanged;
            }
            if (agent != null && agent.enabled && agent.isOnNavMesh) agent.isStopped = true;
        }

        private void Start()
        {
            if (activateOnStart) Activate();
        }

        private void Update()
        {
            if (agent == null || perception == null || attention == null) return;
            PlayerContext player = PlayerContext.Instance;
            if (player == null)
            {
                if (!_playerReferenceErrorLogged)
                {
                    Debug.LogError($"[{nameof(WatcherController)}] {name} cannot find PlayerContext. Add it to the active player.", this);
                    _playerReferenceErrorLogged = true;
                }
                StopAgent(); UpdateAnimator(); return;
            }
            if (player.Camera == null && !_playerReferenceErrorLogged)
            {
                Debug.LogError($"[{nameof(WatcherController)}] {name} cannot observe player attention because PlayerContext has no camera assigned.", this);
                _playerReferenceErrorLogged = true;
            }
            if (_state == WatcherState.Dormant)
            {
                if ((activateWhenPlayerInRange && DistanceToPlayer <= (profile != null ? profile.ActivationRange : 20f)) ||
                    (activateOnStart && player.Health != null && player.Health.IsAlive)) Activate();
                UpdateAnimator();
                return;
            }
            if ((player.Health != null && !player.Health.IsAlive) || !player.gameObject.activeInHierarchy)
            {
                StopAgent(); UpdateAnimator(); return;
            }

            attention.Tick(Time.deltaTime, DistanceToPlayer, _aggression);
            UpdateAggression(Time.deltaTime);
            _stateTime += Time.deltaTime;
            if (perception.PlayerVisible && !_wasVisible)
            {
                perception.Remember(player.transform.position);
                _aggression = Mathf.Clamp01(_aggression + 0.04f);
                OnPlayerDetected?.Invoke(this);
            }
            else if (!perception.PlayerVisible && _wasVisible)
                OnPlayerLost?.Invoke(this);
            _wasVisible = perception.PlayerVisible;

            TickState(player);
            UpdateAnimator();
        }

        /// <summary>Call from a scene event, objective, or activation trigger.</summary>
        public void Activate()
        {
            if (_state != WatcherState.Dormant) return;
            if (agent != null && !agent.enabled) agent.enabled = true;
            if ((profile == null || profile.UseNavMesh) && (agent == null || !agent.isOnNavMesh))
                ReportMissingNavMesh();
            OnWatcherActivated?.Invoke(this);
            ChangeState(WatcherState.Observing);
        }

        public void Deactivate() { StopAgent(); ChangeState(WatcherState.Dormant); }
        public void ResetCapture() { _captured = false; _nextCapture = 0f; }

        private void TickState(PlayerContext player)
        {
            float distance = DistanceToPlayer;
            float attentionValue = AttentionLevel;
            float attentionHigh = profile != null ? profile.AttentionHighThreshold : 0.7f;
            float attentionCritical = profile != null ? profile.AttentionCriticalThreshold : 0.9f;
            float chaseThreshold = profile != null ? profile.AggressionChaseThreshold / Mathf.Max(1f, profile.AggressionMax) : 0.65f;
            switch (_state)
            {
                case WatcherState.Observing:
                    if (HandleNoise()) return;
                    if (perception.PlayerLookingAtWatcher && attentionValue >= attentionHigh) { ChangeState(WatcherState.Exposed); return; }
                    if (_aggression >= chaseThreshold && perception.PlayerVisible) { ChangeState(WatcherState.Aggressive); return; }
                    if (_aggression >= 0.35f && distance > (profile != null ? profile.ApproachingDistance : 4.5f) + 1f && !perception.PlayerLookingAtWatcher)
                    { ChangeState(WatcherState.Approaching); return; }
                    if ((_stateTime >= (profile != null ? profile.ObserveDuration : 5f) || Time.time >= _nextReposition) &&
                        !perception.PlayerLookingAtWatcher) { ChangeState(WatcherState.Stalking); return; }
                    StopAgent();
                    break;
                case WatcherState.Stalking:
                    if (HandleNoise()) return;
                    if (perception.PlayerLookingAtWatcher) { StopAgent(); if (attentionValue >= attentionHigh) ChangeState(WatcherState.Exposed); return; }
                    if (_aggression >= chaseThreshold && perception.PlayerVisible) { ChangeState(WatcherState.Aggressive); return; }
                    if (!perception.HasMemory) { ChangeState(WatcherState.Observing); return; }
                    if (distance <= (profile != null ? profile.StalkingDistance : 7f)) { StopAgent(); if (_stateTime > (profile != null ? profile.StalkDuration : 8f)) ChangeState(WatcherState.Observing); }
                    else MoveTowards(PlayerSidePosition(player, profile != null ? profile.StalkingDistance : 7f), profile != null ? profile.StalkingSpeed : 1.2f);
                    if (_stateTime > (profile != null ? profile.StalkDuration : 8f) && distance > (profile != null ? profile.StalkingDistance : 7f)) ChangeState(WatcherState.Repositioning);
                    break;
                case WatcherState.Repositioning:
                    if (perception.PlayerLookingAtWatcher) { StopAgent(); ChangeState(WatcherState.Exposed); return; }
                    if (perception.PlayerVisible && _aggression >= chaseThreshold) { ChangeState(WatcherState.Aggressive); return; }
                    if (!_hasDestination || AgentArrived())
                    {
                        if (_hasDestination) OnWatcherRepositioned?.Invoke(this, transform.position);
                        if (FindStrategicDestination(player, out Vector3 point)) SetDestination(point, profile != null ? profile.StalkingSpeed : 1.2f);
                        else ChangeState(WatcherState.Observing);
                    }
                    if (_stateTime > (profile != null ? profile.RepositionInterval : 6f)) ChangeState(WatcherState.Stalking);
                    break;
                case WatcherState.Approaching:
                    if (perception.PlayerLookingAtWatcher) { StopAgent(); ChangeState(WatcherState.Exposed); return; }
                    if (perception.PlayerVisible && _aggression >= chaseThreshold) { ChangeState(WatcherState.Aggressive); return; }
                    MoveTowards(PlayerSidePosition(player, profile != null ? profile.ApproachingDistance : 4.5f), profile != null ? profile.ApproachingSpeed : 1f);
                    if (distance <= (profile != null ? profile.ApproachingDistance : 4.5f) || _stateTime >= (profile != null ? profile.ApproachDuration : 6f)) ChangeState(WatcherState.Observing);
                    break;
                case WatcherState.Exposed:
                    StopAgent();
                    if (attentionValue >= attentionCritical) ChangeState(WatcherState.Aggressive);
                    else if (!perception.PlayerLookingAtWatcher && _stateTime > (profile != null ? profile.ExposedDuration : 3f)) ChangeState(WatcherState.Stalking);
                    break;
                case WatcherState.Aggressive:
                    if (!_aggressiveEventRaised) { _aggressiveEventRaised = true; OnWatcherBecameAggressive?.Invoke(this); }
                    if (perception.PlayerVisible) { ChangeState(WatcherState.Chasing); return; }
                    if (_stateTime >= (profile != null ? profile.AggressiveDuration : 4f)) ChangeState(WatcherState.Retreating);
                    else if (attentionValue > attentionHigh) StopAgent();
                    else MoveTowards(PlayerSidePosition(player, profile != null ? profile.ApproachingDistance : 4.5f), profile != null ? profile.ApproachingSpeed : 1f);
                    break;
                case WatcherState.Chasing:
                    if (_stateTime >= (profile != null ? profile.ChaseDuration : 15f))
                    { ChangeState(WatcherState.Retreating); return; }
                    if (profile != null && distance > profile.ChaseRange)
                    { ChangeState(WatcherState.LostTarget); return; }
                    if (perception.PlayerVisible)
                    {
                        perception.Remember(player.transform.position);
                        if (Time.time >= _nextRepath)
                        {
                            _nextRepath = Time.time + (profile != null ? profile.ChaseRepathInterval : 0.25f);
                            MoveTowards(player.transform.position, profile != null ? profile.ChasingSpeed : 3.8f);
                        }
                        TryCapture(player, distance);
                    }
                    else ChangeState(WatcherState.LostTarget);
                    break;
                case WatcherState.LostTarget:
                    if (perception.PlayerVisible) { ChangeState(WatcherState.Chasing); return; }
                    MoveTowards(LastKnownPosition, profile != null ? profile.StalkingSpeed : 1.2f);
                    if (_stateTime >= (profile != null ? profile.LostTargetDuration : 6f)) ChangeState(WatcherState.Searching);
                    break;
                case WatcherState.Searching:
                    if (perception.PlayerVisible) { ChangeState(WatcherState.Chasing); return; }
                    if (HandleNoise()) return;
                    if (!_hasDestination || AgentArrived())
                    {
                        if (FindSearchDestination(LastKnownPosition, out Vector3 searchPoint)) SetDestination(searchPoint, profile != null ? profile.StalkingSpeed : 1.2f);
                        else StopAgent();
                    }
                    if (_stateTime >= (profile != null ? profile.SearchDuration : 12f)) ChangeState(WatcherState.Retreating);
                    break;
                case WatcherState.Retreating:
                    if (!_hasDestination || AgentArrived() || _stateTime >= (profile != null ? profile.RetreatingDuration : 8f))
                        ChangeState(WatcherState.Cooldown);
                    break;
                case WatcherState.Cooldown:
                    StopAgent();
                    if (_stateTime >= (profile != null ? profile.CooldownDuration : 10f))
                    {
                        _aggressiveEventRaised = false;
                        ChangeState(perception.HasMemory ? WatcherState.Stalking : WatcherState.Observing);
                    }
                    break;
            }
        }

        private bool HandleNoise()
        {
            if (!perception.HasHeardNoise) return false;
            Vector3 point = perception.NoisePosition;
            perception.ConsumeNoise();
            perception.Remember(point);
            ChangeState(WatcherState.Searching);
            SetDestination(point, profile != null ? profile.ObservationSpeed : 0.8f);
            return true;
        }

        private void ChangeState(WatcherState next)
        {
            if (_state == next) return;
            WatcherState old = _state;
            if (old == WatcherState.Chasing) OnWatcherStoppedChasing?.Invoke(this);
            _state = next;
            _stateTime = 0f;
            _hasDestination = false;
            _nextReposition = Time.time + (profile != null ? profile.RepositionInterval : 6f);
            switch (next)
            {
                case WatcherState.Dormant: StopAgent(); break;
                case WatcherState.Observing:
                    StopAgent();
                    OnWatcherStartedObserving?.Invoke(this);
                    break;
                case WatcherState.Stalking:
                    if (!perception.PlayerLookingAtWatcher && PlayerContext.Instance != null)
                        MoveTowards(PlayerSidePosition(PlayerContext.Instance, profile != null ? profile.StalkingDistance : 7f), profile != null ? profile.StalkingSpeed : 1.2f);
                    break;
                case WatcherState.Repositioning:
                    if (PlayerContext.Instance != null && FindStrategicDestination(PlayerContext.Instance, out Vector3 reposition))
                        SetDestination(reposition, profile != null ? profile.StalkingSpeed : 1.2f);
                    break;
                case WatcherState.Approaching:
                    if (PlayerContext.Instance != null) MoveTowards(PlayerSidePosition(PlayerContext.Instance, profile != null ? profile.ApproachingDistance : 4.5f), profile != null ? profile.ApproachingSpeed : 1f);
                    break;
                case WatcherState.Exposed: StopAgent(); break;
                case WatcherState.Aggressive:
                    StopAgent();
                    break;
                case WatcherState.Chasing:
                    _nextRepath = 0f;
                    OnWatcherStartedChasing?.Invoke(this);
                    break;
                case WatcherState.LostTarget: OnPlayerLost?.Invoke(this); break;
                case WatcherState.Searching: OnWatcherStartedSearching?.Invoke(this); break;
                case WatcherState.Retreating:
                    if (PlayerContext.Instance != null && FindRetreatDestination(PlayerContext.Instance, out Vector3 retreat))
                        SetDestination(retreat, profile != null ? profile.RetreatSpeed : 2.4f);
                    else StopAgent();
                    break;
                case WatcherState.Cooldown: StopAgent(); break;
            }
            OnWatcherStateChanged?.Invoke(this, old, next);
            if (debugOverride || (profile != null && profile.DebugEnabled)) Debug.Log($"[Watcher] {name}: {old} -> {next}", this);
        }

        private void UpdateAggression(float dt)
        {
            float old = _aggression;
            float increase = profile != null ? profile.AggressionGainPerSecond / Mathf.Max(1f, profile.AggressionMax) : 0.04f;
            float decrease = profile != null ? profile.AggressionDecayPerSecond / Mathf.Max(1f, profile.AggressionMax) : 0.02f;
            bool pressured = perception.PlayerLookingAtWatcher || attention.AttentionLevel > (profile != null ? profile.AttentionMediumThreshold : 0.4f);
            float closeBonus = DistanceToPlayer < (profile != null ? profile.ApproachingDistance : 4.5f) ? 1.25f : 1f;
            _aggression = Mathf.Clamp01(_aggression + (pressured ? increase * closeBonus : -decrease) * dt);
            if (!Mathf.Approximately(old, _aggression)) OnAggressionChanged?.Invoke(this, _aggression);
        }

        private void HandleAttentionChanged(float value) => OnAttentionChanged?.Invoke(this, value);
        private void HandleAttentionBandChanged(WatcherAttentionBand band) => OnAttentionLevelChanged?.Invoke(this, band);

        private void TryCapture(PlayerContext player, float distance)
        {
            if (_captured || Time.time < _nextCapture || _state != WatcherState.Chasing) return;
            if (distance > (profile != null ? profile.CaptureRange : 1.4f)) return;
            if (!HasClearCaptureLine(player)) return;
            if (CaptureCondition != null && !CaptureCondition(this, player)) return;
            _captured = true;
            _nextCapture = Time.time + (profile != null ? profile.CaptureCooldown : 2f);
            OnWatcherPlayerCaught?.Invoke(this, player);
            if (player.Health != null) player.Health.Kill();
        }

        private void MoveTowards(Vector3 point, float speed)
        {
            if (profile == null || profile.UseNavMesh)
            {
                if (agent == null || !agent.enabled || !agent.isOnNavMesh) { StopAgent(); return; }
                agent.speed = Mathf.Max(0.05f, speed);
                if (!_hasDestination || Vector3.SqrMagnitude(_destination - point) > 1f)
                    SetDestination(point, speed);
                else if (agent.isStopped) agent.isStopped = false;
            }
            else
            {
                Vector3 next = Vector3.MoveTowards(transform.position, point, speed * Time.deltaTime);
                Vector3 delta = next - transform.position;
                if (delta.sqrMagnitude > 0.0001f && !Physics.CapsuleCast(transform.position + Vector3.up * 0.3f, transform.position + Vector3.up * 1.6f, 0.3f, delta.normalized, delta.magnitude, profile != null ? profile.ObstacleMask : ~0, QueryTriggerInteraction.Ignore))
                    transform.position = next;
            }
        }

        private bool SetDestination(Vector3 point, float speed)
        {
            if (agent == null || !agent.enabled || !agent.isOnNavMesh)
            {
                if (profile == null || profile.UseNavMesh) ReportMissingNavMesh();
                _hasDestination = false;
                return false;
            }
            if (!NavMesh.SamplePosition(point, out NavMeshHit hit, profile != null ? profile.NavMeshSampleRadius : 2f, NavMesh.AllAreas))
            { _hasDestination = false; return false; }
            if (!agent.CalculatePath(hit.position, _path) || _path.status != NavMeshPathStatus.PathComplete) { _hasDestination = false; return false; }
            agent.speed = Mathf.Max(0.05f, speed);
            agent.isStopped = false;
            _hasDestination = agent.SetDestination(hit.position);
            _destination = hit.position;
            return _hasDestination;
        }

        private void ReportMissingNavMesh()
        {
            if (_navMeshErrorLogged) return;
            Debug.LogError($"[{nameof(WatcherController)}] {name} requires an enabled NavMeshAgent placed on a baked/runtime-built NavMesh before activation.", this);
            _navMeshErrorLogged = true;
        }

        private bool FindStrategicDestination(PlayerContext player, out Vector3 point)
        {
            int attempts = profile != null ? profile.RepositionAttempts : 8;
            float desired = profile != null ? profile.RepositionDistance : 9f;
            for (int i = 0; i < attempts; i++)
            {
                Vector2 radial = UnityEngine.Random.insideUnitCircle.normalized * UnityEngine.Random.Range(desired * 0.7f, desired * 1.3f);
                Vector3 candidate = player.transform.position + new Vector3(radial.x, 0f, radial.y);
                if (Vector3.Distance(transform.position, candidate) < 3f || !IsValidNavPoint(candidate, out point)) continue;
                float playerDistance = Vector3.Distance(point, player.transform.position);
                if (playerDistance < (profile != null ? profile.MinimumDistance : 1.6f)) continue;
                Vector3 view = point - (player.Camera != null ? player.Camera.transform.position : player.transform.position);
                if (Vector3.Dot(player.Camera != null ? player.Camera.transform.forward : player.transform.forward, view.normalized) > 0.65f && !HasOcclusion(player, point)) continue;
                return true;
            }
            point = transform.position; return false;
        }

        private bool FindSearchDestination(Vector3 center, out Vector3 point)
        {
            int attempts = profile != null ? profile.RepositionAttempts : 8;
            for (int i = 0; i < attempts; i++)
            {
                Vector2 offset = UnityEngine.Random.insideUnitCircle * (profile != null ? profile.SearchRadius : 10f);
                if (IsValidNavPoint(center + new Vector3(offset.x, 0f, offset.y), out point)) return true;
            }
            point = center; return false;
        }

        private bool FindRetreatDestination(PlayerContext player, out Vector3 point)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - player.transform.position, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f) away = -transform.forward;
            Vector3 candidate = transform.position + away * (profile != null ? profile.RepositionDistance : 9f);
            return IsValidNavPoint(candidate, out point);
        }

        private bool IsValidNavPoint(Vector3 candidate, out Vector3 point)
        {
            if (agent != null && agent.enabled && agent.isOnNavMesh && NavMesh.SamplePosition(candidate, out NavMeshHit hit, profile != null ? profile.NavMeshSampleRadius : 2f, NavMesh.AllAreas) &&
                agent.CalculatePath(hit.position, _path) && _path.status == NavMeshPathStatus.PathComplete)
            { point = hit.position; return true; }
            point = candidate; return false;
        }

        private bool HasOcclusion(PlayerContext player, Vector3 point)
        {
            Vector3 origin = player.Camera != null ? player.Camera.transform.position : player.transform.position + Vector3.up;
            return Physics.Linecast(origin, point, profile != null ? profile.ObstacleMask : ~0, QueryTriggerInteraction.Ignore);
        }

        private bool HasClearCaptureLine(PlayerContext player)
        {
            Vector3 origin = eye != null ? eye.position : transform.position + Vector3.up;
            Vector3 target = player.transform.position + Vector3.up;
            Vector3 ray = target - origin;
            float distance = ray.magnitude;
            if (distance <= 0.01f) return true;
            int count = Physics.RaycastNonAlloc(origin, ray / distance, _captureHits, distance,
                profile != null ? profile.ObstacleMask : ~0, QueryTriggerInteraction.Ignore);
            Array.Sort(_captureHits, 0, count, CaptureHitComparer.Instance);
            for (int i = 0; i < count; i++)
            {
                Transform hit = _captureHits[i].transform;
                if (hit == transform || hit.IsChildOf(transform)) continue;
                return hit == player.transform || hit.IsChildOf(player.transform);
            }
            return false;
        }

        private sealed class CaptureHitComparer : System.Collections.Generic.IComparer<RaycastHit>
        {
            public static readonly CaptureHitComparer Instance = new CaptureHitComparer();
            public int Compare(RaycastHit a, RaycastHit b) => a.distance.CompareTo(b.distance);
        }

        private Vector3 PlayerSidePosition(PlayerContext player, float desiredDistance)
        {
            Vector3 away = Vector3.ProjectOnPlane(transform.position - player.transform.position, Vector3.up).normalized;
            if (away.sqrMagnitude < 0.01f) away = -player.transform.forward;
            return player.transform.position + away * desiredDistance;
        }

        private bool AgentArrived() => agent == null || !agent.enabled || !agent.isOnNavMesh || (!agent.pathPending && agent.remainingDistance <= Mathf.Max(0.2f, agent.stoppingDistance + 0.15f));
        private void StopAgent() { if (agent != null && agent.enabled && agent.isOnNavMesh) { agent.isStopped = true; agent.velocity = Vector3.zero; } _hasDestination = false; }

        private int _movingHash, _speedHash, _chasingHash, _aggressiveHash, _observingHash;
        private bool _hasMoving, _hasSpeed, _hasChasing, _hasAggressive, _hasObserving;
        private void CacheAnimatorParameters()
        {
            if (animator == null || profile == null) return;
            foreach (AnimatorControllerParameter p in animator.parameters)
            {
                if (p.name == profile.AnimatorMovingParameter) { _movingHash = Animator.StringToHash(p.name); _hasMoving = p.type == AnimatorControllerParameterType.Bool; }
                if (p.name == profile.AnimatorSpeedParameter) { _speedHash = Animator.StringToHash(p.name); _hasSpeed = p.type == AnimatorControllerParameterType.Float; }
                if (p.name == profile.AnimatorChasingParameter) { _chasingHash = Animator.StringToHash(p.name); _hasChasing = p.type == AnimatorControllerParameterType.Bool; }
                if (p.name == profile.AnimatorAggressiveParameter) { _aggressiveHash = Animator.StringToHash(p.name); _hasAggressive = p.type == AnimatorControllerParameterType.Bool; }
                if (p.name == profile.AnimatorObservingParameter) { _observingHash = Animator.StringToHash(p.name); _hasObserving = p.type == AnimatorControllerParameterType.Bool; }
            }
        }
        private void UpdateAnimator()
        {
            if (animator == null) return;
            float speed = agent != null && agent.enabled ? agent.velocity.magnitude : 0f;
            if (_hasMoving) animator.SetBool(_movingHash, speed > 0.05f);
            if (_hasSpeed) animator.SetFloat(_speedHash, speed);
            if (_hasChasing) animator.SetBool(_chasingHash, _state == WatcherState.Chasing);
            if (_hasAggressive) animator.SetBool(_aggressiveHash, _state == WatcherState.Aggressive || _state == WatcherState.Chasing);
            if (_hasObserving) animator.SetBool(_observingHash, _state == WatcherState.Observing || _state == WatcherState.Exposed);
        }

        private void OnDrawGizmosSelected()
        {
            if (!debugOverride && (profile == null || !profile.DebugEnabled)) return;
            float detectionRange = profile != null ? profile.DetectionRange : 18f;
            Gizmos.color = PlayerVisible ? Color.red : Color.yellow;
            Gizmos.DrawWireSphere(transform.position, detectionRange);
            Gizmos.color = Color.cyan;
            Gizmos.DrawWireSphere(transform.position, profile != null ? profile.StalkingDistance : 7f);
            if (perception != null && perception.HasMemory)
            {
                Gizmos.color = Color.magenta;
                Gizmos.DrawWireCube(perception.LastKnownPosition, Vector3.one * 0.35f);
                Gizmos.DrawLine(transform.position, perception.LastKnownPosition);
            }
            if (_hasDestination)
            {
                Gizmos.color = Color.green;
                Gizmos.DrawSphere(_destination, 0.18f);
                Gizmos.DrawLine(transform.position, _destination);
            }
            Transform visionOrigin = eye != null ? eye : transform;
            Vector3 forward = visionOrigin.forward;
            float range = profile != null ? profile.VisionRange : 14f;
            float halfAngle = (profile != null ? profile.VisionAngle : 100f) * 0.5f;
            Gizmos.color = PlayerLookingAtWatcher ? Color.red : Color.gray;
            Gizmos.DrawRay(visionOrigin.position, Quaternion.Euler(0f, -halfAngle, 0f) * forward * range);
            Gizmos.DrawRay(visionOrigin.position, Quaternion.Euler(0f, halfAngle, 0f) * forward * range);
        }
    }
}
