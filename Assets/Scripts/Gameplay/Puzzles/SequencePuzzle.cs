using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Bodycam.Gameplay
{
/// <summary>
/// Ordered sequence puzzle. Buttons call Press(label); a valid prefix advances,
/// an invalid entry resets (configurable). Solved outcomes are exposed through a
/// UnityEvent, objective id and the global puzzle signal.
/// </summary>
[DisallowMultipleComponent]
public sealed class SequencePuzzle : MonoBehaviour, ISaveable
{
    [Header("Identity")]
    [SerializeField] private string puzzleId = "sequence-01";
    [SerializeField] private string displayName = "Mecanismo de secuencia";

    [Header("Sequence")]
    [SerializeField] private List<string> sequence = new List<string> { "A", "B", "C" };
    [SerializeField] private bool resetOnWrong = true;
    [SerializeField] private bool loopSequence;

    [Header("Rewards")]
    [SerializeField] private string objectiveId;
    [SerializeField] private UnityEvent onSolved = new UnityEvent();

    private int _index;
    private bool _solved;
    private UniqueId _uniqueId;

    public string PuzzleId => string.IsNullOrWhiteSpace(puzzleId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : puzzleId;
    public string DisplayName => displayName;
    public bool IsSolved => _solved;
    public int Progress => _index;
    public int Length => sequence.Count;
    public string SaveId => "puzzle:sequence:" + PuzzleId;

    public event Action<SequencePuzzle, bool> ProgressChanged;

    private void Awake() => _uniqueId = GetComponent<UniqueId>();
    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    public bool Press(string label)
    {
        if (_solved || sequence.Count == 0)
            return false;

        if (string.Equals(sequence[_index], label, StringComparison.OrdinalIgnoreCase))
        {
            _index++;
            if (_index >= sequence.Count)
            {
                if (loopSequence)
                    _index = 0;
                Solve();
            }
            ProgressChanged?.Invoke(this, true);
            return true;
        }

        if (resetOnWrong)
            _index = 0;
        GameplayEvents.Message("Secuencia incorrecta");
        ProgressChanged?.Invoke(this, false);
        return false;
    }

    public void ResetSequence()
    {
        _index = 0;
        _solved = false;
        ProgressChanged?.Invoke(this, false);
    }

    private void Solve()
    {
        if (_solved)
            return;
        _solved = true;
        onSolved?.Invoke();
        GameplayEvents.RaisePuzzleSolved(PuzzleId);
        GameplayEvents.Message(displayName + ": resuelto");
        if (!string.IsNullOrWhiteSpace(objectiveId))
        {
            ObjectiveManager manager = FindFirstObjectByType<ObjectiveManager>();
            manager?.Complete(objectiveId);
        }
    }

    public void Configure(string id, List<string> steps, string objective)
    {
        puzzleId = id;
        sequence = steps ?? new List<string>();
        objectiveId = objective;
    }

    public string CaptureState() => JsonUtility.ToJson(new State { index = _index, solved = _solved });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state == null)
            return;
        _index = state.index;
        _solved = state.solved;
    }

    [Serializable]
    private sealed class State
    {
        public int index;
        public bool solved;
    }
}}
