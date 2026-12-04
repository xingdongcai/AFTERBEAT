using System;
using System.Collections.Generic;
using UnityEngine.InputSystem;

namespace MidnightMusicRoom
{
    /// <summary>Owns the duel's actual bindings and the labels shown by its HUD.</summary>
    internal sealed class WuxiaInput : IDisposable
    {
        readonly InputActionMap map = new("Wuxia Duel");
        internal InputAction Move { get; }
        internal InputAction Run { get; }
        internal InputAction Light { get; }
        internal InputAction Heavy { get; }
        internal InputAction Guard { get; }
        internal InputAction Dodge { get; }
        internal InputAction Pause { get; }
        internal InputAction Restart { get; }

        internal WuxiaInput()
        {
            Move = map.AddAction("Move", InputActionType.Value, expectedControlLayout: "Vector2");
            Move.AddCompositeBinding("2DVector")
                .With("Up", "<Keyboard>/w")
                .With("Down", "<Keyboard>/s")
                .With("Left", "<Keyboard>/a")
                .With("Right", "<Keyboard>/d");
            Run = map.AddAction("Run", InputActionType.Button, "<Keyboard>/leftCtrl");
            Light = map.AddAction("Light", InputActionType.Button, "<Keyboard>/j");
            Light.AddBinding("<Mouse>/leftButton");
            Heavy = map.AddAction("Heavy", InputActionType.Button, "<Keyboard>/k");
            Heavy.AddBinding("<Mouse>/rightButton");
            Guard = map.AddAction("Guard", InputActionType.Button, "<Keyboard>/l");
            Guard.AddBinding("<Keyboard>/leftShift");
            Dodge = map.AddAction("Dodge", InputActionType.Button, "<Keyboard>/space");
            Pause = map.AddAction("Pause", InputActionType.Button, "<Keyboard>/escape");
            Restart = map.AddAction("Restart", InputActionType.Button, "<Keyboard>/r");
        }

        internal void Enable() => map.Enable();
        internal void Disable() => map.Disable();
        public void Dispose() => map.Dispose();

        internal string Hint(string actionId)
        {
            if (string.IsNullOrWhiteSpace(actionId)) return string.Empty;
            foreach (var action in map.actions)
                if (string.Equals(action.name, actionId, StringComparison.OrdinalIgnoreCase)) return Hint(action);
            return string.Empty;
        }

        internal static string Hint(InputAction action)
        {
            var labels = new List<string>();
            foreach (var binding in action.bindings)
            {
                if (binding.isComposite) continue;
                string path = binding.effectivePath;
                if (string.IsNullOrEmpty(path)) continue;
                string control = path.Substring(path.LastIndexOf('/') + 1);
                string label = control switch
                {
                    "leftButton" => "左键",
                    "rightButton" => "右键",
                    "space" => "空格",
                    "escape" => "Esc",
                    "leftShift" => "左 Shift",
                    "leftCtrl" => "Ctrl",
                    _ => InputControlPath.ToHumanReadableString(path,
                        InputControlPath.HumanReadableStringOptions.OmitDevice)
                };
                if (!labels.Contains(label)) labels.Add(label);
            }
            return string.Join(" / ", labels);
        }
    }
}
