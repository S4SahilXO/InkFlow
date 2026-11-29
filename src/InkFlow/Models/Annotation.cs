using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.Serialization;
using System.Windows;
using System.Windows.Media;

namespace InkFlow.Models
{
    public enum Tool { FinePen, BoldPen, Highlighter, Marker, Laser, Eraser, Line, Arrow, Rectangle, Circle, Ellipse, Triangle, Text, Select }
    public enum InputMode { Normal, Drawing, ClickThrough }

    [DataContract]
    public sealed class InkPoint
    {
        [DataMember(IsRequired = true)] public double X { get; set; }
        [DataMember(IsRequired = true)] public double Y { get; set; }
        [DataMember] public float Pressure { get; set; } = .5f;
        public InkPoint() { }
        public InkPoint(double x, double y, float pressure = .5f) { X = x; Y = y; Pressure = pressure; }
        public Point Point => new Point(X, Y);
    }

    [DataContract]
    public sealed class Annotation
    {
        [DataMember(IsRequired = true)] public Tool Tool { get; set; }
        [DataMember(IsRequired = true)] public List<InkPoint> Points { get; set; } = new List<InkPoint>();
        [DataMember(IsRequired = true)] public string Color { get; set; } = "#FF8B5CF6";
        [DataMember(IsRequired = true)] public double Width { get; set; } = 3;
        [DataMember(IsRequired = true)] public double Opacity { get; set; } = 1;
        [DataMember] public bool Fill { get; set; }
        [DataMember] public int LayerId { get; set; }
        [DataMember] public string Text { get; set; } = "";
        [DataMember] public string FontFamily { get; set; } = "Segoe UI";
        [DataMember] public double FontSize { get; set; } = 28;
        [DataMember] public bool Bold { get; set; }
        [DataMember] public bool Italic { get; set; }
        [DataMember] public bool Underline { get; set; }
        [DataMember] public bool TextBackground { get; set; }
        [DataMember] public double TextWidth { get; set; } = 320;
        [DataMember] public double TextHeight { get; set; } = 120;
        public Annotation Clone()
        {
            var copy = (Annotation)MemberwiseClone();
            copy.Points = Points.Select(p => new InkPoint(p.X, p.Y, p.Pressure)).ToList();
            return copy;
        }
        public Rect Bounds
        {
            get
            {
                if (Points.Count == 0) return Rect.Empty;
                if (Tool == Tool.Text) return new Rect(Points[0].X, Points[0].Y, TextWidth, TextHeight);
                var r = new Rect(new Point(Points.Min(p => p.X), Points.Min(p => p.Y)), new Point(Points.Max(p => p.X), Points.Max(p => p.Y)));
                double padding = Tool == Tool.Arrow ? Math.Max(Width, Math.Max(12, Width * 4) / 2 + Width / 2) : Width;
                r.Inflate(padding, padding);
                return r;
            }
        }
    }

    public static class ColorsEx
    {
        public static bool TryParse(string value, out Color color)
        {
            color = Colors.Transparent;
            if (value == null || (value.Length != 7 && value.Length != 9) || value[0] != '#') return false;
            uint hex;
            if (!uint.TryParse(value.Substring(1), System.Globalization.NumberStyles.HexNumber, System.Globalization.CultureInfo.InvariantCulture, out hex)) return false;
            if (value.Length == 7) hex |= 0xff000000;
            color = Color.FromArgb((byte)(hex >> 24), (byte)(hex >> 16), (byte)(hex >> 8), (byte)hex);
            return true;
        }
        public static Color Parse(string value)
        {
            Color color;
            if (!TryParse(value, out color)) throw new System.IO.InvalidDataException("Use a #RRGGBB or #AARRGGBB color.");
            return color;
        }
        public static bool Finite(double n) => !double.IsNaN(n) && !double.IsInfinity(n);
    }
}
