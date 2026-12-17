using UnityEngine;

namespace Bodycam.Gameplay
{
    /// <summary>
    /// Configuration asset for ENTITY 01 — THE WATCHER. Centralizes every
    /// behaviour parameter so it can be tuned from the Inspector without
    /// touching code. Create one via the context menu (Right-click ▸ Create ▸
    /// Bodycam ▸ Watcher Profile).
    /// </summary>
    [CreateAssetMenu(menuName = "Bodycam/Watcher Profile", fileName = "WatcherProfile")]
    public sealed class WatcherProfile : ScriptableObject
    {
        [Header("Identity")]
        [SerializeField] private string entityId = "watcher_01";
        public string EntityId => entityId;

        [Header("Movement speeds (m/s)")]
        [SerializeField, Min(0.01f)] private float observationSpeed = 0.8f;
        [SerializeField, Min(0.01f)] private float stalkingSpeed = 1.2f;
        [SerializeField, Min(0.01f)] private float approachingSpeed = 1.0f;
        [SerializeField, Min(0.01f)] private float chasingSpeed = 3.8f;
        [SerializeField, Min(0.01f)] private float retreatSpeed = 2.4f;

        [Header("Detection ranges")]
        [SerializeField, Min(0.5f)] private float detectionRange = 18f;
        [SerializeField, Min(0.5f)] private float visionRange = 14f;
        [SerializeField, Min(0.5f)] private float chaseRange = 22f;
        [SerializeField, Min(0.5f)] private float searchRadius = 10f;

        [Header("Distances")]
        [SerializeField, Min(0.1f)] private float stalkingDistance = 7f;
        [SerializeField, Min(0.1f)] private float approachingDistance = 4.5f;
        [SerializeField, Min(0.1f)] private float minimumDistance = 1.6f;
        [SerializeField, Min(0.1f)] private float repositionDistance = 9f;
        [SerializeField, Min(0.1f)] private float captureRange = 1.4f;

        [Header("Vision")]
        [SerializeField, Range(10f, 360f)] private float visionAngle = 100f;
        [SerializeField] private LayerMask obstacleMask = ~0;
        [SerializeField, Min(0.05f)] private float perceptionScanInterval = 0.12f;
        [SerializeField, Min(0.05f)] private float attentionScanInterval = 0.05f;

        [Header("Aggression")]
        [SerializeField, Min(0f)] private float aggressionGainPerSecond = 4f;
        [SerializeField, Min(0f)] private float aggressionDecayPerSecond = 2f;
        [SerializeField, Min(0f)] private float aggressionMax = 100f;
        [SerializeField, Min(0f)] private float aggressionChaseThreshold = 65f;

        [Header("Timers (seconds)")]
        [SerializeField, Min(0.1f)] private float observeDuration = 5f;
        [SerializeField, Min(0.1f)] private float stalkDuration = 8f;
        [SerializeField, Min(0.1f)] private float approachDuration = 6f;
        [SerializeField, Min(0.1f)] private float exposedDuration = 3f;
        [SerializeField, Min(0.1f)] private float aggressiveDuration = 4f;
        [SerializeField, Min(0.1f)] private float chaseDuration = 15f;
        [SerializeField, Min(0.1f)] private float lostTargetDuration = 6f;
        [SerializeField, Min(0.1f)] private float searchDuration = 12f;
        [SerializeField, Min(0.1f)] private float retreatingDuration = 8f;
        [SerializeField, Min(0.1f)] private float cooldownDuration = 10f;
        [SerializeField, Min(0.1f)] private float repositionInterval = 6f;
        [SerializeField, Min(0.1f)] private float chaseRepathInterval = 0.25f;

        [Header("Navigation")]
        [SerializeField] private bool useNavMesh = true;
        [SerializeField, Min(0.05f)] private float navMeshSampleRadius = 2f;
        [SerializeField, Min(1)] private int repositionAttempts = 8;

        [Header("Lighting influence")]
        [SerializeField, Range(0f, 2f)] private float brightEnvironmentThreshold = 0.35f;
        [SerializeField, Range(0f, 2f)] private float lightVisibilityMultiplier = 1.3f;
        [SerializeField, Range(0f, 2f)] private float darknessVisibilityMultiplier = 0.6f;

        [Header("Sounds")]
        [SerializeField, Min(0f)] private float noiseInvestigationRadius = 12f;

