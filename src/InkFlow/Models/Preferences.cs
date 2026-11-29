using System.Collections.Generic;
using System.Runtime.Serialization;

namespace InkFlow.Models
{
    [DataContract]
    public sealed class Palette
    {
        [DataMember] public string Name { get; set; } = "My palette";
        [DataMember] public List<string> Colors { get; set; } = new List<string>();
    }
    [DataContract]
    public sealed class Preferences
    {
        [DataMember] public bool LightTheme { get; set; }
        [DataMember] public string ToolbarLayout { get; set; } = "PocketDock";
        [DataMember] public double ToolbarScale { get; set; } = 1;
        [DataMember] public double ToolbarOpacity { get; set; } = 1;
        [DataMember] public bool Topmost { get; set; } = true;
        [DataMember] public bool PinToEdge { get; set; }
        [DataMember] public bool AutoHide { get; set; }
        [DataMember] public bool Autosave { get; set; }
        [DataMember] public bool ProtectSessions { get; set; }
        [DataMember] public bool PartialEraser { get; set; }
        [DataMember] public Annotation TextStyle { get; set; }
        [DataMember] public double Left { get; set; } = 80;
        [DataMember] public double Top { get; set; } = 80;
        [DataMember] public double PenWidth { get; set; } = 3;
        [DataMember] public double PenOpacity { get; set; } = 1;
        [DataMember] public double LaserSeconds { get; set; } = 2;
        [DataMember] public double SpotlightRadius { get; set; } = 140;
        [DataMember] public string Color { get; set; } = "#FF8B5CF6";
        [DataMember] public string QuickSaveFolder { get; set; } = "";
        [DataMember] public List<string> RecentColors { get; set; } = new List<string>();
        [DataMember] public List<string> Favorites { get; set; } = new List<string> { "#FF8B5CF6", "#FF22D3EE", "#FFFBBF24", "#FFFB7185", "#FF4ADE80", "#FFFFFFFF", "#FF171923" };
        [DataMember] public List<Palette> Palettes { get; set; } = new List<Palette>();
        [DataMember] public Dictionary<string, string> Shortcuts { get; set; } = DefaultShortcuts();
        public static Dictionary<string, string> DefaultShortcuts() => new Dictionary<string, string>
        {
            ["ToggleDrawing"] = "Ctrl+Alt+P", ["Visibility"] = "Ctrl+Alt+D", ["FinePen"] = "Ctrl+Alt+D1",
            ["BoldPen"] = "Ctrl+Alt+D2", ["Highlighter"] = "Ctrl+Alt+D3", ["Marker"] = "Ctrl+Alt+D4",
            ["Laser"] = "Ctrl+Alt+D5", ["Eraser"] = "Ctrl+Alt+E", ["Rectangle"] = "Ctrl+Alt+S",
            ["Text"] = "Ctrl+Alt+T", ["Undo"] = "Ctrl+Alt+Z", ["Redo"] = "Ctrl+Alt+Y",
            ["Color"] = "Ctrl+Alt+C", ["Thicker"] = "Ctrl+Alt+OemPlus", ["Thinner"] = "Ctrl+Alt+OemMinus",
            ["ZoomReset"] = "Ctrl+Alt+D0", ["ZoomIn"] = "Ctrl+Alt+Up", ["ZoomOut"] = "Ctrl+Alt+Down",
            ["Clear"] = "Ctrl+Alt+X", ["Toolbar"] = "Ctrl+Alt+H", ["QuickSave"] = "Ctrl+Alt+Q",
            ["Cancel"] = "Ctrl+Alt+Escape", ["PreserveLaser"] = "Ctrl+Alt+L", ["Layers"] = ""
        };
    }
    [DataContract]
    public sealed class DisplayInfo
    {
        [DataMember] public string Name { get; set; }
        [DataMember] public int Left { get; set; }
        [DataMember] public int Top { get; set; }
        [DataMember] public int Width { get; set; }
        [DataMember] public int Height { get; set; }
    }
    [DataContract]
    public sealed class DrawingLayer
    {
        [DataMember(IsRequired = true)] public int Id { get; set; }
        [DataMember(IsRequired = true)] public string Name { get; set; } = "Annotations";
        [DataMember] public bool Visible { get; set; } = true;
        [DataMember] public bool Locked { get; set; }
        public DrawingLayer Clone() => (DrawingLayer)MemberwiseClone();
    }
    [DataContract]
    public sealed class Session
    {
        [DataMember(IsRequired = true)] public int Version { get; set; } = 2;
        [DataMember] public string SavedUtc { get; set; }
        [DataMember] public List<DisplayInfo> Displays { get; set; } = new List<DisplayInfo>();
        [DataMember] public List<DrawingLayer> Layers { get; set; } = new List<DrawingLayer> { new DrawingLayer { Id = 0 } };
        [DataMember(IsRequired = true)] public List<Annotation> Annotations { get; set; } = new List<Annotation>();
    }
}
