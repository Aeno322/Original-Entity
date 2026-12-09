using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
[CreateAssetMenu(menuName = "Bodycam/Objective", fileName = "Objective")]
public sealed class ObjectiveDefinition : ScriptableObject
{
    [SerializeField] private string objectiveId;
    [SerializeField] private string title = "Objetivo";
    [TextArea(2, 4)] [SerializeField] private string description;
    [SerializeField] private bool autoActivate = true;
    [SerializeField] private bool optional;
    [SerializeField] private List<string> prerequisites = new List<string>();
    [SerializeField] private string completionSignal;

    public string ObjectiveId => string.IsNullOrWhiteSpace(objectiveId) ? name : objectiveId;
    public string Title => title;
    public string Description => description;
    public bool AutoActivate => autoActivate;
    public bool Optional => optional;
    public IReadOnlyList<string> Prerequisites => prerequisites;
    public string CompletionSignal => completionSignal;

    public void Configure(string id, string label, string text)
    {
        objectiveId = id;
        title = label;
        description = text;
    }
}}
