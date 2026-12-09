using Bodycam.Player;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Gameplay
{
/// <summary>Quick save/load hotkeys for the validation lab (F5/F9).</summary>
[DefaultExecutionOrder(-10)]
[DisallowMultipleComponent]
public sealed class SaveHotkeys : MonoBehaviour
{
    [SerializeField] private bool enableHotkeys = true;
    [SerializeField] private Key saveKey = Key.F5;
    [SerializeField] private Key loadKey = Key.F9;

    private void Update()
    {
        if (!enableHotkeys || Keyboard.current == null)
            return;
        if (Keyboard.current[saveKey].wasPressedThisFrame)
            SaveManager.Save(0);
        if (Keyboard.current[loadKey].wasPressedThisFrame)
            SaveManager.Load(0);
    }
}}