        [Header("Player attention (normalized 0..1)")]
        [SerializeField, Min(0.1f)] private float minimumObservationDistance = 1.25f;
        [SerializeField, Min(0.1f)] private float maximumObservationDistance = 24f;
        [SerializeField, Range(1f, 89f)] private float directStareHalfAngle = 18f;
        [SerializeField, Range(10f, 89f)] private float peripheralHalfAngle = 55f;
        [SerializeField, Range(0f, 1f)] private float attentionIncreaseRate = 0.22f;
        [SerializeField, Range(0f, 1f)] private float peripheralAttentionRate = 0.035f;
        [SerializeField, Range(0f, 1f)] private float peripheralAttentionCap = 0.38f;
        [SerializeField, Range(0f, 1f)] private float peripheralAttentionDecayRate = 0.02f;
        [SerializeField, Range(0f, 1f)] private float attentionDecreaseRate = 0.055f;
        [SerializeField, Range(0f, 1f)] private float attentionLowThreshold = 0.15f;
        [SerializeField, Range(0f, 1f)] private float attentionMediumThreshold = 0.4f;
        [SerializeField, Range(0f, 1f)] private float attentionHighThreshold = 0.7f;
        [SerializeField, Range(0f, 1f)] private float attentionCriticalThreshold = 0.9f;

        [Header("Gaze movement & flashlight modifiers")]
        [SerializeField, Min(0.1f)] private float backTurnedSpeedMultiplier = 1.5f;
        [SerializeField, Min(0.1f)] private float peripheralSpeedMultiplier = 0.65f;
        [SerializeField, Min(1f)] private float flashlightBeamAttentionMultiplier = 1.25f;
        [SerializeField, Min(0f)] private float flashlightBeamAggressionPerSecond = 2.5f;
        [SerializeField, Range(5f, 89f)] private float flashlightConeHalfAngle = 27.5f;
        [SerializeField, Min(1f)] private float flashlightBeamRange = 14f;
        [SerializeField, Min(1f)] private float closetFlashlightDetectRange = 8f;

        [Header("Closet inspection climax")]
        [SerializeField, Min(0.5f)] private float inspectClosetDuration = 5.5f;
        [SerializeField, Min(1f)] private float inspectClosetSearchRange = 10f;
        [SerializeField, Min(0.5f)] private float inspectClosetTriggerDistance = 4.5f;
        [SerializeField, Range(0f, 1f)] private float inspectClosetNoiseExposeThreshold = 0.30f;

        [SerializeField, Min(0.1f)] private float acceleration = 8f;
        [SerializeField, Min(0.1f)] private float stoppingDistance = 0.5f;
        [SerializeField, Min(0.1f)] private float captureCooldown = 2f;
        [SerializeField, Min(0.1f)] private float activationRange = 20f;
        [SerializeField, Min(0.1f)] private float minimumNoiseLoudness = 0.15f;

        [Header("Animator parameters")]
        [SerializeField] private string animatorMovingParameter = "IsMoving";
        [SerializeField] private string animatorSpeedParameter = "MovementSpeed";
        [SerializeField] private string animatorChasingParameter = "IsChasing";
        [SerializeField] private string animatorAggressiveParameter = "IsAggressive";
        [SerializeField] private string animatorObservingParameter = "IsObserving";
        [SerializeField] private string animatorExposedParameter = "IsExposed";
        [SerializeField] private string animatorSearchingParameter = "IsSearching";
        [SerializeField] private string animatorInspectingClosetParameter = "IsInspectingCloset";
        [SerializeField] private string animatorRetreatingParameter = "IsRetreating";
        [SerializeField] private string animatorAttackTriggerParameter = "AttackTrigger";
        [SerializeField] private string animatorTwitchTriggerParameter = "TwitchTrigger";
        [SerializeField] private bool debug;

