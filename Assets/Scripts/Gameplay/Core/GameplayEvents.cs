using System;
using UnityEngine;

namespace Bodycam.Gameplay
{
    public enum GameplayPanel
    {
        None,
        Inventory,
        Examine,
        Computer,
        Cctv,
        CodePanel,
        Pause,
        GameOver,
        Victory
    }

    public readonly struct ItemEvent
    {
        public readonly string ItemId;
        public readonly string DisplayName;
        public readonly int Quantity;
        public readonly GameObject WorldObject;

        public ItemEvent(string itemId, string displayName, int quantity, GameObject worldObject)
        {
            ItemId = itemId;
            DisplayName = displayName;
            Quantity = quantity;
            WorldObject = worldObject;
        }
    }

    public readonly struct DoorEvent
    {
        public readonly string DoorId;
        public readonly bool IsOpen;
        public readonly bool IsLocked;

        public DoorEvent(string doorId, bool isOpen, bool isLocked)
        {
            DoorId = doorId;
            IsOpen = isOpen;
            IsLocked = isLocked;
        }
    }

    public readonly struct NoiseEvent
    {
        public readonly Vector3 Position;
        public readonly float Loudness;
        public readonly GameObject Source;

        public NoiseEvent(Vector3 position, float loudness, GameObject source)
        {
            Position = position;
            Loudness = loudness;
            Source = source;
        }
    }

    /// <summary>
    /// Technical fact published when a section loses/restores power or when a
    /// specific generator shuts down/restarts. AI or narrative systems can
    /// subscribe without creating hard references to power components.
    /// </summary>
    public readonly struct PowerSectionEvent
    {
        public readonly string SectionId;
        public readonly string GeneratorId;
        public readonly Vector3 Position;
        public readonly GeneratorShutdownReason Reason;

        public PowerSectionEvent(string sectionId, string generatorId, Vector3 position,
            GeneratorShutdownReason reason = GeneratorShutdownReason.External)
        {
            SectionId = sectionId;
            GeneratorId = generatorId;
            Position = position;
            Reason = reason;
        }
    }

    public readonly struct UiRequest
    {        public readonly GameplayPanel Panel;
        public readonly string Title;
        public readonly string Body;
        public readonly object Payload;

        public UiRequest(GameplayPanel panel, string title, string body, object payload = null)
        {
            Panel = panel;
            Title = title;
            Body = body;
            Payload = payload;
        }
    }

    public enum ObjectiveState
    {
        Inactive,
        Active,
        Completed,
        Failed
    }

    public readonly struct InteractionPrompt
    {
        public readonly string DisplayName;
        public readonly string ActionLabel;
        public readonly string InputHint;
        public readonly bool Enabled;
        public readonly string DisabledReason;
        public readonly bool HasSecondary;
        public readonly string SecondaryLabel;

        public InteractionPrompt(string displayName, string actionLabel, string inputHint, bool enabled,
            string disabledReason, bool hasSecondary, string secondaryLabel)
        {
            DisplayName = displayName;
            ActionLabel = actionLabel;
            InputHint = inputHint;
            Enabled = enabled;
            DisabledReason = disabledReason;
            HasSecondary = hasSecondary;
            SecondaryLabel = secondaryLabel;
        }
    }

    /// <summary>
    /// Decoupled, static event hub. Modules publish technical facts and other
    /// modules subscribe. No gameplay system needs a direct reference to another.
    /// Handlers must unsubscribe in OnDisable to avoid leaks across scene loads.
    /// </summary>
    public static class GameplayEvents
    {
        public static event Action<ItemEvent> ItemPickedUp;
        public static event Action<ItemEvent> ItemDropped;
        public static event Action<ItemEvent> ItemExamined;
        public static event Action<string, bool> InteractionTargetChanged;
        public static event Action<InteractionPrompt> InteractionPromptChanged;
        public static event Action<DoorEvent> DoorStateChanged;
        public static event Action<string, string> AccessDenied;
        public static event Action<string, bool> CircuitPowerChanged;
        public static event Action<string, bool> DevicePowerChanged;
        public static event Action<string> SensorTriggered;
        public static event Action<bool> AlarmStateChanged;
        public static event Action<string, bool> LockStateChanged;
        public static event Action<NoiseEvent> NoiseEmitted;
        public static event Action<string, ObjectiveState> ObjectiveStateChanged;
        public static event Action<float> CameraShakeRequested;
        public static event Action<bool> PlayerHiddenChanged;
        public static event Action<float, float> PlayerHealthChanged;
        public static event Action<float, float> PlayerStaminaChanged;
        public static event Action PlayerDied;
        public static event Action<string> MessageRequested;
        public static event Action<UiRequest> UiRequested;
        public static event Action<string, bool> HideSpotUsed;
        public static event Action<string> SaveCompleted;
        public static event Action<string> SaveFailed;
        public static event Action GameLoaded;
        public static event Action<string> PuzzleSolved;
        public static event Action<string, Vector3> EntityDetectedPlayer;
        public static event Action<PowerSectionEvent> OnPowerLost;
        public static event Action<PowerSectionEvent> OnPowerRestored;
        public static event Action<PowerSectionEvent> OnGeneratorShutdown;
        public static event Action<PowerSectionEvent> OnGeneratorRestarted;

