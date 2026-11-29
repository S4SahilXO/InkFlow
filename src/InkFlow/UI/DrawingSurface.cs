using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using InkFlow.Core;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.Windows;
using InputMode = InkFlow.Models.InputMode;

namespace InkFlow.UI
{
    public sealed class DrawingSurface : FrameworkElement
    {
        private readonly AppController app;
        private readonly DrawingOverlayWindow overlay;
        private Annotation pending, original;
        private readonly HashSet<Annotation> erasing = new HashSet<Annotation>();
        private readonly Dictionary<Annotation, List<Annotation>> partial = new Dictionary<Annotation, List<Annotation>>();
        private Point erasePrevious;
        private bool down, resizing, stylus;
        private Point start, pointer;
        public DrawingSurface(AppController app, DrawingOverlayWindow overlay)
        {
            this.app = app; this.overlay = overlay; Focusable = true;
            LostMouseCapture += (s, e) => { if (down && !stylus) Cancel(); };
            LostStylusCapture += (s, e) => { if (down && stylus) Cancel(); };
            PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { Cancel(); app.SetMode(InputMode.ClickThrough); e.Handled = true; }
                else if (e.Key == Key.Delete && app.Selected != null) { app.Document.Remove(new[] { app.Selected }); e.Handled = true; }
            };
        }
        private Point World(Point local)
        {
            var dpi = VisualTreeHelper.GetDpi(this); var bounds = overlay.Display.Bounds;
            return new Point(bounds.X + local.X * dpi.DpiScaleX / app.Zoom, bounds.Y + local.Y * dpi.DpiScaleY / app.Zoom);
        }
        private Point Desktop(Point point)
        {
            var bounds = overlay.Display.Bounds;
            return new Point(bounds.X + (point.X - bounds.X) * app.Zoom, bounds.Y + (point.Y - bounds.Y) * app.Zoom);
        }
        protected override void OnMouseDown(MouseButtonEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.StylusDevice != null) return;
            if (e.ChangedButton == MouseButton.Right) { Cancel(); app.SetMode(InputMode.ClickThrough); e.Handled = true; return; }
            if (e.ChangedButton != MouseButton.Left) return;
            Begin(World(e.GetPosition(this)), .5f, e.ClickCount > 1); if (down) CaptureMouse(); e.Handled = true;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e); if (e.StylusDevice != null) return;
            Move(World(e.GetPosition(this)), .5f); e.Handled = app.Mode == InputMode.Drawing;
        }
        protected override void OnMouseUp(MouseButtonEventArgs e)
        {
            base.OnMouseUp(e); if (e.StylusDevice != null || e.ChangedButton != MouseButton.Left) return;
            if (down) { Move(World(e.GetPosition(this)), .5f); if (down) Finish(); } ReleaseMouseCapture(); e.Handled = true;
        }
        protected override void OnStylusDown(StylusDownEventArgs e)
        {
            base.OnStylusDown(e); stylus = true;
            var p = e.GetStylusPoints(this).Last(); Begin(World(p.ToPoint()), p.PressureFactor, e.TapCount > 1);
            if (down) CaptureStylus(); e.Handled = true;
        }
        protected override void OnStylusMove(StylusEventArgs e)
        {
            base.OnStylusMove(e);
            foreach (var p in e.GetStylusPoints(this)) Move(World(p.ToPoint()), p.PressureFactor);
            e.Handled = true;
        }
        protected override void OnStylusUp(StylusEventArgs e)
        {
            base.OnStylusUp(e); if (down) Finish(); ReleaseStylusCapture(); stylus = false; e.Handled = true;
        }
        private void Begin(Point point, float pressure, bool doubleClick)
        {
            if (app.Mode != InputMode.Drawing || app.Busy || app.EditingText) return;
            Point desktop = Desktop(point);
            if (InputRegions.Crosses(app.GetUiExclusions(), desktop, desktop)) return;
            if (app.Tool != Tool.Select && !app.CanEditLayer) { app.Notify("Choose a visible, unlocked layer before drawing or erasing."); return; }
            start = pointer = point;
            if (app.Tool == Tool.Text) { Dispatcher.BeginInvoke(new Action(() => app.EditText(null, point, overlay))); return; }
            if (app.Tool == Tool.Select)
            {
                var selected = app.Selected;
                resizing = selected != null && (selected.Bounds.BottomRight - point).Length < 14 / app.Zoom;
                original = resizing ? selected : app.VisibleItems.Reverse().FirstOrDefault(a => app.IsEditable(a) && Renderer.Hit(a, point, 7 / app.Zoom));
                app.Selected = original; pending = original?.Clone(); app.Refresh();
                if (doubleClick && original?.Tool == Tool.Text) { var text = original; Cancel(); Dispatcher.BeginInvoke(new Action(() => app.EditText(text, point, overlay))); return; }
                down = original != null; return;
            }
            app.Selected = null; down = true; erasePrevious = point;
            if (app.Tool == Tool.Eraser) Erase(point);
            else { pending = app.NewAnnotation(app.Tool); pending.Points.Add(new InkPoint(point.X, point.Y, pressure)); if (!Renderer.IsInk(app.Tool)) pending.Points.Add(new InkPoint(point.X, point.Y)); }
            InvalidateVisual();
        }
        private void Move(Point point, float pressure)
        {
            Point previous = pointer; pointer = point;
            app.SetPointer(Desktop(point));
            if (!down) { if (app.Spotlight || app.Tool == Tool.Laser) InvalidateVisual(); return; }
            double padding = app.Tool == Tool.Eraser ? Math.Max(5, app.Preferences.PenWidth * 2) * app.Zoom : original == null && pending != null ? pending.Width * app.Zoom / 2 : 0;
            if (InputRegions.Crosses(app.GetUiExclusions(), Desktop(previous), Desktop(point), padding))
            {
                // End at the last safe sample, so neither ink nor erasing bridges across a floating control.
                Finish();
                if (IsMouseCaptured) ReleaseMouseCapture(); if (IsStylusCaptured) ReleaseStylusCapture(); stylus = false;
                return;
            }
            if (app.Tool == Tool.Eraser) { Erase(point); InvalidateVisual(); return; }
            if (pending == null) return;
            if (original != null)
            {
                pending = original.Clone(); Vector delta = point - start;
                if (resizing)
                {
                    if (pending.Tool == Tool.Text) { pending.TextWidth = Math.Max(30, Math.Min(4000, original.TextWidth + delta.X)); pending.TextHeight = Math.Max(30, Math.Min(4000, original.TextHeight + delta.Y)); }
                    else
                    {
                        var bounds = original.Bounds;
                        double sx = Math.Max(.05, Math.Min(20, (bounds.Width + delta.X) / Math.Max(1, bounds.Width)));
                        double sy = Math.Max(.05, Math.Min(20, (bounds.Height + delta.Y) / Math.Max(1, bounds.Height)));
                        foreach (var p in pending.Points) { p.X = bounds.Left + (p.X - bounds.Left) * sx; p.Y = bounds.Top + (p.Y - bounds.Top) * sy; }
                    }
                }
                else foreach (var p in pending.Points) { p.X += delta.X; p.Y += delta.Y; }
            }
            else if (Renderer.IsInk(pending.Tool))
            {
                if ((pending.Points.Last().Point - point).Length >= .6 && pending.Points.Count < 20000) pending.Points.Add(new InkPoint(point.X, point.Y, pressure));
            }
            else
            {
                point = Renderer.Constrain(start, point, pending.Tool, Keyboard.Modifiers.HasFlag(ModifierKeys.Shift));
                pending.Points[1] = new InkPoint(point.X, point.Y);
            }
            InvalidateVisual();
        }
        private void Erase(Point point)
        {
            double radius = Math.Max(5, app.Preferences.PenWidth * 2);
            foreach (var a in app.VisibleItems.Where(a => a.LayerId == app.ActiveLayerId && app.IsEditable(a)))
            {
                if (app.Preferences.PartialEraser)
                {
                    if (!Renderer.IsInk(a.Tool)) continue;
                    List<Annotation> fragments;
                    if (!partial.TryGetValue(a, out fragments)) fragments = new List<Annotation> { a };
                    var next = fragments.SelectMany(f => InkEraser.Erase(f, erasePrevious, point, radius)).ToList();
                    if (!next.SequenceEqual(fragments)) partial[a] = next;
                }
                else if (!erasing.Contains(a))
                {
                    double distance = (point - erasePrevious).Length;
                    int steps = Math.Max(1, Math.Min(1000, (int)Math.Ceiling(distance / Math.Max(1, radius))));
                    for (int i = 0; i <= steps; i++)
                        if (Renderer.Hit(a, erasePrevious + (point - erasePrevious) * (i / (double)steps), radius)) { erasing.Add(a); break; }
                }
            }
            erasePrevious = point;
        }
        private void Finish()
        {
            var result = pending; var before = original; var erased = erasing.ToArray();
            var replacements = partial.ToDictionary(p => p.Key, p => p.Value);
            down = false; pending = null; original = null; erasing.Clear(); partial.Clear();
            app.Guard(() =>
            {
                if (replacements.Count > 0)
                {
                    var edited = app.Document.Items.SelectMany(a => replacements.ContainsKey(a) ? replacements[a] : new List<Annotation> { a }).ToList();
                    Storage.Validate(new Session { Annotations = edited, Layers = app.Document.Layers.Select(l => l.Clone()).ToList() });
                    app.Document.ReplaceMany(replacements);
                }
                if (erased.Length > 0) app.Document.Remove(erased);
                if (result != null)
                {
                    if (before != null)
                    {
                        Storage.Validate(new Session { Annotations = new List<Annotation> { result }, Layers = app.Document.Layers.Select(l => l.Clone()).ToList() });
                        app.Selected = app.Document.Replace(before, result) ? result : null;
                    }
                    else app.Add(result);
                }
                app.Refresh();
            });
        }
        public void Cancel()
        {
            down = false; pending = null; original = null; erasing.Clear(); partial.Clear(); stylus = false;
            if (IsMouseCaptured) ReleaseMouseCapture(); if (IsStylusCaptured) ReleaseStylusCapture(); InvalidateVisual();
        }
        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            var area = new Rect(0, 0, ActualWidth, ActualHeight);
            var dpi = VisualTreeHelper.GetDpi(this); var bounds = overlay.Display.Bounds;
            dc.PushClip(InputRegions.DrawingClip(area, app.GetUiExclusions(), new Point(bounds.X, bounds.Y), dpi));
            // Windows passes input through zero-alpha layered pixels, even without WS_EX_TRANSPARENT.
            dc.DrawRectangle(app.Mode == InputMode.Drawing ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : Brushes.Transparent, null, area);
            if (app.Mode == InputMode.Normal) { dc.Pop(); return; }
            if (overlay.FrozenImage != null)
            {
                dc.DrawRectangle(Brushes.Black, null, area);
                dc.DrawImage(overlay.FrozenImage, new Rect(0, 0, ActualWidth * app.Zoom, ActualHeight * app.Zoom));
            }
            if (app.Spotlight)
            {
                Point local = new Point((app.Pointer.X - bounds.X) / dpi.DpiScaleX, (app.Pointer.Y - bounds.Y) / dpi.DpiScaleY);
                var shade = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(area), new EllipseGeometry(local, app.Preferences.SpotlightRadius / dpi.DpiScaleX, app.Preferences.SpotlightRadius / dpi.DpiScaleY));
                dc.DrawGeometry(new SolidColorBrush(Color.FromArgb(155, 0, 0, 0)), null, shade);
            }
            dc.PushTransform(new ScaleTransform(app.Zoom / dpi.DpiScaleX, app.Zoom / dpi.DpiScaleY));
            dc.PushTransform(new TranslateTransform(-bounds.X, -bounds.Y));
            if (app.Grid)
            {
                var pen = new Pen(new SolidColorBrush(Color.FromArgb(45, 150, 165, 195)), 1 / app.Zoom);
                for (double x = bounds.X; x < bounds.X + bounds.Width / app.Zoom; x += 40) dc.DrawLine(pen, new Point(x, bounds.Y), new Point(x, bounds.Y + bounds.Height / app.Zoom));
                for (double y = bounds.Y; y < bounds.Y + bounds.Height / app.Zoom; y += 40) dc.DrawLine(pen, new Point(bounds.X, y), new Point(bounds.X + bounds.Width / app.Zoom, y));
            }
            if (app.AnnotationsVisible)
            {
                var visibleBounds = new Rect(bounds.X, bounds.Y, bounds.Width / app.Zoom, bounds.Height / app.Zoom);
                foreach (var a in app.VisibleItems)
                    if (a != original && !erasing.Contains(a) && a.Bounds.IntersectsWith(visibleBounds))
                    {
                        List<Annotation> fragments;
                        if (partial.TryGetValue(a, out fragments)) { foreach (var f in fragments) Renderer.Draw(dc, f); }
                        else Renderer.Draw(dc, a);
                    }
                foreach (var a in app.Lasers) { dc.PushOpacity(app.LaserOpacity(a)); Renderer.Draw(dc, a); dc.Pop(); }
                if (pending != null) Renderer.Draw(dc, pending, true);
                var selected = pending != null && original != null ? pending : app.Selected;
                if (selected != null && app.Tool == Tool.Select)
                {
                    var rect = selected.Bounds; var brush = new SolidColorBrush(Color.FromRgb(139, 92, 246));
                    dc.DrawRectangle(null, new Pen(brush, 1.5 / app.Zoom) { DashStyle = DashStyles.Dash }, rect);
                    dc.DrawRectangle(brush, null, new Rect(rect.Right - 5 / app.Zoom, rect.Bottom - 5 / app.Zoom, 10 / app.Zoom, 10 / app.Zoom));
                }
            }
            if (app.Tool == Tool.Laser && app.Mode == InputMode.Drawing && IsMouseOver)
                dc.DrawEllipse(new SolidColorBrush(ColorsEx.Parse(app.Preferences.Color)), null, pointer, 5 / app.Zoom, 5 / app.Zoom);
            dc.Pop(); dc.Pop(); dc.Pop();
        }
    }
}
