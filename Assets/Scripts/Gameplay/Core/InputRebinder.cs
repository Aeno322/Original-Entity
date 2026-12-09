using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Bodycam.Player
{
    /// <summary>Tiny editor/runtime action rebinding helper.</summary>
    public static class InputRebinder
    {
        public static void Rebind(InputAction action, int bindingIndex, Action<bool> onComplete = null)
        {
            if (action == null)
                return;

            action.Disable();
            action.PerformInteractiveRebinding(bindingIndex)
                .WithCancelingThrough("<Keyboard>/escape")
                .OnComplete(operation =>
                {
                    operation.Dispose();
                    action.Enable();
                    onComplete?.Invoke(true);
                })
                .OnCancel(operation =>
                {
                    operation.Dispose();
                    action.Enable();
                    onComplete?.Invoke(false);
                })
                .Start();
        }

        public static void ResetAll(InputActionAsset asset)
        {
            asset?.RemoveAllBindingOverrides();
        }
    }
}
