using UnityEngine;

namespace Bodycam.Gameplay
{
/// <summary>Generic radio/media device with an AudioSource and clip playback.</summary>
[DisallowMultipleComponent]
public sealed class PortableRadio : PortableDevice
{
    [Header("Playback")]
    [SerializeField] private AudioSource source;
    [SerializeField] private AudioClip clip;
    [SerializeField, Range(0f, 1f)] private float volume = 0.7f;

    protected override void Awake()
    {
        if (source == null)
            source = GetComponent<AudioSource>();
        if (source != null)
        {
            source.playOnAwake = false;
            source.loop = true;
            source.spatialBlend = 0f;
            source.clip = clip;
        }
        base.Awake();
    }

    protected override void ApplyState(bool on)
    {
        if (source == null)
            return;
        source.volume = volume;
        if (on && clip != null)
        {
            if (!source.isPlaying)
                source.Play();
        }
        else
        {
            source.Pause();
        }
    }
}}
