using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

namespace Bodycam.Gameplay
{
/// <summary>Keypad puzzle with configurable code; uses the generic code panel UI.</summary>
[DisallowMultipleComponent]
public sealed class CodePuzzle : MonoBehaviour, IInteractable, ISaveable
{
    [SerializeField] private string puzzleId = "code-01";
    [SerializeField] private string displayName = "Teclado numérico";
    [SerializeField] private string code = "1234";
    [SerializeField] private bool numericOnly = true;
    [SerializeField] private string objectiveId;
    [SerializeField] private UnityEvent onSolved = new UnityEvent();

    private bool _solved;
    private UniqueId _uniqueId;

    public string PuzzleId => string.IsNullOrWhiteSpace(puzzleId)
        ? (_uniqueId != null ? _uniqueId.Id : name)
        : puzzleId;
    public string DisplayName => displayName;
    public bool IsSolved => _solved;
    public string SaveId => "puzzle:code:" + PuzzleId;

    private void Awake() => _uniqueId = GetComponent<UniqueId>();
    private void OnEnable() => SaveManager.Register(this);
    private void OnDisable() => SaveManager.Unregister(this);

    public bool CanInteract(InteractionContext context) => !_solved;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        return new[]
        {
            new InteractionAction(InteractionType.Use, _solved ? "Resuelto" : "Introducir código", "E", !_solved)
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (_solved)
            return false;

        // The code panel expects an AccessLock; a tiny transient lock keeps the UI
        // generic while this puzzle owns the code and success callback.
        AccessLock lockComponent = GetComponent<AccessLock>();
        if (lockComponent == null)
            lockComponent = gameObject.AddComponent<AccessLock>();
        lockComponent.Configure(PuzzleId, AccessKind.NumericCode, code);

        CodeEntryRequest request = new CodeEntryRequest
        {
            Lock = lockComponent,
            Title = displayName,
            NumericOnly = numericOnly,
            OnSuccess = _ => Solve()
        };
        lockComponent.Unlock("panel de puzzle");
        lockComponent.Lock();
        GameplayEvents.RequestUi(GameplayPanel.CodePanel, displayName, "Introduce el código", request);
        return true;
    }

    public bool TrySubmit(string attempt)
    {
        if (_solved)
            return true;
        if (string.Equals(attempt, code, StringComparison.Ordinal))
        {
            Solve();
            return true;
        }
        GameplayEvents.Message("Código incorrecto");
        return false;
    }

    private void Solve()
    {
        if (_solved)
            return;
        _solved = true;
        onSolved?.Invoke();
        GameplayEvents.RaisePuzzleSolved(PuzzleId);
        GameplayEvents.Message(displayName + ": resuelto");
        GameplayEvents.RequestUi(GameplayPanel.None);
        if (!string.IsNullOrWhiteSpace(objectiveId))
            FindFirstObjectByType<ObjectiveManager>()?.Complete(objectiveId);
    }

    public void Configure(string id, string expectedCode)
    {
        puzzleId = id;
        code = expectedCode;
    }

    public string CaptureState() => JsonUtility.ToJson(new State { solved = _solved });
    public void RestoreState(string json)
    {
        State state = string.IsNullOrWhiteSpace(json) ? null : JsonUtility.FromJson<State>(json);
        if (state != null)
            _solved = state.solved;
    }

    [Serializable]
    private sealed class State
    {
        public bool solved;
    }
}}
