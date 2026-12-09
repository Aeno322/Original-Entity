using System;
using System.Collections.Generic;
using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>World audio log with play/pause/stop/restart/volume controls.</summary>
[DisallowMultipleComponent]
public sealed class AudioLogPlayer : MonoBehaviour, IInteractable
{
    [SerializeField] private string displayName = "Grabadora";
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip clip;
    [TextArea(2, 6)] [SerializeField] private string transcript;

    private bool _paused;

    public string DisplayName => displayName;
    public bool IsPlaying => source != null && source.isPlaying;

    private void Awake()
    {
        if (source == null)
            source = GetComponent<AudioSource>();
        if (source != null)
        {
            source.playOnAwake = false;
            source.clip = clip;
            source.spatialBlend = 1f;
        }
    }

    public bool CanInteract(InteractionContext context) => source != null && clip != null;

    public IReadOnlyList<InteractionAction> GetActions(InteractionContext context)
    {
        if (IsPlaying)
        {
            return new[]
            {
                new InteractionAction(InteractionType.Deactivate, "Pausar", "E"),
                new InteractionAction(InteractionType.Custom, "Detener", "X")
            };
        }
        return new[]
        {
            new InteractionAction(InteractionType.Activate, _paused ? "Reanudar" : "Reproducir", "E"),
            new InteractionAction(InteractionType.Custom, "Reiniciar", "X")
        };
    }

    public bool Interact(InteractionContext context, InteractionType type)
    {
        if (source == null || clip == null)
            return false;

        switch (type)
        {
            case InteractionType.Activate:
                if (_paused)
                {
                    source.UnPause();
                    _paused = false;
                }
                else
                {
                    source.clip = clip;
                    source.Play();
                }
                if (!string.IsNullOrWhiteSpace(transcript))
                    GameplayEvents.Message(transcript);
                return true;
            case InteractionType.Deactivate:
                source.Pause();
                _paused = true;
                return true;
            case InteractionType.Custom:
                source.Stop();
                _paused = false;
                return true;
            default:
                return false;
        }
    }

    public void SetVolume(float volume)
    {
        if (source != null)
            source.volume = Mathf.Clamp01(volume);
    }
}}