        public static void RaiseItemPickedUp(string itemId, string displayName, int quantity, GameObject worldObject) =>
            ItemPickedUp?.Invoke(new ItemEvent(itemId, displayName, quantity, worldObject));

        public static void RaiseItemDropped(string itemId, string displayName, int quantity, GameObject worldObject) =>
            ItemDropped?.Invoke(new ItemEvent(itemId, displayName, quantity, worldObject));

        public static void RaiseItemExamined(string itemId, string displayName) =>
            ItemExamined?.Invoke(new ItemEvent(itemId, displayName, 1, null));

        public static void RaiseInteractionTarget(string displayName, bool hasTarget) =>
            InteractionTargetChanged?.Invoke(displayName, hasTarget);

        public static void RaiseInteractionPrompt(InteractionPrompt prompt) =>
            InteractionPromptChanged?.Invoke(prompt);

        public static void RaiseDoorState(string doorId, bool isOpen, bool isLocked) =>
            DoorStateChanged?.Invoke(new DoorEvent(doorId, isOpen, isLocked));

        public static void RaiseAccessDenied(string targetId, string reason) =>
            AccessDenied?.Invoke(targetId, reason);

        public static void RaiseCircuitPower(string circuitId, bool powered) =>
            CircuitPowerChanged?.Invoke(circuitId, powered);

        public static void RaiseDevicePower(string deviceId, bool powered) =>
            DevicePowerChanged?.Invoke(deviceId, powered);

        public static void RaiseSensor(string sensorId) => SensorTriggered?.Invoke(sensorId);

        public static void RaiseAlarm(bool active) => AlarmStateChanged?.Invoke(active);

        public static void RaiseLockState(string lockId, bool locked) => LockStateChanged?.Invoke(lockId, locked);

        public static void RaiseNoise(Vector3 position, float loudness, GameObject source) =>
            NoiseEmitted?.Invoke(new NoiseEvent(position, loudness, source));

        public static void RaiseObjective(string objectiveId, ObjectiveState state) =>
            ObjectiveStateChanged?.Invoke(objectiveId, state);

        public static void RequestShake(float trauma)
        {
            if (trauma > 0f)
                CameraShakeRequested?.Invoke(Mathf.Clamp01(trauma));
        }

        public static void RaisePlayerHidden(bool hidden) => PlayerHiddenChanged?.Invoke(hidden);

        public static void RaisePlayerHealth(float current, float max) =>
            PlayerHealthChanged?.Invoke(current, Mathf.Max(0.0001f, max));

        public static void RaisePlayerStamina(float current, float max) =>
            PlayerStaminaChanged?.Invoke(current, Mathf.Max(0.0001f, max));

        public static void RaisePlayerDied() => PlayerDied?.Invoke();

        public static void Message(string message)
        {
            if (!string.IsNullOrWhiteSpace(message))
                MessageRequested?.Invoke(message);
        }

        public static void RequestUi(GameplayPanel panel, string title = null, string body = null, object payload = null) =>
            UiRequested?.Invoke(new UiRequest(panel, title, body, payload));

        public static void RaiseHideSpot(string spotId, bool occupied) => HideSpotUsed?.Invoke(spotId, occupied);

        public static void RaiseSaveCompleted(string path) => SaveCompleted?.Invoke(path);
        public static void RaiseSaveFailed(string reason) => SaveFailed?.Invoke(reason);
        public static void RaiseGameLoaded() => GameLoaded?.Invoke();
        public static void RaisePuzzleSolved(string puzzleId) => PuzzleSolved?.Invoke(puzzleId);
        public static void RaiseEntityDetected(string entityId, Vector3 position) =>
            EntityDetectedPlayer?.Invoke(entityId, position);
        public static void RaiseOnPowerLost(PowerSectionEvent evt) => OnPowerLost?.Invoke(evt);
        public static void RaiseOnPowerRestored(PowerSectionEvent evt) => OnPowerRestored?.Invoke(evt);
        public static void RaiseOnGeneratorShutdown(PowerSectionEvent evt) => OnGeneratorShutdown?.Invoke(evt);
        public static void RaiseOnGeneratorRestarted(PowerSectionEvent evt) => OnGeneratorRestarted?.Invoke(evt);
    }
}
