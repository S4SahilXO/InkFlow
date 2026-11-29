using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;
using Forms = System.Windows.Forms;
using InputMode = InkFlow.Models.InputMode;

namespace InkFlow.Windows
{
    public sealed partial class MainToolbarWindow : Window
    {
        private readonly AppController app;
        private readonly StackPanel root = new StackPanel { Margin = new Thickness(12, 8, 12, 10), Width = 274 };
        private readonly StackPanel body = new StackPanel();
        private readonly Grid layouts = new Grid();
        private readonly Dictionary<Tool, Button> toolButtons = new Dictionary<Tool, Button>();
        private readonly ComboBox modes = new ComboBox { ItemsSource = new[] { "Normal · desktop", "Drawing · annotate", "Click-through · interact" } };
        private readonly TextBlock status = Ui.Text("", 11, true);
        private readonly TextBlock sizeLabel = Ui.Text("", 11, true);
        private readonly TextBlock zoomLabel = Ui.Text("100%", 11, true);
        private readonly WrapPanel colors = new WrapPanel();
        private readonly ScrollViewer scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };
        private readonly Slider size;
        private readonly Button undo, redo, visibility;
        private readonly Button freeze, spotlight;
        private readonly DispatcherTimer hideTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1000) };
        private bool syncing;
        private string paletteSignature;
        private Button palettePicker;
        private readonly Dictionary<FrameworkElement, Func<string>> hoverHints = new Dictionary<FrameworkElement, Func<string>>();
        public MainToolbarWindow(AppController app)
        {
            this.app = app; SetResourceReference(FrameworkElement.StyleProperty, typeof(Window)); Title = "InkFlow"; WindowStyle = WindowStyle.None; ResizeMode = ResizeMode.NoResize;
            SizeToContent = SizeToContent.WidthAndHeight; AllowsTransparency = true; Background = Brushes.Transparent; ShowInTaskbar = true;
            layouts.Children.Add(root); scroll.Content = layouts; scroll.MaxHeight = SystemParameters.WorkArea.Height - 36;
            // Keep the visible rail narrow even when Windows reserves a wider native window.
            var border = new Border { CornerRadius = new CornerRadius(28), BorderThickness = new Thickness(0), HorizontalAlignment = HorizontalAlignment.Left, Child = scroll };
            border.SetResourceReference(Border.BackgroundProperty, "BackgroundBrush"); border.SetResourceReference(Border.BorderBrushProperty, "BorderBrush"); Content = border;
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
            var hide = Ui.Button("—", () => Hide(), "Hide to tray · Ctrl+Alt+H to show"); hide.Padding = new Thickness(8, 2, 8, 2); DockPanel.SetDock(hide, Dock.Right); header.Children.Add(hide);
            BindHover(hide, "Hide / show toolbar", "Toolbar");
            var settings = Ui.Button("⚙", () => app.Execute("Settings"), "Settings"); settings.Padding = new Thickness(8, 2, 8, 2); DockPanel.SetDock(settings, Dock.Right); header.Children.Add(settings);
            BindHover(settings, "Settings", "Settings");
            var name = Ui.Text("InkFlow", 20); name.FontWeight = FontWeights.SemiBold; BindHover(name, "Move InkFlow", null, "Drag the heading to move the toolbar.");
            name.MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) { DragMove(); ClampToDesktop(); RememberPosition(); app.SavePreferences(); } };
            header.Children.Add(name); root.Children.Add(header); root.Children.Add(body);
            modes.SelectionChanged += (s, e) => { if (!syncing && modes.SelectedIndex >= 0) app.SetMode((InputMode)modes.SelectedIndex); };
            BindHover(modes, "Input mode", "ToggleDrawing");
            body.Children.Add(modes); body.Children.Add(Ui.Heading("Tools"));
            var tools = new UniformGrid { Columns = 5 };
            foreach (Tool tool in Enum.GetValues(typeof(Tool)))
            {
                var current = tool; var button = Ui.Button(tool.ToString(), () => app.SetTool(current), ToolDescription(tool));
                button.Content = Ui.Icon(tool); button.Height = 43; button.Padding = new Thickness(8); toolButtons[tool] = button; tools.Children.Add(button);
                BindHover(button, Core.ToolHints.ToolName(tool), tool.ToString(), ToolDescription(tool));
                if (tool == Tool.Eraser)
                {
                    button.ContextMenu = new ContextMenu();
                    foreach (bool partial in new[] { false, true })
                    {
                        bool chosen = partial; var item = DockCommand(partial ? "Partial ink eraser" : "Whole stroke / object eraser", () => { app.Preferences.PartialEraser = chosen; app.SavePreferences(); app.SetTool(Tool.Eraser); }); button.ContextMenu.Items.Add(item);
                    }
                }
                if (tool == Tool.Laser)
                {
                    button.ContextMenu = new ContextMenu(); button.ContextMenu.Items.Add(DockCommand("Preserve active laser ink", "PreserveLaser"));
                }
            }
            var fill = Ui.Button("Fill", () => { app.Fill = !app.Fill; app.Notify(app.Fill ? "Shape fill enabled" : "Shape outline"); }, "Toggle shape fill"); fill.FontSize = 10; tools.Children.Add(fill);
            tools.Children.Add(CommandButton("Aa…", "TextStyle", "Text font and formatting")); body.Children.Add(tools);
            var penRow = new DockPanel(); DockPanel.SetDock(sizeLabel, Dock.Right); penRow.Children.Add(sizeLabel); penRow.Children.Add(Ui.Heading("Stroke size")); body.Children.Add(penRow);
            size = Ui.Slider(.5, 100, app.Preferences.PenWidth, "Pen thickness"); size.ValueChanged += (s, e) => { if (!syncing) { app.Preferences.PenWidth = size.Value; UpdateState(); } }; body.Children.Add(size);
            body.Children.Add(Ui.Heading("Palette")); body.Children.Add(colors);
            var operations = new UniformGrid { Columns = 4, Margin = new Thickness(0, 10, 0, 0) };
            undo = Ui.Button("↶", () => app.Execute("Undo"), "Undo · Ctrl+Alt+Z"); redo = Ui.Button("↷", () => app.Execute("Redo"), "Redo · Ctrl+Alt+Y");
            BindHover(undo, "Undo", "Undo"); BindHover(redo, "Redo", "Redo");
            var clearButton = Ui.Button("Clear", () => app.Execute("Clear"), "Clear all layers · undo supported · right-click to clear only the active layer");
            clearButton.Content = Ui.Symbol("trash");
            BindHover(clearButton, "Clear annotations", "Clear", "Undo supported; right-click to clear the active layer.");
            clearButton.ContextMenu = new ContextMenu(); clearButton.ContextMenu.Items.Add(DockCommand("Clear active layer", "ClearLayer"));
            visibility = Ui.Button("Hide / show all annotations", () => app.Execute("Visibility"));
            operations.Children.Add(undo); operations.Children.Add(redo); operations.Children.Add(clearButton); operations.Children.Add(visibility); body.Children.Add(operations);
            var save = new UniformGrid { Columns = 3 }; save.Children.Add(CommandButton("Open", "Open"));
            var saveButton = Ui.Button("Save", () => app.Execute("Save"), "Save editable session · right-click for Save as or Quick save");
            BindHover(saveButton, "Save editable session", "Save", "Right-click for Save as or Quick save.");
            saveButton.ContextMenu = new ContextMenu();
            foreach (var choice in new[] { "Save as…", "Quick save" })
            {
                string action = choice.StartsWith("Save") ? "SaveAs" : "QuickSave";
                saveButton.ContextMenu.Items.Add(DockCommand(choice, action));
            }
            save.Children.Add(saveButton); save.Children.Add(CommandButton("Export…", "Export")); body.Children.Add(save);
            var advanced = new UniformGrid { Columns = 4 };
            freeze = Ui.Button("Freeze", () => app.Execute("Freeze"), "Explicitly capture the desktop into memory; click again to return live");
            spotlight = Ui.Button("Spotlight", () => app.Execute("Spotlight"), "Dim around a moving spotlight");
            BindHover(freeze, "Freeze / live desktop", "Freeze"); BindHover(spotlight, "Spotlight", "Spotlight");
            advanced.Children.Add(freeze); advanced.Children.Add(spotlight); advanced.Children.Add(CommandButton("Grid", "Grid", "Line + Shift snaps to 45°")); advanced.Children.Add(CommandButton("Layers", "Layers"));
            foreach (Button button in advanced.Children) button.Padding = new Thickness(4, 7, 4, 7); body.Children.Add(advanced);
            var resetZoom = Ui.Button("1:1", () => app.Execute("ZoomReset"), "Reset annotation zoom · right-click for preset levels");
            BindHover(resetZoom, "Reset zoom", "ZoomReset", "Right-click for preset levels.");
            resetZoom.ContextMenu = new ContextMenu();
            foreach (double preset in new[] { .25, .5, .75, 1, 1.25, 1.5, 2, 3, 4 })
            {
                double chosen = preset; resetZoom.ContextMenu.Items.Add(DockCommand((preset * 100) + "%", () => app.SetZoom(chosen)));
            }
            var zoomRow = Ui.Row(CommandButton("−", "ZoomOut", "Zoom out"), CommandButton("+", "ZoomIn", "Zoom in"), resetZoom, zoomLabel);
            body.Children.Add(zoomRow);
            var footer = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
            var exit = CommandButton("Exit", "Exit"); exit.Padding = new Thickness(8, 3, 8, 3); DockPanel.SetDock(exit, Dock.Right); footer.Children.Add(exit); footer.Children.Add(status); body.Children.Add(footer);
            body.Children.Add(Ui.Text("Esc / right-click: interact with desktop", 10, true));
            app.StateChanged += UpdateState; Closed += (s, e) => { app.StateChanged -= UpdateState; hideTimer.Stop(); };
            hideTimer.Tick += (s, e) => { hideTimer.Stop(); if (app.Preferences.AutoHide && !IsMouseOver && !dockMenuOpen) SetCollapsed(true); };
            MouseLeave += (s, e) => { if (app.Preferences.AutoHide) hideTimer.Start(); };
            MouseEnter += (s, e) => { hideTimer.Stop(); SetCollapsed(false); };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { app.SetMode(InputMode.ClickThrough); e.Handled = true; } };
            Closing += OnClosing;
            Activated += (s, e) => app.QueueToolbarRaise(); Deactivated += (s, e) => app.QueueToolbarRaise();
            IsVisibleChanged += (s, e) => app.QueueToolbarRaise();
            LocationChanged += (s, e) => app.InvalidateDrawing(); SizeChanged += (s, e) => app.InvalidateDrawing();
            ContextMenuOpening += (s, e) => Dispatcher.BeginInvoke(new Action(app.InvalidateDrawing));
            ContextMenuClosing += (s, e) => Dispatcher.BeginInvoke(new Action(app.InvalidateDrawing));
            ToolTipOpening += (s, e) => Dispatcher.BeginInvoke(new Action(app.InvalidateDrawing));
            ToolTipClosing += (s, e) => Dispatcher.BeginInvoke(new Action(app.InvalidateDrawing));
            Loaded += (s, e) =>
            {
                Native.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, (int)app.Preferences.Left, (int)app.Preferences.Top, 0, 0, 1 | 4 | 0x10); ClampToDesktop(); app.QueueToolbarRaise();
            };
            BuildPocketDock(); ApplyLayout(); UpdateState();
        }
        private static string ToolDescription(Tool tool)
        {
            switch (tool)
            {
                case Tool.Select: return "Select / move / resize · double-click text to edit";
                case Tool.Eraser: return "Eraser · right-click for whole objects or partial ink · active layer only";
                case Tool.Laser: return "Temporary laser ink · right-click for preservation";
                case Tool.Line: return "Line / ruler · Shift snaps to 45°";
                case Tool.Rectangle: case Tool.Ellipse: return tool + " · Shift constrains proportions";
                default: return tool.ToString();
            }
        }
        private void OnClosing(object sender, CancelEventArgs e) { if (Application.Current.ShutdownMode != ShutdownMode.OnExplicitShutdown) return; e.Cancel = true; Hide(); }
        public void ApplyPreferences()
        {
            ApplyLayout(); layouts.LayoutTransform = new ScaleTransform(app.Preferences.ToolbarScale, app.Preferences.ToolbarScale); Opacity = app.Preferences.ToolbarOpacity;
            Topmost = app.KeepToolbarAboveApps;
            SetCollapsed(false); UpdateState(); Dispatcher.BeginInvoke(new Action(ClampToDesktop));
        }
        private void UpdateState()
        {
            syncing = true;
            try
            {
                Topmost = app.KeepToolbarAboveApps;
                foreach (var hint in hoverHints) hint.Key.ToolTip = hint.Value();
                modes.SelectedIndex = (int)app.Mode;
                foreach (var pair in toolButtons) Ui.SetActive(pair.Value, pair.Key == app.Tool && app.Mode == InputMode.Drawing);
                size.Value = Math.Min(size.Maximum, app.Preferences.PenWidth); sizeLabel.Text = app.Preferences.PenWidth.ToString("0.#") + " px";
                undo.IsEnabled = app.Document.CanUndo; redo.IsEnabled = app.Document.CanRedo;
                UpdateVisibilityButton(visibility);
                zoomLabel.Text = Math.Round(app.Zoom * 100) + "%";
                status.Text = app.Status; status.ToolTip = app.Status;
                Ui.SetActive(freeze, app.Frozen); Ui.SetActive(spotlight, app.Spotlight); UpdateDockState();
                string signature = app.Preferences.Color + string.Join(",", app.Preferences.Favorites);
                if (signature != paletteSignature)
                {
                    paletteSignature = signature; colors.Children.Clear();
                    foreach (var color in app.Preferences.Favorites.Take(7))
                    {
                        string c = color; var button = Ui.Button(c, () => app.SetColor(c), c);
                        button.Content = null; button.Width = 27; button.Height = 27; button.Padding = new Thickness(0); button.Margin = new Thickness(3);
                        button.Background = new SolidColorBrush(ColorsEx.Parse(c)); button.BorderThickness = new Thickness(c == app.Preferences.Color ? 3 : 1);
                        colors.Children.Add(button);
                    }
                    palettePicker = Ui.Button("+", () => app.Execute("Color"), "Custom color, opacity and saved palettes"); palettePicker.Width = 31; palettePicker.Height = 27; palettePicker.Padding = new Thickness(0); colors.Children.Add(palettePicker);
                }
                palettePicker.ToolTip = app.ToolTip("Custom colors and palettes", "Color");
            }
            finally { syncing = false; }
        }
        public void RememberPosition()
        {
            var rect = Native.Bounds(this); app.Preferences.Left = rect.Left; app.Preferences.Top = rect.Top;
        }
        internal Rect InputBounds
        {
            get
            {
                if (!IsVisible || !IsLoaded) return Rect.Empty;
                var panel = (FrameworkElement)Content; var dpi = VisualTreeHelper.GetDpi(panel);
                if (panel.ActualWidth <= 0 || panel.ActualHeight <= 0) return Rect.Empty;
                return new Rect(panel.PointToScreen(new Point()), new Size(panel.ActualWidth * dpi.DpiScaleX, panel.ActualHeight * dpi.DpiScaleY));
            }
        }
        public void ClampToDesktop()
        {
            if (!IsLoaded) return;
            var r = Native.Bounds(this); var dpi = VisualTreeHelper.GetDpi(this);
            int visibleWidth = Math.Max(1, (int)Math.Ceiling(((FrameworkElement)Content).ActualWidth * dpi.DpiScaleX));
            var screen = Forms.Screen.FromRectangle(new System.Drawing.Rectangle(r.Left, r.Top, visibleWidth, r.Height)).WorkingArea;
            scroll.MaxHeight = Math.Max(100, (screen.Height - 24) / dpi.DpiScaleY);
            int x = Math.Max(screen.Left, Math.Min(r.Left, screen.Right - visibleWidth));
            int y = Math.Max(screen.Top, Math.Min(r.Top, screen.Bottom - r.Height));
            if (app.Preferences.PinToEdge) x = Math.Abs(x - screen.Left) <= Math.Abs(screen.Right - (x + visibleWidth)) ? screen.Left : screen.Right - visibleWidth;
            Native.SetWindowPos(new WindowInteropHelper(this).Handle, IntPtr.Zero, x, y, 0, 0, 1 | 4 | 0x10);
        }
    }
}
