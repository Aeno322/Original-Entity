using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
    public struct DamageInfo
    {
        public float Amount;
        public GameObject Source;
        public string DamageType;
        public Vector3 Point;

        public DamageInfo(float amount, GameObject source = null, string damageType = "generic", Vector3 point = default)
        {
            Amount = amount;
            Source = source;
            DamageType = damageType;
            Point = point;
        }
    }

    public interface IDamageable
    {
        bool IsAlive { get; }
        float CurrentHealth { get; }
        float MaxHealth { get; }
        void ApplyDamage(DamageInfo info);
        void Heal(float amount);
    }

    public interface IPowerConsumer
    {
        string ConsumerId { get; }
        bool IsPowered { get; }
        void SetPowered(bool powered);
    }

    public interface ISaveable
    {
        string SaveId { get; }
        string CaptureState();
        void RestoreState(string json);
    }

    public interface IInteractable
    {
        string DisplayName { get; }
        bool CanInteract(InteractionContext context);
        IReadOnlyList<InteractionAction> GetActions(InteractionContext context);
        bool Interact(InteractionContext context, InteractionType type);
    }

    public enum InteractionType
    {
        Use,
        PickUp,
        Drop,
        Examine,
        Open,
        Close,
        Activate,
        Deactivate,
        Insert,
        Extract,
        Push,
        Drag,
        Read,
        Inspect,
        Custom
    }

    public struct InteractionAction
    {
        public InteractionType Type;
        public string Label;
        public string InputHint;
        public bool Enabled;
        public string DisabledReason;

        public InteractionAction(InteractionType type, string label, string inputHint = "E",
            bool enabled = true, string disabledReason = null)
        {
            Type = type;
            Label = label;
            InputHint = inputHint;
            Enabled = enabled;
            DisabledReason = disabledReason;
        }
    }

    public sealed class InteractionContext
    {
        public GameObject Actor;
        public Camera Camera;
        public Inventory Inventory;
        public EquipmentController Equipment;
        public PlayerHealth Health;
        public PlayerHiding Hiding;
        public Vector3 RayOrigin;
        public Vector3 RayDirection;
        public float Distance;

        public static InteractionContext FromPlayer(PlayerContext player, Ray ray, float distance)
        {
            if (player == null)
                return null;

            return new InteractionContext
            {
                Actor = player.gameObject,
                Camera = player.Camera,
                Inventory = player.Inventory,
                Equipment = player.Equipment,
                Health = player.Health,
                Hiding = player.Hiding,
                RayOrigin = ray.origin,
                RayDirection = ray.direction,
                Distance = distance
            };
        }
    }

    public interface IInteractionCondition
    {
        bool Evaluate(InteractionContext context, out string failureReason);
    }

    public interface IUsableItem
    {
        void UseItem(PlayerContext player);
    }

    public interface IReloadableDevice
    {
        bool Reload(PlayerContext player);
    }

    public interface IInventoryProvider
    {
        Inventory Inventory { get; }
    }

    public interface IWatcherDoor
    {
        bool IsOpen { get; }
        bool IsLocked { get; }
        Vector3 DoorWorldPosition { get; }
        bool TryOpenByEntity(Vector3 entityPosition);
        void PlayEntityBang();
    }
}
