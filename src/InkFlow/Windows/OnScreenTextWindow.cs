using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using InkFlow.Core;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;

namespace InkFlow.Windows
{
    public sealed class OnScreenTextWindow : Window
    {
        private readonly AppController app;
        private readonly Annotation existing, draft;
        private readonly System.Drawing.Rectangle monitor;
        private readonly double zoom;
        private readonly double initialHeight;
        private readonly Canvas canvas = new Canvas { ClipToBounds = true, Background = Brushes.Transparent };
        private readonly TextBox text, color, size;
        private readonly Border format;
        private readonly TextBlock hint;
        public Rect FormatBounds => !format.IsLoaded ? Rect.Empty : new Rect(format.PointToScreen(new Point()), format.PointToScreen(new Point(format.ActualWidth, format.ActualHeight)));

        public OnScreenTextWindow(AppController app, Annotation existing, Point location, System.Drawing.Rectangle monitor)
        {
            this.app = app; this.existing = existing; this.monitor = monitor; zoom = app.Zoom;
            draft = (existing ?? app.TextDefaults).Clone();
            initialHeight = draft.TextHeight;
            if (existing == null)
            {
                draft.LayerId = app.ActiveLayerId; draft.Color = app.Preferences.Color; draft.Opacity = app.Preferences.PenOpacity;
                draft.Points = new List<InkPoint> { new InkPoint(location.X, location.Y) };
            }
            if (Application.Current.MainWindow?.IsLoaded == true) Owner = Application.Current.MainWindow;
            Title = "InkFlow · Type on screen";
            WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize; AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)); Topmost = true; ShowInTaskbar = false;
            WindowStartupLocation = WindowStartupLocation.Manual; Content = canvas;
            text = Ui.Field(existing?.Text ?? "", "On-screen text"); text.Margin = new Thickness(0); text.Padding = new Thickness(6, 4, 6, 4);
            text.SetResourceReference(StyleProperty, "OnScreenTextBoxStyle");
            text.AcceptsReturn = true; text.TextWrapping = TextWrapping.Wrap; text.MaxLength = 10000;
            text.VerticalScrollBarVisibility = ScrollBarVisibility.Hidden; text.HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled; text.Opacity = draft.Opacity;
            text.FontFamily = new FontFamily(draft.FontFamily); text.FontStyle = draft.Italic ? FontStyles.Italic : FontStyles.Normal;
            text.FontWeight = draft.Bold ? FontWeights.Bold : FontWeights.Normal;
            if (draft.Underline) text.TextDecorations = TextDecorations.Underline;
            text.Background = draft.TextBackground ? new SolidColorBrush(Color.FromArgb(220, 24, 27, 35)) : Brushes.Transparent;
            canvas.Children.Add(text);
            color = Ui.Field(draft.Color, "Text colour · HEX", 100); size = Ui.Field(draft.FontSize.ToString(), "Text size · 8 to 200 px", 52);
            var controls = new WrapPanel();
            controls.Children.Add(Ui.Text("Text", 12, true)); controls.Children.Add(color); controls.Children.Add(Ui.Text("Size", 12, true)); controls.Children.Add(size); controls.Children.Add(Ui.Text("px", 12, true));
            var swatches = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var value in new[] { app.Preferences.Color, "#FFFFFF", "#111827", "#F43F5E", "#38BDF8" })
            {
                string chosen = value; var swatch = Ui.Button("Use " + value, () => color.Text = chosen, "Text colour: " + value);
                swatch.Content = ""; swatch.Width = 23; swatch.Height = 23; swatch.Padding = new Thickness(0); swatch.Background = new SolidColorBrush(ColorsEx.Parse(value)); swatches.Children.Add(swatch);
            }
            controls.Children.Add(swatches);
            controls.Children.Add(Ui.Button("Apply", Commit, "Apply text · Ctrl+Enter")); controls.Children.Add(Ui.Button("Cancel", Close, "Cancel text · Escape"));
            var panel = new StackPanel(); panel.Children.Add(controls); hint = Ui.Text("Click outside to apply · Ctrl+Enter · Esc to cancel", 11, true); panel.Children.Add(hint);
            format = new Border { Child = panel, CornerRadius = new CornerRadius(16), Padding = new Thickness(6), MaxWidth = 570 };
            format.SetResourceReference(Border.BackgroundProperty, "BackgroundBrush"); canvas.Children.Add(format);
            text.TextChanged += (s, e) => Preview(); color.TextChanged += (s, e) => Preview(); size.TextChanged += (s, e) => Preview();
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { Close(); e.Handled = true; }
                else if (e.Key == Key.Enter && Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) { Commit(); e.Handled = true; }
            };
            canvas.MouseDown += (s, e) => { if (e.ChangedButton == MouseButton.Left && !text.IsMouseOver && !format.IsMouseOver) { Commit(); e.Handled = true; } };
            SourceInitialized += (s, e) => PlaceOnMonitor();
            canvas.SizeChanged += (s, e) => PositionControls();
            Loaded += (s, e) => { PositionControls(); Preview(); Activate(); text.Focus(); text.CaretIndex = text.Text.Length; };
        }
        private void PlaceOnMonitor()
        {
            if (!Native.SetWindowPos(new WindowInteropHelper(this).Handle, new IntPtr(-1), monitor.X, monitor.Y, monitor.Width, monitor.Height, 0x10))
                throw new InvalidOperationException("Windows could not position the text editor.");
        }
        private void PositionControls()
        {
            double viewportWidth = canvas.ActualWidth, viewportHeight = canvas.ActualHeight;
            if (viewportWidth <= 0 || viewportHeight <= 0) return;
            var dpi = VisualTreeHelper.GetDpi(this);
            var bounds = TextEditing.ScreenBounds(draft, new Point(monitor.X, monitor.Y), zoom);
            double x = (bounds.X - monitor.X) / dpi.DpiScaleX, y = (bounds.Y - monitor.Y) / dpi.DpiScaleY;
            if (existing == null)
            {
                x = Math.Max(0, Math.Min(x, viewportWidth - Math.Min(viewportWidth, draft.TextWidth * zoom / dpi.DpiScaleX)));
                y = Math.Max(0, Math.Min(y, viewportHeight - Math.Min(viewportHeight, draft.TextHeight * zoom / dpi.DpiScaleY)));
                draft.Points[0] = new InkPoint(monitor.X + x * dpi.DpiScaleX / zoom, monitor.Y + y * dpi.DpiScaleY / zoom);
                draft.TextWidth = Math.Max(30, Math.Min(draft.TextWidth, (viewportWidth - x) * dpi.DpiScaleX / zoom));
                draft.TextHeight = Math.Max(30, Math.Min(draft.TextHeight, (viewportHeight - y) * dpi.DpiScaleY / zoom));
            }
            text.Width = draft.TextWidth * zoom / dpi.DpiScaleX; text.Height = draft.TextHeight * zoom / dpi.DpiScaleY;
            // Padding and font scale together with the physical-pixel document.
            text.Padding = new Thickness(6 * zoom / dpi.DpiScaleX, 4 * zoom / dpi.DpiScaleY, 6 * zoom / dpi.DpiScaleX, 4 * zoom / dpi.DpiScaleY);
            Canvas.SetLeft(text, x); Canvas.SetTop(text, y);
            format.MaxWidth = Math.Max(100, Math.Min(570, viewportWidth - 16)); format.Measure(new Size(format.MaxWidth, double.PositiveInfinity));
            Canvas.SetLeft(format, Math.Max(8, Math.Min(x, viewportWidth - format.DesiredSize.Width - 8)));
            double top = y - format.DesiredSize.Height - 8;
            if (top < 8) top = Math.Min(viewportHeight - format.DesiredSize.Height - 8, y + text.Height + 8);
            Canvas.SetTop(format, Math.Max(8, top));
        }
        private void Preview()
        {
            Annotation candidate; string error; draft.TextHeight = initialHeight;
            if (!TextEditing.TryBuild(draft, string.IsNullOrEmpty(text.Text) ? "Text" : text.Text, color.Text, size.Text, out candidate, out error)) { hint.Text = error; return; }
            draft.TextHeight = candidate.TextHeight; PositionControls();
            text.FontSize = candidate.FontSize * zoom / VisualTreeHelper.GetDpi(this).DpiScaleY;
            text.Foreground = new SolidColorBrush(ColorsEx.Parse(candidate.Color)); text.CaretBrush = text.Foreground;
            hint.Text = "Click outside to apply · Ctrl+Enter · Esc to cancel";
        }
        private void Commit()
        {
            Annotation candidate; string error;
            if (!TextEditing.TryBuild(draft, text.Text, color.Text, size.Text, out candidate, out error)) { hint.Text = error; text.Focus(); return; }
            app.Guard(() => { if (app.ApplyText(existing, candidate)) DialogResult = true; else hint.Text = "This layer or annotation is no longer editable."; });
        }
    }
}
