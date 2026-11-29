using System;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using InkFlow.Models;

namespace InkFlow.UI
{
    internal static class Ui
    {
        public static TextBlock Text(string text, double size = 13, bool muted = false)
        {
            var block = new TextBlock { Text = text, FontSize = size, Margin = new Thickness(4), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
            block.SetResourceReference(TextBlock.ForegroundProperty, muted ? "MutedBrush" : "TextBrush"); return block;
        }
        public static TextBlock Heading(string text)
        {
            var t = Text(text.ToUpperInvariant(), 10, true); t.FontWeight = FontWeights.SemiBold; t.Margin = new Thickness(4, 14, 4, 6); return t;
        }
        public static Button Button(string label, Action action, string tooltip = null)
        {
            var button = new Button { Content = label, ToolTip = (tooltip ?? label) + "\nShortcut: Not assigned" };
            AutomationProperties.SetName(button, label); button.Click += (s, e) => action(); return button;
        }
        public static TextBox Field(string value, string name, double width = double.NaN)
        {
            var field = new TextBox { Text = value, Width = width, ToolTip = name + "\nType to edit" }; AutomationProperties.SetName(field, name); return field;
        }
        public static StackPanel Row(params UIElement[] children)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal }; foreach (var child in children) row.Children.Add(child); return row;
        }
        public static void Label(Panel panel, string label, UIElement control)
        {
            var element = control as FrameworkElement;
            if (element != null && element.ToolTip == null) element.ToolTip = label + "\nShortcut: Not assigned";
            panel.Children.Add(Text(label, 12, true)); panel.Children.Add(control);
        }
        public static Slider Slider(double min, double max, double value, string name)
        {
            var slider = new Slider { Minimum = min, Maximum = max, Value = value, ToolTip = name + "\nUse arrow keys while focused" }; AutomationProperties.SetName(slider, name); return slider;
        }
        public static CheckBox Check(string text, bool value) => new CheckBox { Content = text, IsChecked = value, ToolTip = text + "\nSpace toggles this option while focused" };
        public static void Dialog(Window window, Window owner, string title, double width, double height)
        {
            window.SetResourceReference(FrameworkElement.StyleProperty, typeof(Window));
            window.Title = title; window.Owner = owner; window.Width = width; window.Height = height; window.WindowStartupLocation = WindowStartupLocation.CenterOwner; window.ShowInTaskbar = false; window.Topmost = true; window.MinWidth = Math.Min(width, 400); window.MinHeight = Math.Min(height, 300);
        }
        public static FrameworkElement Icon(Tool tool)
        {
            string data;
            switch (tool)
            {
                case Tool.FinePen: data = "M5,19 L7,13 16,4 20,8 11,17 Z M14,6 L18,10 M5,19 L9,18"; break;
                case Tool.BoldPen: data = "M4,20 L5,12 15,2 22,9 12,19 Z M13,4 L20,11 M5,12 L12,19"; break;
                case Tool.Highlighter: data = "M6,14 L13,4 21,10 14,19 Z M7,15 L4,20 12,20 14,18 M3,23 L20,23"; break;
                case Tool.Marker: data = "M5,18 L7,11 15,3 21,9 13,17 Z M7,11 L13,17 M5,18 L3,21 8,21"; break;
                case Tool.Laser: data = "M12,2 L12,6 M12,18 L12,22 M2,12 L6,12 M18,12 L22,12 M5,5 L8,8 M16,16 L19,19 M5,19 L8,16 M16,8 L19,5 M10,10 L14,10 14,14 10,14 Z"; break;
                case Tool.Eraser: data = "M3,14 L13,4 21,12 11,22 3,14 Z M8,9 L16,17 M11,22 L22,22"; break;
                case Tool.Line: data = "M3,21 L21,3"; break;
                case Tool.Arrow: data = "M3,21 L21,3 M10,3 L21,3 21,14"; break;
                case Tool.Rectangle: data = "M3,5 L21,5 21,19 3,19 Z"; break;
                case Tool.Circle: data = "M12,3 A9,9 0 1 1 11.99,3"; break;
                case Tool.Ellipse: data = "M12,5 A10,7 0 1 1 11.99,5"; break;
                case Tool.Triangle: data = "M12,3 L22,21 2,21 Z"; break;
                case Tool.Text: data = "M3,4 L21,4 M12,4 L12,21 M7,21 L17,21"; break;
                default: data = "M5,3 L5,21 10,16 14,23 18,21 14,14 21,14 Z"; break;
            }
            var path = new Path { Data = Geometry.Parse(data), StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 22, Height = 22, Stretch = Stretch.Uniform };
            path.SetResourceReference(Shape.StrokeProperty, "TextBrush"); return path;
        }
        public static FrameworkElement Symbol(string name)
        {
            string data;
            switch (name)
            {
                case "pointer": data = "M5,3 L5,21 10,16 14,23 18,21 14,14 21,14 Z"; break;
                case "undo": data = "M8,5 L3,10 8,15 M3,10 L14,10 C23,10 23,21 14,21"; break;
                case "eye": data = "M2,12 C7,3 17,3 22,12 C17,21 7,21 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12"; break;
                case "eye-off": data = "M2,12 C7,3 17,3 22,12 C17,21 7,21 2,12 Z M15,12 A3,3 0 1 1 9,12 A3,3 0 1 1 15,12 M3,3 L21,21"; break;
                case "trash": data = "M4,6 L20,6 M9,6 L9,3 15,3 15,6 M6,6 L7,21 17,21 18,6 M10,10 L10,17 M14,10 L14,17"; break;
                case "more": data = "M4,11 L6,11 6,13 4,13 Z M11,11 L13,11 13,13 11,13 Z M18,11 L20,11 20,13 18,13 Z"; break;
                case "grip": data = "M5,8 L7,8 M11,8 L13,8 M17,8 L19,8 M5,15 L7,15 M11,15 L13,15 M17,15 L19,15"; break;
                default: throw new ArgumentException("Unknown local icon.", nameof(name));
            }
            var path = new Path { Data = Geometry.Parse(data), StrokeThickness = 1.7, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round, Width = 21, Height = 21, Stretch = Stretch.Uniform };
            path.SetResourceReference(Shape.StrokeProperty, "TextBrush"); return path;
        }
        public static void SetActive(Button button, bool active, bool quiet = false)
        {
            AutomationProperties.SetItemStatus(button, active ? "Selected" : "");
            if (quiet && !active) button.Background = Brushes.Transparent;
            else button.SetResourceReference(Control.BackgroundProperty, active ? "AccentBrush" : "PanelBrush");
            button.SetResourceReference(Control.ForegroundProperty, active ? "AccentTextBrush" : "TextBrush");
            var icon = button.Content as Shape;
            if (icon != null) icon.SetResourceReference(Shape.StrokeProperty, active ? "AccentTextBrush" : "TextBrush");
        }
        public static FrameworkElement BrandMark(double size = 20)
        {
            return new Path
            {
                Data = Geometry.Parse("F0 M18,44 L24,23 C25,20 29,18 33,17 L47,14 L44,28 C43,32 41,35 38,37 Z M37.4,27 A3.4,3.4 0 1 1 30.6,27 A3.4,3.4 0 1 1 37.4,27 M18,43 L20,44 34,30 32,28 Z M17,48 C23,53 30,52 36,46 L33,44 C28,48 23,49 19,45 Z"),
                Fill = new SolidColorBrush(Color.FromRgb(167, 139, 250)), Width = size, Height = size, Stretch = Stretch.Uniform
            };
        }
        public static void Theme(bool light)
        {
            string[] keys = { "BackgroundBrush", "PanelBrush", "TextBrush", "MutedBrush", "BorderBrush", "HoverBrush" };
            string[] colors = light ? new[] { "#F6F7FB", "#FFFFFF", "#202738", "#5D6980", "#DCE1EB", "#E9E4F7" } : new[] { "#151823", "#202534", "#F1F3FA", "#9EA9C0", "#343C50", "#2A3040" };
            for (int i = 0; i < keys.Length; i++) Application.Current.Resources[keys[i]] = new SolidColorBrush(ColorsEx.Parse(colors[i]));
        }
    }
}
