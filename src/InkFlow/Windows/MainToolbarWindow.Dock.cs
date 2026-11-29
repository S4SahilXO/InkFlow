using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using InkFlow.Models;
using InkFlow.Core;
using InkFlow.UI;
using InputMode = InkFlow.Models.InputMode;

namespace InkFlow.Windows
{
    public sealed partial class MainToolbarWindow
    {
        private StackPanel dockRoot, dockBody;
        private Button dockMode, dockPen, dockShape, dockUndo, dockVisibility, dockClear;
        private TextBlock dockStatus;
        private Ellipse dockColor;
        private bool dockMenuOpen;
        private Tool lastPen = Tool.FinePen, lastShape = Tool.Rectangle;
        private readonly Dictionary<Tool, Button> dockTools = new Dictionary<Tool, Button>();

        private void BuildPocketDock()
        {
            dockRoot = new StackPanel { Margin = new Thickness(2, 5, 2, 6) };
            layouts.Children.Add(dockRoot);
            var grip = new Border { Child = Ui.BrandMark(21), Height = 25, Cursor = Cursors.SizeAll, Background = Brushes.Transparent };
            BindHover(grip, "Move InkFlow", null, "Drag the logo to move the toolbar.");
            grip.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); ClampToDesktop(); RememberPosition(); app.SavePreferences(); } };
            dockRoot.Children.Add(grip);
            dockMode = DockButton("Drawing / desktop interaction", Ui.Symbol("pointer"), () => app.Execute("ToggleDrawing"));
            AttachDockMenu(dockMode, () => new List<object>
            {
                DockCommand("Normal · hide drawing", () => app.SetMode(InputMode.Normal)),
                DockCommand("Drawing · annotate", () => app.SetMode(InputMode.Drawing)),
                DockCommand("Click-through · interact", () => app.SetMode(InputMode.ClickThrough)),
                DockCommand("Show / hide annotations", "Visibility")
            });
            dockRoot.Children.Add(dockMode);
            BindHover(dockMode, "Draw / interact", "ToggleDrawing", "Esc returns to the desktop. Right-click for input modes.");
            dockBody = new StackPanel(); dockRoot.Children.Add(dockBody); DockDivider(dockBody);

            dockPen = DockButton("Pen · click again or right-click for style, thickness and opacity", Ui.Icon(Tool.FinePen), () =>
            {
                if (app.Mode == InputMode.Drawing && IsDockPen(app.Tool)) OpenDockMenu(dockPen); else app.SetTool(lastPen);
            });
            AttachDockMenu(dockPen, PenOptions, true); dockTools[Tool.FinePen] = dockPen; dockBody.Children.Add(dockPen);
            var highlighter = DockButton("Highlighter · click again or right-click for options", Ui.Icon(Tool.Highlighter), () =>
            {
                if (app.Mode == InputMode.Drawing && app.Tool == Tool.Highlighter) OpenDockMenu(dockTools[Tool.Highlighter]); else app.SetTool(Tool.Highlighter);
            });
            AttachDockMenu(highlighter, PenOptions, true); dockTools[Tool.Highlighter] = highlighter; dockBody.Children.Add(highlighter);
            BindHover(highlighter, "Highlighter", "Highlighter", "Click again or right-click for options.");
            Button eraser = null;
            eraser = DockButton("Eraser · click again or right-click to choose partial ink / whole object", Ui.Icon(Tool.Eraser), () =>
            {
                if (app.Mode == InputMode.Drawing && app.Tool == Tool.Eraser) OpenDockMenu(eraser); else app.SetTool(Tool.Eraser);
            });
            AttachDockMenu(eraser, () => new List<object>
            {
                DockCommand("Whole stroke / object", () => { app.Preferences.PartialEraser = false; app.SavePreferences(); app.SetTool(Tool.Eraser); }),
                DockCommand("Partial freehand ink", () => { app.Preferences.PartialEraser = true; app.SavePreferences(); app.SetTool(Tool.Eraser); }),
                new Separator(), MenuPanel(WidthOptions()), MenuPanel(Ui.Text("Active, visible, unlocked layer only", 11, true))
            }, true);
            dockTools[Tool.Eraser] = eraser; dockBody.Children.Add(eraser);
            BindHover(eraser, "Eraser", "Eraser", "Right-click for whole-object or partial ink erasing.");

            dockShape = DockButton("Shapes · click again or right-click to choose a shape", Ui.Icon(Tool.Rectangle), () =>
            {
                if (app.Mode == InputMode.Drawing && IsDockShape(app.Tool)) OpenDockMenu(dockShape); else app.SetTool(lastShape);
            });
            AttachDockMenu(dockShape, ShapeOptions, true); dockTools[Tool.Rectangle] = dockShape; dockBody.Children.Add(dockShape);
            var text = DockButton("Type on screen · click anywhere and type", Ui.Icon(Tool.Text), () => app.SetTool(Tool.Text));
            AttachDockMenu(text, () => new List<object> { DockCommand("Font and formatting…", "TextStyle"), DockCommand("Select / edit existing text", () => app.SetTool(Tool.Select)) });
            dockTools[Tool.Text] = text; dockBody.Children.Add(text); DockDivider(dockBody);
            BindHover(text, "Type on screen", "Text", "Click anywhere and type. Change colour and size beside your label. Ctrl+Enter applies; Esc cancels. Right-click for font options.");

            dockColor = new Ellipse { Width = 21, Height = 21, StrokeThickness = 1.5 };
            dockColor.SetResourceReference(Shape.StrokeProperty, "BorderBrush");
            Button colorButton = null;
            colorButton = DockButton("Colors and opacity", dockColor, () => OpenDockMenu(colorButton));
            AttachDockMenu(colorButton, () => new List<object> { MenuPanel(ColorOptions()), DockCommand("Custom colors and palettes…", "Color") }, true); dockBody.Children.Add(colorButton);
            BindHover(colorButton, "Colors and opacity", "Color", "Click for favorites; the shortcut opens the full color studio.");
            dockVisibility = DockButton("Hide / show all annotations", Ui.Symbol("eye"), () => app.Execute("Visibility"));
            dockBody.Children.Add(dockVisibility);
            dockClear = DockButton("Clear all annotations", Ui.Symbol("trash"), () => app.Execute("Clear"));
            BindHover(dockClear, "Clear all annotations", "Clear", "One click clears all writing and text. Undo restores cleared annotations.");
            dockBody.Children.Add(dockClear);
            dockUndo = DockButton("Undo · right-click for redo", Ui.Symbol("undo"), () => app.Execute("Undo"));
            AttachDockMenu(dockUndo, () => new List<object> { DockCommand("Undo", "Undo", app.Document.CanUndo), DockCommand("Redo", "Redo", app.Document.CanRedo) }); dockBody.Children.Add(dockUndo);
            BindHover(dockUndo, "Undo", "Undo");
            Button more = null;
            more = DockButton("More · save, export, layers and settings", Ui.Symbol("more"), () => OpenDockMenu(more));
            AttachDockMenu(more, MoreOptions); dockBody.Children.Add(more);
            dockStatus = Ui.Text("OFF", 10, true); dockStatus.HorizontalAlignment = HorizontalAlignment.Center; dockStatus.TextWrapping = TextWrapping.NoWrap; dockBody.Children.Add(dockStatus);
        }
        private Button DockButton(string name, object icon, Action action)
        {
            var button = Ui.Button(name, action, name); button.Content = icon; button.Width = 44; button.Height = 40;
            button.Padding = new Thickness(8); button.Margin = new Thickness(2); button.HorizontalAlignment = HorizontalAlignment.Center;
            button.SetResourceReference(StyleProperty, "DockButtonStyle"); BindHover(button, name, null); return button;
        }
        private static void DockDivider(Panel panel)
        {
            panel.Children.Add(new Border { Height = 7 });
        }
        private void ApplyLayout()
        {
            bool pocket = app.Preferences.ToolbarLayout == "PocketDock";
            root.Visibility = pocket ? Visibility.Collapsed : Visibility.Visible;
            if (dockRoot != null) dockRoot.Visibility = pocket ? Visibility.Visible : Visibility.Collapsed;
        }
        private void SetCollapsed(bool collapsed)
        {
            body.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            if (dockBody != null) dockBody.Visibility = collapsed ? Visibility.Collapsed : Visibility.Visible;
            if (IsLoaded) Dispatcher.BeginInvoke(new Action(ClampToDesktop));
        }
        private void AttachDockMenu(Button button, Func<IEnumerable<object>> entries, bool saveOnClose = false)
        {
            var menu = new ContextMenu { PlacementTarget = button, Placement = PlacementMode.Right, MaxHeight = Math.Max(180, SystemParameters.WorkArea.Height - 32), MaxWidth = 330 };
            // WPF needs a nonempty menu before its first right-click opening event.
            menu.Items.Add(new MenuItem { Header = "Options" });
            button.ContextMenu = menu;
            Action rebuild = () => { menu.Items.Clear(); foreach (var entry in entries()) menu.Items.Add(entry); };
            button.ContextMenuOpening += (s, e) => rebuild();
            button.Tag = rebuild;
            menu.Opened += (s, e) => { dockMenuOpen = true; hideTimer.Stop(); app.InvalidateDrawing(); };
            menu.Closed += (s, e) =>
            {
                dockMenuOpen = false;
                app.InvalidateDrawing();
                if (saveOnClose && !Dispatcher.HasShutdownStarted) app.SavePreferences();
                if (app.Preferences.AutoHide && !IsMouseOver) hideTimer.Start();
            };
        }
        private static void OpenDockMenu(Button button)
        {
            ((Action)button.Tag)(); button.ContextMenu.IsOpen = true;
        }
        private MenuItem DockCommand(string label, string command, bool enabled = true)
        {
            var item = DockCommand(label, () => app.Execute(command), enabled);
            Action refresh = () =>
            {
                string shortcut = ToolHints.Shortcut(command, app.Preferences.Shortcuts);
                item.InputGestureText = shortcut == "Not assigned" ? "" : shortcut; item.ToolTip = app.ToolTip(label, command);
            };
            item.Loaded += (s, e) => refresh(); item.ToolTipOpening += (s, e) => refresh(); refresh(); return item;
        }
        private MenuItem DockCommand(string label, Action action, bool enabled = true)
        {
            var item = new MenuItem { Header = label, IsEnabled = enabled, ToolTip = app.ToolTip(label) };
            item.Click += (s, e) => Dispatcher.BeginInvoke(new Action(() => app.Guard(action))); return item;
        }
        private static MenuItem MenuPanel(UIElement child) => new MenuItem { Header = child, StaysOpenOnClick = true, Padding = new Thickness(3) };
        private StackPanel WidthOptions()
        {
            var panel = new StackPanel { Width = 200 }; var value = Ui.Text("Thickness · " + app.Preferences.PenWidth.ToString("0.#") + " px", 12, true); panel.Children.Add(value);
            var slider = Ui.Slider(.5, 100, app.Preferences.PenWidth, "Pen or eraser base thickness"); panel.Children.Add(slider);
            slider.ValueChanged += (s, e) => { app.Preferences.PenWidth = slider.Value; value.Text = "Thickness · " + slider.Value.ToString("0.#") + " px"; app.Refresh(); }; return panel;
        }
        private StackPanel ColorOptions()
        {
            var panel = new StackPanel { Width = 200 }; panel.Children.Add(Ui.Text("Ink color", 12, true));
            var swatches = new WrapPanel(); panel.Children.Add(swatches);
            foreach (string color in app.Preferences.Favorites.Take(12))
            {
                string chosen = color; var swatch = Ui.Button(color, () => app.SetColor(chosen), color);
                swatch.Content = null; swatch.Width = 29; swatch.Height = 29; swatch.Padding = new Thickness(0); swatch.Background = new SolidColorBrush(ColorsEx.Parse(color)); swatches.Children.Add(swatch);
            }
            var opacity = Ui.Text("Opacity · " + Math.Round(app.Preferences.PenOpacity * 100) + "%", 12, true); panel.Children.Add(opacity);
            var slider = Ui.Slider(.05, 1, app.Preferences.PenOpacity, "Stroke opacity"); panel.Children.Add(slider);
            slider.ValueChanged += (s, e) => { app.Preferences.PenOpacity = slider.Value; opacity.Text = "Opacity · " + Math.Round(slider.Value * 100) + "%"; app.Refresh(); }; return panel;
        }
        private IEnumerable<object> PenOptions()
        {
            var entries = new List<object>();
            foreach (var tool in new[] { Tool.FinePen, Tool.BoldPen, Tool.Highlighter, Tool.Marker, Tool.Laser })
            {
                var item = DockCommand(ToolHints.ToolName(tool), tool.ToString()); item.IsCheckable = true; item.IsChecked = app.Tool == tool; entries.Add(item);
            }
            entries.Add(new Separator()); entries.Add(MenuPanel(WidthOptions())); entries.Add(MenuPanel(ColorOptions()));
            entries.Add(DockCommand("Custom color…", "Color")); entries.Add(DockCommand("Preserve active laser ink", "PreserveLaser", app.Lasers.Count > 0)); return entries;
        }
        private IEnumerable<object> ShapeOptions()
        {
            var entries = new List<object> { MenuPanel(Ui.Text("Clean arrows & shapes", 12, true)) };
            foreach (var tool in new[] { Tool.Line, Tool.Arrow, Tool.Rectangle, Tool.Circle, Tool.Ellipse, Tool.Triangle })
            {
                var item = DockCommand(ToolHints.ToolName(tool), tool.ToString());
                var label = Ui.Row(Ui.Icon(tool), Ui.Text(tool == Tool.Rectangle ? "Box" : ToolHints.ToolName(tool)));
                item.Header = label; item.IsCheckable = true; item.IsChecked = app.Tool == tool; entries.Add(item);
            }
            var fill = DockCommand("Fill shape", () => { app.Fill = !app.Fill; app.Notify(app.Fill ? "Shape fill enabled" : "Shape outline"); }); fill.IsCheckable = true; fill.IsChecked = app.Fill;
            fill.IsEnabled = app.Tool != Tool.Line && app.Tool != Tool.Arrow;
            entries.Add(new Separator()); entries.Add(fill); entries.Add(MenuPanel(WidthOptions())); entries.Add(MenuPanel(ColorOptions()));
            entries.Add(MenuPanel(Ui.Text("Drag to draw · Shift snaps lines and constrains shapes", 11, true)));
            entries.Add(DockCommand("Select / move / resize", () => app.SetTool(Tool.Select))); return entries;
        }
        private IEnumerable<object> MoreOptions() => new List<object>
        {
            DockCommand("Select / move / resize", () => app.SetTool(Tool.Select)), DockCommand("Redo", "Redo", app.Document.CanRedo),
            DockCommand("Layers…", "Layers"), DockCommand("Clear active layer", "ClearLayer", app.CanEditLayer), DockCommand("Clear all layers · undoable", "Clear"), DockCommand("Show / hide annotations", "Visibility"),
            new Separator(), DockCommand("Open session…", "Open"), DockCommand("Save session", "Save"), DockCommand("Save as…", "SaveAs"), DockCommand("Quick save", "QuickSave"), DockCommand("Export image…", "Export"),
            new Separator(), DockCommand(app.Frozen ? "Return to live desktop" : "Freeze screen", "Freeze"), DockCommand(app.Spotlight ? "Turn spotlight off" : "Spotlight", "Spotlight"), DockCommand(app.Grid ? "Hide grid" : "Show grid", "Grid"),
            DockCommand("Zoom in", "ZoomIn"), DockCommand("Zoom out", "ZoomOut"), DockCommand("Reset zoom · 1:1", "ZoomReset"),
            new Separator(), DockCommand("Settings / toolbar layout…", "Settings"), DockCommand("Hide to tray", "Toolbar"), DockCommand("Exit InkFlow", "Exit")
        };
        private static bool IsDockPen(Tool tool) => tool == Tool.FinePen || tool == Tool.BoldPen || tool == Tool.Marker || tool == Tool.Laser;
        private static bool IsDockShape(Tool tool) => tool >= Tool.Line && tool <= Tool.Triangle;
        private void UpdateDockState()
        {
            if (dockRoot == null) return;
            if (IsDockPen(app.Tool) && lastPen != app.Tool) { lastPen = app.Tool; dockPen.Content = Ui.Icon(lastPen); }
            if (IsDockShape(app.Tool) && lastShape != app.Tool) { lastShape = app.Tool; dockShape.Content = Ui.Icon(lastShape); }
            bool drawing = app.Mode == InputMode.Drawing; Ui.SetActive(dockMode, drawing, true);
            foreach (var pair in dockTools)
            {
                bool active = pair.Key == Tool.FinePen ? IsDockPen(app.Tool) : pair.Key == Tool.Rectangle ? IsDockShape(app.Tool) : pair.Key == app.Tool;
                Ui.SetActive(pair.Value, drawing && active, true);
            }
            dockColor.Fill = new SolidColorBrush(ColorsEx.Parse(app.Preferences.Color)); dockUndo.IsEnabled = app.Document.CanUndo;
            UpdateVisibilityButton(dockVisibility, true);
            dockStatus.Text = drawing ? "INK" : app.Mode == InputMode.ClickThrough ? "PASS" : "OFF";
            var layer = app.Document.Layers.FirstOrDefault(l => l.Id == app.ActiveLayerId);
            string detail = app.Status + "\nLayer: " + (layer?.Name ?? "Annotations") + "\nZoom: " + Math.Round(app.Zoom * 100) + "%";
            dockStatus.ToolTip = app.ToolTip("Drawing status", "ToggleDrawing", detail);
            dockUndo.ToolTip = app.ToolTip("Undo", "Undo", "Right-click for redo: " + ToolHints.Shortcut("Redo", app.Preferences.Shortcuts));
            dockMode.ToolTip = app.ToolTip(drawing ? "Interact with desktop" : "Enable drawing", "ToggleDrawing", "Esc returns to the desktop. Right-click for modes.");
            dockPen.ToolTip = app.ToolTip(ToolHints.ToolName(lastPen), lastPen.ToString(), "Click again or right-click for pen options.");
            dockShape.ToolTip = app.ToolTip(ToolHints.ToolName(lastShape), lastShape.ToString(), "Click again or right-click to choose a shape.");
        }
        private void BindHover(FrameworkElement element, string name, string action, string detail = null)
        {
            hoverHints[element] = () => app.ToolTip(name, action, detail); element.ToolTip = hoverHints[element]();
            ToolTipService.SetInitialShowDelay(element, 300); ToolTipService.SetShowOnDisabled(element, true); ToolTipService.SetShowDuration(element, 20000);
        }
        private void UpdateVisibilityButton(Button button, bool quiet = false)
        {
            bool shown = app.AnnotationsVisible && app.Mode != InputMode.Normal;
            string name = shown ? "Hide all annotations" : "Show all annotations";
            button.Content = Ui.Symbol(shown ? "eye" : "eye-off");
            button.ToolTip = app.ToolTip(name, "Visibility", "Keeps all writing and text. Click again to restore; select a pen to resume drawing.");
            System.Windows.Automation.AutomationProperties.SetName(button, name);
            Ui.SetActive(button, !shown, quiet);
        }
        private Button CommandButton(string name, string action, string detail = null)
        {
            var button = Ui.Button(name, () => app.Execute(action)); BindHover(button, name, action, detail); return button;
        }
    }
}