        public float ObservationSpeed => observationSpeed;
        public float StalkingSpeed => stalkingSpeed;
        public float ApproachingSpeed => approachingSpeed;
        public float ChasingSpeed => chasingSpeed;
        public float RetreatSpeed => retreatSpeed;
        public float DetectionRange => detectionRange;
        public float VisionRange => visionRange;
        public float ChaseRange => chaseRange;
        public float SearchRadius => searchRadius;
        public float StalkingDistance => stalkingDistance;
        public float ApproachingDistance => approachingDistance;
        public float MinimumDistance => minimumDistance;
        public float RepositionDistance => repositionDistance;
        public float CaptureRange => captureRange;
        public float VisionAngle => visionAngle;
        public LayerMask ObstacleMask => obstacleMask;
        public float PerceptionScanInterval => perceptionScanInterval;
        public float AttentionScanInterval => attentionScanInterval;
        public float AggressionGainPerSecond => aggressionGainPerSecond;
        public float AggressionDecayPerSecond => aggressionDecayPerSecond;
        public float AggressionMax => aggressionMax;
        public float AggressionChaseThreshold => aggressionChaseThreshold;
        public float ObserveDuration => observeDuration;
        public float StalkDuration => stalkDuration;
        public float ApproachDuration => approachDuration;
        public float ExposedDuration => exposedDuration;
        public float AggressiveDuration => aggressiveDuration;
        public float ChaseDuration => chaseDuration;
        public float LostTargetDuration => lostTargetDuration;
        public float SearchDuration => searchDuration;
        public float RetreatingDuration => retreatingDuration;
        public float CooldownDuration => cooldownDuration;
        public float RepositionInterval => repositionInterval;
        public float ChaseRepathInterval => chaseRepathInterval;
        public bool UseNavMesh => useNavMesh;
        public float NavMeshSampleRadius => navMeshSampleRadius;
        public int RepositionAttempts => repositionAttempts;
        public float BrightEnvironmentThreshold => brightEnvironmentThreshold;
        public float LightVisibilityMultiplier => lightVisibilityMultiplier;
        public float DarknessVisibilityMultiplier => darknessVisibilityMultiplier;
        public float NoiseInvestigationRadius => noiseInvestigationRadius;
        public float MinimumObservationDistance => minimumObservationDistance;
        public float MaximumObservationDistance => maximumObservationDistance;
        public float DirectStareHalfAngle => directStareHalfAngle;
        public float PeripheralHalfAngle => peripheralHalfAngle;
        public float AttentionIncreaseRate => attentionIncreaseRate;
        public float PeripheralAttentionRate => peripheralAttentionRate;
        public float PeripheralAttentionCap => peripheralAttentionCap;
        public float PeripheralAttentionDecayRate => peripheralAttentionDecayRate;
        public float AttentionDecreaseRate => attentionDecreaseRate;
        public float AttentionLowThreshold => attentionLowThreshold;
        public float AttentionMediumThreshold => attentionMediumThreshold;
        public float AttentionHighThreshold => attentionHighThreshold;
        public float AttentionCriticalThreshold => attentionCriticalThreshold;
        public float BackTurnedSpeedMultiplier => backTurnedSpeedMultiplier;
        public float PeripheralSpeedMultiplier => peripheralSpeedMultiplier;
        public float FlashlightBeamAttentionMultiplier => flashlightBeamAttentionMultiplier;
        public float FlashlightBeamAggressionPerSecond => flashlightBeamAggressionPerSecond;
        public float FlashlightConeHalfAngle => flashlightConeHalfAngle;
        public float FlashlightBeamRange => flashlightBeamRange;
        public float ClosetFlashlightDetectRange => closetFlashlightDetectRange;
        public float InspectClosetDuration => inspectClosetDuration;
        public float InspectClosetSearchRange => inspectClosetSearchRange;
        public float InspectClosetTriggerDistance => inspectClosetTriggerDistance;
        public float InspectClosetNoiseExposeThreshold => inspectClosetNoiseExposeThreshold;
        public float Acceleration => acceleration;
        public float StoppingDistance => stoppingDistance;
        public float CaptureCooldown => captureCooldown;
        public float ActivationRange => activationRange;
        public float MinimumNoiseLoudness => minimumNoiseLoudness;
        public string AnimatorMovingParameter => animatorMovingParameter;
        public string AnimatorSpeedParameter => animatorSpeedParameter;
        public string AnimatorChasingParameter => animatorChasingParameter;
        public string AnimatorAggressiveParameter => animatorAggressiveParameter;
        public string AnimatorObservingParameter => animatorObservingParameter;
        public string AnimatorExposedParameter => animatorExposedParameter;
        public string AnimatorSearchingParameter => animatorSearchingParameter;
        public string AnimatorInspectingClosetParameter => animatorInspectingClosetParameter;
        public string AnimatorRetreatingParameter => animatorRetreatingParameter;
        public string AnimatorAttackTriggerParameter => animatorAttackTriggerParameter;
        public string AnimatorTwitchTriggerParameter => animatorTwitchTriggerParameter;
        public bool DebugEnabled => debug;
    }
}
