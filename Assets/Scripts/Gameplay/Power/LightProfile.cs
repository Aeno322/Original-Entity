using UnityEngine;

namespace Bodycam.Gameplay
{
[CreateAssetMenu(menuName = "Bodycam/Light Profile", fileName = "LightProfile")]
public sealed class LightProfile : ScriptableObject
{
    [Header("Intensity")]
    [SerializeField, Min(0f)] private float onIntensity = 2.2f;
    [SerializeField, Min(0f)] private float offIntensity;
    [SerializeField, Min(0f)] private float flickerIntensity = 0.35f;
    [SerializeField, Min(0.1f)] private float flickerSpeed = 9f;
    [SerializeField] private bool flickerWhenPowered;

    [Header("Colour")]
    [SerializeField] private Color onColor = new Color(1f, 0.94f, 0.82f);
    [SerializeField] private Color offColor = Color.black;

    [Header("Failure")]
    [SerializeField, Range(0f, 1f)] private float powerOnFlickerChance = 0.35f;

    public float OnIntensity => onIntensity;
    public float OffIntensity => offIntensity;
    public float FlickerIntensity => flickerIntensity;
    public float FlickerSpeed => flickerSpeed;
    public bool FlickerWhenPowered => flickerWhenPowered;
    public Color OnColor => onColor;
    public Color OffColor => offColor;
    public float PowerOnFlickerChance => powerOnFlickerChance;
}}
