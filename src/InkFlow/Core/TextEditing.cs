using System;
using System.Globalization;
using System.Windows;
using InkFlow.Models;

namespace InkFlow.Core
{
    public static class TextEditing
    {
        public static bool TryBuild(Annotation template, string text, string color, string size, out Annotation result, out string error)
        {
            result = null; error = null; double fontSize;
            if (string.IsNullOrWhiteSpace(text) || text.Length > 10000) { error = "Type a label (up to 10,000 characters)."; return false; }
            System.Windows.Media.Color parsed;
            if (!ColorsEx.TryParse(color?.Trim(), out parsed)) { error = "Use a colour such as #A78BFA or #FF3366."; return false; }
            if (!double.TryParse(size, NumberStyles.Float, CultureInfo.CurrentCulture, out fontSize) || !Storage.Within(fontSize, 8, 200)) { error = "Choose a text size from 8 to 200 px."; return false; }
            result = template.Clone(); result.Tool = Tool.Text; result.Text = text; result.Color = parsed.ToString(); result.FontSize = fontSize;
            double height = Renderer.FormatText(result, System.Windows.Media.Brushes.Black).Height + 8;
            result.TextHeight = Math.Min(4000, Math.Max(result.TextHeight, Math.Ceiling(height)));
            return true;
        }
        public static Rect ScreenBounds(Annotation text, Point monitorOrigin, double zoom)
        {
            var point = text.Points[0];
            return new Rect(monitorOrigin.X + (point.X - monitorOrigin.X) * zoom, monitorOrigin.Y + (point.Y - monitorOrigin.Y) * zoom, text.TextWidth * zoom, text.TextHeight * zoom);
        }
    }
}
