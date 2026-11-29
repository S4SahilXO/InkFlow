using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Input;
using System.Windows.Interop;

namespace InkFlow.Services
{
    public sealed class ShortcutService : IDisposable
    {
        private readonly HwndSource source;
        private readonly Dictionary<int, string> actions = new Dictionary<int, string>();
        public event Action<string> Invoked;
        public ShortcutService(IntPtr handle) { source = HwndSource.FromHwnd(handle); source.AddHook(Hook); }
        public static bool TryParse(string text, out uint modifiers, out uint key)
        {
            modifiers = 0; key = 0;
            if (string.IsNullOrWhiteSpace(text)) return true;
            var parts = text.Split('+');
            for (int i = 0; i < parts.Length - 1; i++)
            {
                switch (parts[i].Trim().ToLowerInvariant())
                {
                    case "ctrl": modifiers |= 2; break;
                    case "alt": modifiers |= 1; break;
                    case "shift": modifiers |= 4; break;
                    case "win": modifiers |= 8; break;
                    default: return false;
                }
            }
            Key parsed;
            if (modifiers == 0 || !Enum.TryParse(parts.Last().Trim(), true, out parsed) || !Enum.IsDefined(typeof(Key), parsed) || parsed == Key.None || parsed == Key.System || parsed >= Key.LeftShift && parsed <= Key.RightAlt) return false;
            key = (uint)KeyInterop.VirtualKeyFromKey(parsed);
            return key > 0 && key <= 255;
        }
        public static string Display(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "Not assigned";
            uint modifiers, key;
            if (!TryParse(text, out modifiers, out key)) return "Invalid shortcut";
            var labels = new List<string>();
            if ((modifiers & 2) != 0) labels.Add("Ctrl");
            if ((modifiers & 1) != 0) labels.Add("Alt");
            if ((modifiers & 4) != 0) labels.Add("Shift");
            if ((modifiers & 8) != 0) labels.Add("Win");
            string name = text.Split('+').Last().Trim(); Key parsed; Enum.TryParse(name, true, out parsed); name = parsed.ToString();
            if (name.Length == 2 && name[0] == 'D' && char.IsDigit(name[1])) name = name.Substring(1);
            switch (parsed)
            {
                case Key.OemPlus: name = "Plus"; break;
                case Key.OemMinus: name = "Minus"; break;
                case Key.Escape: name = "Esc"; break;
                case Key.Return: name = "Enter"; break;
                case Key.Back: name = "Backspace"; break;
            }
            labels.Add(name); return string.Join(" + ", labels);
        }
        public List<string> Register(Dictionary<string, string> shortcuts)
        {
            Unregister(); var errors = new List<string>(); int id = 1;
            foreach (var pair in shortcuts)
            {
                if (string.IsNullOrWhiteSpace(pair.Value)) continue;
                uint mod, key;
                if (!TryParse(pair.Value, out mod, out key) || !Native.RegisterHotKey(source.Handle, id, mod | 0x4000, key)) errors.Add(pair.Key + ": " + pair.Value);
                else actions[id] = pair.Key;
                id++;
            }
            return errors;
        }
        private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            string action;
            if (msg == 0x0312 && actions.TryGetValue(wParam.ToInt32(), out action)) { handled = true; Invoked?.Invoke(action); }
            return IntPtr.Zero;
        }
        private void Unregister() { foreach (int id in actions.Keys) Native.UnregisterHotKey(source.Handle, id); actions.Clear(); }
        public bool SetEscapeEnabled(bool enabled)
        {
            Native.UnregisterHotKey(source.Handle, 999); actions.Remove(999);
            if (!enabled) return true;
            if (!Native.RegisterHotKey(source.Handle, 999, 0x4000, 27)) return false;
            actions[999] = "Cancel"; return true;
        }
        public void Dispose() { Unregister(); source.RemoveHook(Hook); }
    }
}
