using System;
using System.Collections.Generic;
using System.Windows.Input;

namespace ArcangelPos.Services
{
    public class HotkeyAction
    {
        public string Name { get; set; }
        public Key Key { get; set; }
        public ModifierKeys Modifiers { get; set; }
        public Action Callback { get; set; }
    }

    public class HotkeyManager
    {
        private static readonly List<HotkeyAction> _hotkeys = new List<HotkeyAction>();

        public static void Register(string name, Key key, ModifierKeys modifiers, Action callback)
        {
            _hotkeys.Add(new HotkeyAction { Name = name, Key = key, Modifiers = modifiers, Callback = callback });
        }

        public static void ProcessKeyDown(KeyEventArgs e)
        {
            Key key = (e.Key == Key.System) ? e.SystemKey : e.Key;

            foreach (var hk in _hotkeys)
            {
                if (key == hk.Key && Keyboard.Modifiers == hk.Modifiers)
                {
                    hk.Callback?.Invoke();
                    e.Handled = true;
                    break;
                }
            }
        }
    }
}
