using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{

    /// <summary>
    /// Generic objective tracker with prerequisites, state transitions, signals and
    /// persistence. It contains no narrative content; all data comes from assets.
    /// </summary>
    [DefaultExecutionOrder(-25)]
    [DisallowMultipleComponent]
    public sealed class ObjectiveManager : MonoBehaviour, ISaveable
    {
        [Serializable]
        public sealed class RuntimeObjective
        {
            public ObjectiveDefinition definition;
            public ObjectiveState state = ObjectiveState.Inactive;
        }

        private const string SavePrefix = "objectives:";

        [SerializeField] private List<ObjectiveDefinition> definitions = new List<ObjectiveDefinition>();
        [SerializeField] private bool activateOnStart = true;
        [SerializeField] private string managerId = "main";

        private readonly List<RuntimeObjective> _objectives = new List<RuntimeObjective>();
        private UniqueId _uniqueId;

        public IReadOnlyList<RuntimeObjective> Objectives => _objectives;
        public string SaveId => _uniqueId != null ? SavePrefix + _uniqueId.Id : SavePrefix + managerId;

        public event Action<RuntimeObjective> ObjectiveChanged;

        private void Awake()
        {
            _uniqueId = GetComponent<UniqueId>();
            Rebuild();
        }

        private void OnEnable()
        {
            SaveManager.Register(this);
            GameplayEvents.ItemPickedUp += OnItemPickedUp;
            GameplayEvents.DoorStateChanged += OnDoorStateChanged;
            GameplayEvents.AlarmStateChanged += OnAlarm;
            GameplayEvents.ObjectiveStateChanged += OnExternalObjective;
            GameplayEvents.PuzzleSolved += OnPuzzleSolved;
            GameplayEvents.CircuitPowerChanged += OnCircuitPower;
        }

        private void OnDisable()
        {
            SaveManager.Unregister(this);
            GameplayEvents.ItemPickedUp -= OnItemPickedUp;
            GameplayEvents.DoorStateChanged -= OnDoorStateChanged;
            GameplayEvents.AlarmStateChanged -= OnAlarm;
            GameplayEvents.ObjectiveStateChanged -= OnExternalObjective;
            GameplayEvents.PuzzleSolved -= OnPuzzleSolved;
            GameplayEvents.CircuitPowerChanged -= OnCircuitPower;
        }

        private void Start()
        {
            if (activateOnStart)
                ActivateEligible();
        }

        public void Rebuild()
        {
            _objectives.Clear();
            for (int i = 0; i < definitions.Count; i++)
            {
                if (definitions[i] != null)
                    _objectives.Add(new RuntimeObjective { definition = definitions[i] });
            }
        }

        public void ActivateEligible()
        {
            for (int i = 0; i < _objectives.Count; i++)
            {
                RuntimeObjective objective = _objectives[i];
                if (objective.state == ObjectiveState.Inactive &&
                    objective.definition != null && objective.definition.AutoActivate &&
                    PrerequisitesMet(objective.definition))
                {
                    Activate(objective.definition.ObjectiveId);
                }
            }
        }

        public bool Activate(string objectiveId)
        {
            RuntimeObjective objective = Find(objectiveId);
            if (objective == null || objective.state != ObjectiveState.Inactive)
                return false;
            if (!PrerequisitesMet(objective.definition))
                return false;

            SetState(objective, ObjectiveState.Active);
            GameplayEvents.RaiseObjective(objectiveId, ObjectiveState.Active);
            return true;
        }

        public bool Complete(string objectiveId)
        {
            RuntimeObjective objective = Find(objectiveId);
            if (objective == null || objective.state == ObjectiveState.Completed)
                return false;

            SetState(objective, ObjectiveState.Completed);
            GameplayEvents.RaiseObjective(objectiveId, ObjectiveState.Completed);
            GameplayEvents.Message("Objetivo completado: " + objective.definition.Title);
            ActivateEligible();
            return true;
        }

        public bool Fail(string objectiveId)
        {
            RuntimeObjective objective = Find(objectiveId);
            if (objective == null || objective.state == ObjectiveState.Failed)
                return false;
            SetState(objective, ObjectiveState.Failed);
            GameplayEvents.RaiseObjective(objectiveId, ObjectiveState.Failed);
            return true;
        }

        public bool IsCompleted(string objectiveId)
        {
            RuntimeObjective objective = Find(objectiveId);
            return objective != null && objective.state == ObjectiveState.Completed;
        }

        public ObjectiveState GetState(string objectiveId)
        {
            RuntimeObjective objective = Find(objectiveId);
            return objective != null ? objective.state : ObjectiveState.Inactive;
        }

        public RuntimeObjective Find(string objectiveId)
        {
            for (int i = 0; i < _objectives.Count; i++)
            {
                if (string.Equals(_objectives[i].definition.ObjectiveId, objectiveId, StringComparison.Ordinal))
                    return _objectives[i];
            }
            return null;
        }

        private bool PrerequisitesMet(ObjectiveDefinition definition)
        {
            if (definition == null)
                return false;
            IReadOnlyList<string> prerequisites = definition.Prerequisites;
            for (int i = 0; i < prerequisites.Count; i++)
            {
                if (!IsCompleted(prerequisites[i]))
                    return false;
            }
            return true;
        }

        private void SetState(RuntimeObjective objective, ObjectiveState state)
        {
            objective.state = state;
            ObjectiveChanged?.Invoke(objective);
        }

        private void OnItemPickedUp(ItemEvent evt)
        {
            // Signal matching is data-driven: an objective whose completion signal
            // equals "pickup:<itemId>" completes automatically when that item is found.
            CompleteBySignal("pickup:" + evt.ItemId);
        }

        private void OnDoorStateChanged(DoorEvent evt)
        {
            CompleteBySignal("door:" + evt.DoorId + (evt.IsOpen ? ":open" : ":closed"));
        }

        private void OnAlarm(bool active)
        {
            CompleteBySignal(active ? "alarm:on" : "alarm:off");
        }

        private void OnExternalObjective(string objectiveId, ObjectiveState state)
        {
            if (state == ObjectiveState.Completed)
                Complete(objectiveId);
        }

        private void OnPuzzleSolved(string puzzleId)
        {
            CompleteBySignal("puzzle:" + puzzleId);
        }

        private void OnCircuitPower(string circuitId, bool powered)
        {
            CompleteBySignal("power:" + circuitId + (powered ? ":on" : ":off"));
        }

        public void CompleteBySignal(string signal)
        {
            if (string.IsNullOrWhiteSpace(signal))
                return;
            for (int i = 0; i < _objectives.Count; i++)
            {
                RuntimeObjective objective = _objectives[i];
                if (objective.definition != null && objective.definition.CompletionSignal == signal &&
                    objective.state == ObjectiveState.Active)
                {
                    Complete(objective.definition.ObjectiveId);
                }
            }
        }

        public void Configure(List<ObjectiveDefinition> objectiveDefinitions)
        {
            definitions = objectiveDefinitions ?? new List<ObjectiveDefinition>();
            Rebuild();
        }

        public string CaptureState()
        {
            State state = new State();
            for (int i = 0; i < _objectives.Count; i++)
            {
                state.ids.Add(_objectives[i].definition.ObjectiveId);
                state.states.Add((int)_objectives[i].state);
            }
            return JsonUtility.ToJson(state);
        }

        public void RestoreState(string json)
        {
            State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
            if (state == null)
                return;
            for (int i = 0; i < state.ids.Count && i < state.states.Count; i++)
            {
                RuntimeObjective objective = Find(state.ids[i]);
                if (objective != null)
                {
                    objective.state = (ObjectiveState)state.states[i];
                    ObjectiveChanged?.Invoke(objective);
                }
            }
        }

        [Serializable]
        private sealed class State
        {
            public List<string> ids = new List<string>();
            public List<int> states = new List<int>();
        }
    }

}
