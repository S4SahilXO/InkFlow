using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using InkFlow.Models;
using InkFlow.Services;

namespace InkFlow.Core
{
    public static class ToolHints
    {
        public static string ToolName(Tool tool) => Regex.Replace(tool.ToString(), "([a-z])([A-Z])", "$1 $2");
        public static string Shortcut(string action, IDictionary<string, string> shortcuts)
        {
            string value;
            return action != null && shortcuts != null && shortcuts.TryGetValue(action, out value) ? ShortcutService.Display(value) : "Not assigned";
        }
        public static string Text(string name, string action, IDictionary<string, string> shortcuts, string detail = null, IEnumerable<string> conflicts = null)
        {
            bool conflict = action != null && conflicts != null && conflicts.Any(s => s.StartsWith(action + ":", System.StringComparison.Ordinal));
            return name + "\nShortcut: " + Shortcut(action, shortcuts) + (conflict ? " (unavailable)" : "") + (string.IsNullOrWhiteSpace(detail) ? "" : "\n" + detail);
        }
    }
}
