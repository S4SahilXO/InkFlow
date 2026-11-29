using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Threading;
using InkFlow.Core;
using InkFlow.Models;
using InkFlow.UI;
using InkFlow.Windows;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace InkFlow.Services
{
    public sealed class AppController : IDisposable
    {
        public Preferences Preferences { get; private set; }
        public Document Document { get; } = new Document();
        public Tool Tool { get; private set; } = Tool.FinePen;
        public InputMode Mode { get; private set; } = InputMode.Normal;
        public bool AnnotationsVisible { get; private set; } = true;
        public bool Fill { get; set; }
        public double Zoom { get; private set; } = 1;
        public bool Spotlight { get; private set; }
        public bool Grid { get; private set; }
        public bool Frozen => overlays.Any(o => o.FrozenImage != null);
        public bool Busy { get; private set; }
        public bool KeepToolbarAboveApps => Preferences?.Topmost == true || Mode == InputMode.Drawing;
        public Point Pointer { get; private set; }
        public Annotation Selected { get; set; }
        public int ActiveLayerId { get; set; }
        public IEnumerable<Annotation> VisibleItems => Document.VisibleItems.Where(a => a != editingText);
        public bool EditingText => activeDialog is OnScreenTextWindow;
        public bool CanEditLayer => Document.Layers.Any(l => l.Id == ActiveLayerId && l.Visible && !l.Locked);
        public bool IsEditable(Annotation a) => Document.Layers.Any(l => l.Id == a.LayerId && l.Visible && !l.Locked);
        public string Status { get; private set; } = "Ready · offline and private";
        public List<string> ShortcutErrors { get; private set; } = new List<string>();
        public IReadOnlyList<DrawingOverlayWindow> Overlays => overlays;
        public IReadOnlyList<Annotation> Lasers => lasers.Keys.ToArray();
        public event Action StateChanged;
        private readonly List<DrawingOverlayWindow> overlays = new List<DrawingOverlayWindow>();
        private readonly Dictionary<Annotation, DateTime> lasers = new Dictionary<Annotation, DateTime>();
        private readonly DispatcherTimer laserTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(80) };
        private readonly DispatcherTimer autosaveTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        private MainToolbarWindow toolbar;
        private ShortcutService shortcuts;
        private ForegroundWatcher foreground;
        private bool toolbarRaisePending;
        private Forms.NotifyIcon tray;
        private System.Drawing.Icon trayIcon;
        private bool exiting, disposed;
        private bool autosavePending;
        private string sessionPath;
        private bool sessionProtected;
        private Window activeDialog;
        private Annotation editingText;
        public void Start()
        {
            string warning = null;
            try { Preferences = Storage.LoadPreferences(); }
            catch (Exception ex) { Preferences = new Preferences(); warning = "Preferences could not be loaded; defaults are in use.\n" + ex.Message; }
            foreach (var pair in Preferences.DefaultShortcuts()) if (!Preferences.Shortcuts.ContainsKey(pair.Key)) Preferences.Shortcuts[pair.Key] = pair.Value;
            Ui.Theme(Preferences.LightTheme);
            toolbar = new MainToolbarWindow(this); Application.Current.MainWindow = toolbar; toolbar.Show();
            shortcuts = new ShortcutService(new WindowInteropHelper(toolbar).Handle); shortcuts.Invoked += Execute;
            RebuildDisplays(); ApplyPreferences();
            try { foreground = new ForegroundWatcher(QueueToolbarRaise); }
            catch (System.ComponentModel.Win32Exception ex) { warning = (warning == null ? "" : warning + "\n") + ex.Message; }
            Document.Changed += DocumentChanged;
            laserTimer.Tick += ExpireLasers;
            autosaveTimer.Tick += (s, e) =>
            {
                if (!Preferences.Autosave || !autosavePending || Busy) return;
                try { Storage.SaveSession(Storage.AutosavePath, MakeSession(), Preferences.ProtectSessions || sessionProtected || Storage.IsProtectedSession(Storage.AutosavePath)); autosavePending = false; }
                catch (Exception ex) { autosaveTimer.Stop(); Notify("Autosave stopped: " + ex.Message); }
            };
            autosaveTimer.Start(); CreateTray(); SystemEvents.DisplaySettingsChanged += DisplaySettingsChanged;
            if (warning != null) MessageBox.Show(toolbar, warning, "InkFlow startup", MessageBoxButton.OK, MessageBoxImage.Warning);
            if (ShortcutErrors.Count > 0) MessageBox.Show(toolbar, "These global shortcuts are unavailable or invalid. Change them in Settings → Shortcuts.\n\n" + string.Join("\n", ShortcutErrors), "InkFlow shortcut conflicts", MessageBoxButton.OK, MessageBoxImage.Warning);
            if (Preferences.Autosave && File.Exists(Storage.AutosavePath) && MessageBox.Show(toolbar, "Restore your locally autosaved annotations?", "InkFlow recovery", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
                Guard(() => { var session = Storage.LoadSession(Storage.AutosavePath, out bool protectedRecovery); Document.Load(session.Annotations, session.Layers); sessionProtected = protectedRecovery; SetMode(InputMode.ClickThrough); });
        }
        private void DocumentChanged()
        {
            if (Selected != null && !Document.Items.Contains(Selected)) Selected = null;
            if (Selected != null && !IsEditable(Selected)) Selected = null;
            if (!Document.Layers.Any(l => l.Id == ActiveLayerId)) ActiveLayerId = Document.Layers[0].Id;
            autosavePending = true; Refresh();
        }
        public void Notify(string text) { Status = text; StateChanged?.Invoke(); }
        public string ToolTip(string name, string action = null, string detail = null) => ToolHints.Text(name, action, Preferences.Shortcuts, detail, ShortcutErrors);
        public void InvalidateDrawing() { foreach (var overlay in overlays) overlay.Surface.InvalidateVisual(); }
        public void Refresh() { InvalidateDrawing(); StateChanged?.Invoke(); }
        public IReadOnlyList<Rect> GetUiExclusions()
        {
            if (toolbar == null || !toolbar.IsLoaded) return new Rect[0];
            var handles = new HashSet<IntPtr>(overlays.Select(o => new WindowInteropHelper(o).Handle));
            var textEditor = activeDialog as OnScreenTextWindow;
            if (textEditor != null) handles.Add(new WindowInteropHelper(textEditor).Handle);
            var regions = Native.VisibleUiBounds(new WindowInteropHelper(toolbar).Handle, handles);
            var bounds = toolbar.InputBounds; if (!bounds.IsEmpty) regions.Add(bounds);
            if (textEditor != null && !textEditor.FormatBounds.IsEmpty) regions.Add(textEditor.FormatBounds);
            return regions;
        }
        public void SetPointer(Point point)
        {
            Pointer = point;
            if (Spotlight) foreach (var overlay in overlays) overlay.Surface.InvalidateVisual();
        }
        public void SetTool(Tool tool) { Tool = tool; SetMode(InputMode.Drawing); Notify(tool == Tool.Select ? "Drag to move · corner to resize · double-click text to edit" : tool.ToString()); }
        public void SetMode(InputMode mode)
        {
            if (Busy || activeDialog != null) return;
            CancelInput();
            Mode = mode; if (mode == InputMode.Drawing) AnnotationsVisible = true;
            if (mode != InputMode.Drawing) foreach (var overlay in overlays) overlay.FrozenImage = null;
            foreach (var overlay in overlays) overlay.UpdateMode();
            if (shortcuts != null && !shortcuts.SetEscapeEnabled(mode == InputMode.Drawing)) Notify("Escape shortcut is unavailable; use Ctrl+Alt+Escape or the toolbar.");
            Refresh();
        }
        public void EmergencyPassThrough()
        {
            Busy = false; activeDialog = null; Mode = InputMode.ClickThrough;
            foreach (var overlay in overlays) { overlay.FrozenImage = null; overlay.Surface.Cancel(); overlay.UpdateMode(); }
            shortcuts?.SetEscapeEnabled(false); Refresh();
        }
        public void SetColor(string color)
        {
            Preferences.Color = ColorsEx.Parse(color).ToString();
            Preferences.RecentColors.Remove(Preferences.Color); Preferences.RecentColors.Insert(0, Preferences.Color);
            while (Preferences.RecentColors.Count > 12) Preferences.RecentColors.RemoveAt(12);
            SavePreferences(); Refresh();
        }
        public Annotation NewAnnotation(Tool tool)
        {
            double multiplier = tool == Tool.BoldPen ? 2.5 : tool == Tool.Highlighter ? 6 : tool == Tool.Marker ? 4 : 1;
            return new Annotation { Tool = tool, LayerId = ActiveLayerId, Color = Preferences.Color, Width = Math.Min(200, Preferences.PenWidth * multiplier), Opacity = Preferences.PenOpacity * (tool == Tool.Highlighter ? .32 : tool == Tool.Marker ? .85 : 1), Fill = Fill };
        }
        public bool CanAdd(int points)
        {
            if (Document.Items.Count >= 10000 || Document.Items.Sum(a => (long)a.Points.Count) + points > 500000) { Notify("Document limit reached. Save and clear before continuing."); return false; }
            return true;
        }
        public void Add(Annotation item)
        {
            if (item.Tool == Tool.Laser)
            {
                if (lasers.Count >= 100) lasers.Remove(lasers.Keys.First());
                lasers[item] = DateTime.UtcNow.AddSeconds(Preferences.LaserSeconds); laserTimer.Start(); Refresh();
            }
            else if (CanEditLayer && CanAdd(item.Points.Count)) Document.Add(item);
        }
        private void ExpireLasers(object sender, EventArgs e)
        {
            foreach (var a in lasers.Where(p => p.Value <= DateTime.UtcNow).Select(p => p.Key).ToArray()) lasers.Remove(a);
            if (lasers.Count == 0) laserTimer.Stop(); Refresh();
        }
        public double LaserOpacity(Annotation annotation)
        {
            DateTime expires;
            return lasers.TryGetValue(annotation, out expires) ? Math.Max(0, Math.Min(1, (expires - DateTime.UtcNow).TotalSeconds / Math.Min(.6, Preferences.LaserSeconds))) : 0;
        }
        private void PreserveLasers()
        {
            if (!CanEditLayer) { Notify("Choose a visible, unlocked layer first."); return; }
            var saved = lasers.Keys.Select(a => { var copy = a.Clone(); copy.Tool = Tool.FinePen; copy.LayerId = ActiveLayerId; return copy; }).ToList();
            if (saved.Count == 0) { Notify("No temporary laser strokes to preserve."); return; }
            if (Document.Items.Count + saved.Count > 10000 || Document.Items.Sum(a => (long)a.Points.Count) + saved.Sum(a => (long)a.Points.Count) > 500000) { Notify("Document limit reached."); return; }
            Document.AddRange(saved);
            lasers.Clear(); laserTimer.Stop(); Notify("Laser strokes preserved as editable ink"); Refresh();
        }
        public void Execute(string action)
        {
            if (Busy || activeDialog != null) return;
            Guard(() =>
            {
                Tool tool;
                if (Enum.TryParse(action, out tool)) { SetTool(tool); return; }
                switch (action)
                {
                    case "ToggleDrawing": SetMode(Mode == InputMode.Drawing ? InputMode.ClickThrough : InputMode.Drawing); break;
                    case "Cancel": SetMode(InputMode.ClickThrough); break;
                    case "Visibility":
                        bool show = Mode == InputMode.Normal || !AnnotationsVisible;
                        SetMode(InputMode.ClickThrough); AnnotationsVisible = show;
                        Notify(show ? "Annotations shown" : "Annotations hidden · click the eye to restore"); Refresh(); break;
                    case "Undo": CancelInput(); Document.Undo(); break;
                    case "Redo": CancelInput(); Document.Redo(); break;
                    case "Clear": CancelInput(); lasers.Clear(); laserTimer.Stop(); Selected = null; Document.Clear(); Refresh(); break;
                    case "ClearLayer": CancelInput(); if (CanEditLayer) Document.Remove(Document.Items.Where(a => a.LayerId == ActiveLayerId).ToArray()); else Notify("Unlock and show this layer before clearing it."); break;
                    case "Layers": ShowDialog(new LayersWindow(this)); break;
                    case "PreserveLaser": PreserveLasers(); break;
                    case "Color": ShowDialog(new ColorPickerWindow(this)); break;
                    case "Settings": ShowDialog(new SettingsWindow(this)); break;
                    case "TextStyle": ShowDialog(new TextEditorWindow(this, null, new Point(0, 0), true)); break;
                    case "Thicker": Preferences.PenWidth = Math.Min(100, Preferences.PenWidth + 1); Refresh(); break;
                    case "Thinner": Preferences.PenWidth = Math.Max(.5, Preferences.PenWidth - 1); Refresh(); break;
                    case "ZoomIn": SetZoom(Zoom * 1.25); break;
                    case "ZoomOut": SetZoom(Zoom / 1.25); break;
                    case "ZoomReset": SetZoom(1); break;
                    case "Toolbar": ToggleToolbar(); break;
                    case "Save": SaveSession(false); break;
                    case "SaveAs": SaveSession(true); break;
                    case "Open": OpenSession(); break;
                    case "QuickSave": QuickSave(); break;
                    case "Export": ShowDialog(new ExportWindow(this)); break;
                    case "Freeze": _ = ToggleFreezeAsync(); break;
                    case "Spotlight": Spotlight = !Spotlight; if (Spotlight) SetMode(InputMode.Drawing); Refresh(); break;
                    case "Grid": Grid = !Grid; Refresh(); break;
                    case "Exit": Exit(); break;
                }
            });
        }
        private void CancelInput() { foreach (var overlay in overlays) overlay.Surface.Cancel(); }
        public void SetZoom(double value)
        {
            if (!ColorsEx.Finite(value)) throw new ArgumentOutOfRangeException(nameof(value), "Zoom must be finite.");
            CancelInput(); Zoom = Math.Max(.25, Math.Min(4, value)); Refresh(); Notify("Annotation zoom " + Math.Round(Zoom * 100) + "% · desktop unchanged");
        }
        public Annotation TextDefaults
        {
            get => Preferences.TextStyle ?? new Annotation { Tool = Tool.Text };
            set
            {
                var style = value.Clone(); style.Tool = Tool.Text; style.Text = ""; style.Points.Clear(); style.LayerId = 0;
                Preferences.TextStyle = style; SavePreferences();
            }
        }
        public bool ApplyText(Annotation existing, Annotation candidate)
        {
            if (candidate == null || candidate.Tool != Tool.Text || string.IsNullOrWhiteSpace(candidate.Text)) return false;
            Storage.Validate(new Session { Annotations = new List<Annotation> { candidate }, Layers = Document.Layers.Select(l => l.Clone()).ToList() });
            if (existing != null && (!Document.Items.Contains(existing) || !IsEditable(existing))) return false;
            if (existing == null && (!CanEditLayer || candidate.LayerId != ActiveLayerId || !CanAdd(candidate.Points.Count))) return false;
            if (existing != null && (existing.Tool != Tool.Text || candidate.LayerId != existing.LayerId)) return false;
            if (existing == null) Document.Add(candidate); else if (!Document.Replace(existing, candidate)) return false;
            var style = candidate.Clone(); style.TextWidth = TextDefaults.TextWidth; style.TextHeight = TextDefaults.TextHeight;
            Selected = candidate; TextDefaults = style; Refresh(); return true;
        }
        public void EditText(Annotation existing, Point location, DrawingOverlayWindow source)
        {
            if (activeDialog != null || Busy || Mode != InputMode.Drawing || (Tool != Tool.Text && Tool != Tool.Select) || (existing == null ? !CanEditLayer : !IsEditable(existing))) return;
            editingText = existing; var selected = Selected; Selected = null;
            try { ShowDialog(new OnScreenTextWindow(this, existing, location, source.Display.Bounds)); }
            finally { editingText = null; if (Selected == null && selected != null && Document.Items.Contains(selected)) Selected = selected; Refresh(); }
        }
        public bool? ShowDialog(Window dialog)
        {
            if (activeDialog != null) { activeDialog.Activate(); return false; }
            bool inlineText = dialog is OnScreenTextWindow;
            var frozenViews = overlays.Where(o => !inlineText && o.FrozenImage != null && o.IsVisible).ToArray();
            foreach (var overlay in overlays) { overlay.Surface.Cancel(); overlay.PassThrough(!inlineText); if (frozenViews.Contains(overlay)) overlay.Hide(); }
            shortcuts?.SetEscapeEnabled(false); activeDialog = dialog;
            InvalidateDrawing();
            try { return dialog.ShowDialog(); }
            finally { activeDialog = null; foreach (var overlay in frozenViews) overlay.Show(); foreach (var overlay in overlays) overlay.UpdateMode(); shortcuts?.SetEscapeEnabled(Mode == InputMode.Drawing); }
        }
        private T WithModal<T>(Func<T> action)
        {
            Busy = true;
            var frozenViews = overlays.Where(o => o.FrozenImage != null && o.IsVisible).ToArray();
            foreach (var overlay in overlays) { overlay.Surface.Cancel(); overlay.PassThrough(true); if (frozenViews.Contains(overlay)) overlay.Hide(); }
            shortcuts?.SetEscapeEnabled(false);
            try { return action(); }
            finally { Busy = false; foreach (var overlay in frozenViews) overlay.Show(); foreach (var overlay in overlays) overlay.UpdateMode(); shortcuts?.SetEscapeEnabled(Mode == InputMode.Drawing); }
        }
        public void ApplyPreferences()
        {
            Storage.ValidatePreferences(Preferences); Ui.Theme(Preferences.LightTheme); toolbar.ApplyPreferences();
            ShortcutErrors = shortcuts.Register(Preferences.Shortcuts); shortcuts.SetEscapeEnabled(Mode == InputMode.Drawing); Refresh();
        }
        public void ReplacePreferences(Preferences preferences)
        {
            Storage.ValidatePreferences(preferences); Storage.Write(Storage.SettingsPath, preferences);
            Preferences = preferences; ApplyPreferences();
        }
        public void SavePreferences() => Guard(() => { Storage.ValidatePreferences(Preferences); Storage.Write(Storage.SettingsPath, Preferences); });
        private Session MakeSession() => new Session
        {
            SavedUtc = DateTime.UtcNow.ToString("O"), Annotations = Document.Items.ToList(), Layers = Document.Layers.Select(l => l.Clone()).ToList(),
            Displays = overlays.Select(o => new DisplayInfo { Name = o.Display.DeviceName, Left = o.Display.Bounds.Left, Top = o.Display.Bounds.Top, Width = o.Display.Bounds.Width, Height = o.Display.Bounds.Height }).ToList()
        };
        public bool SaveSession(bool saveAs)
        {
            var path = sessionPath;
            if (saveAs || path == null)
            {
                var dialog = new SaveFileDialog { Title = "Save editable annotations", Filter = "InkFlow session (*.inkflow)|*.inkflow", DefaultExt = ".inkflow", FileName = "Annotations.inkflow" };
                if (WithModal(() => dialog.ShowDialog(toolbar)) != true) return false;
                path = dialog.FileName;
            }
            var session = MakeSession(); bool protect = Preferences.ProtectSessions || sessionProtected || Storage.IsProtectedSession(path);
            Storage.SaveSession(path, session, protect); sessionPath = path; sessionProtected = protect;
            Document.MarkSaved(); Notify("Saved " + Path.GetFileName(path)); return true;
        }
        private bool ConfirmDiscard()
        {
            if (!Document.Dirty) return true;
            var result = WithModal(() => MessageBox.Show(toolbar, "Save your annotations before continuing?", "InkFlow unsaved annotations", MessageBoxButton.YesNoCancel, MessageBoxImage.Question));
            return result == MessageBoxResult.No || (result == MessageBoxResult.Yes && SaveSession(false));
        }
        private void OpenSession()
        {
            if (!ConfirmDiscard()) return;
            var dialog = new OpenFileDialog { Title = "Open InkFlow annotations", Filter = "InkFlow session (*.inkflow)|*.inkflow|JSON (*.json)|*.json" };
            if (WithModal(() => dialog.ShowDialog(toolbar)) != true) return;
            var session = Storage.LoadSession(dialog.FileName, out bool protectedFile); Document.Load(session.Annotations, session.Layers); sessionPath = dialog.FileName; sessionProtected = protectedFile;
            Zoom = 1; SetMode(InputMode.ClickThrough); Notify("Opened " + Path.GetFileName(sessionPath));
        }
        private void QuickSave()
        {
            if (string.IsNullOrWhiteSpace(Preferences.QuickSaveFolder)) { SaveSession(false); return; }
            var path = Path.Combine(Preferences.QuickSaveFolder, "InkFlow-" + DateTime.Now.ToString("yyyyMMdd-HHmmss-fff") + "-" + Guid.NewGuid().ToString("N").Substring(0, 8) + ".inkflow");
            var session = MakeSession(); bool protect = Preferences.ProtectSessions || sessionProtected;
            Storage.SaveSession(path, session, protect, overwrite: false); sessionProtected = protect; Document.MarkSaved(); Notify("Quick-saved annotations");
        }
        public async Task ExportAsync(string path, ExportKind kind, bool jpeg)
        {
            if (Busy) return;
            try
            {
                var image = kind == ExportKind.Annotations ? CaptureService.Render(this, null, true, jpeg) : await CaptureDesktopAsync(kind == ExportKind.Combined);
                CaptureService.Save(path, image, jpeg); Notify("Exported " + Path.GetFileName(path));
            }
            catch (Exception ex) { Report(ex); }
        }
        private async Task<System.Windows.Media.Imaging.BitmapSource> CaptureDesktopAsync(bool annotations)
        {
            Busy = true; bool toolbarVisible = toolbar.IsVisible;
            try
            {
                toolbar.Hide(); foreach (var o in overlays) o.Hide();
                await Task.Delay(160);
                var background = Frozen ? CaptureService.FrozenDesktop(this) : CaptureService.CaptureDesktop();
                return annotations ? CaptureService.Render(this, background, true, false) : background;
            }
            finally
            {
                Busy = false; foreach (var o in overlays) { o.Show(); o.UpdateMode(); }
                shortcuts?.SetEscapeEnabled(Mode == InputMode.Drawing);
                if (toolbarVisible) toolbar.Show(); BringToolbarForward();
            }
        }
        private async Task ToggleFreezeAsync()
        {
            if (Frozen) { foreach (var o in overlays) o.FrozenImage = null; Refresh(); Notify("Live desktop"); return; }
            try
            {
                var capture = await CaptureDesktopAsync(false);
                var desktop = Forms.SystemInformation.VirtualScreen;
                foreach (var o in overlays) o.SetFrozen(capture, desktop);
                SetMode(InputMode.Drawing); Notify("Frozen view · memory only · Freeze again to return live");
            }
            catch (Exception ex) { Report(ex); }
        }
        private void DisplaySettingsChanged(object sender, EventArgs e) => Application.Current.Dispatcher.BeginInvoke(new Action(() => { if (!disposed && !Busy) RebuildDisplays(); }));
        private void RebuildDisplays()
        {
            foreach (var o in overlays) o.Close(); overlays.Clear();
            foreach (var screen in Forms.Screen.AllScreens) { var o = new DrawingOverlayWindow(this, screen); overlays.Add(o); o.Show(); o.PlaceOnMonitor(); o.UpdateMode(); }
            toolbar.ClampToDesktop(); BringToolbarForward();
        }
        public void BringToolbarForward()
        {
            if (disposed || Busy || activeDialog != null || toolbar == null || !toolbar.IsVisible || !KeepToolbarAboveApps) return;
            toolbar.Topmost = true;
            if (!Native.SetWindowPos(new WindowInteropHelper(toolbar).Handle, new IntPtr(-1), 0, 0, 0, 0, 1 | 2 | 0x10 | 0x200))
                Notify("Windows could not restore the floating toolbar above other apps.");
        }
        public void QueueToolbarRaise()
        {
            if (disposed || toolbarRaisePending || toolbar == null || !toolbar.IsVisible || !KeepToolbarAboveApps || Application.Current.Dispatcher.HasShutdownStarted) return;
            toolbarRaisePending = true;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                toolbarRaisePending = false; BringToolbarForward();
            }));
        }
        public void ToggleToolbar() { if (toolbar.IsVisible) toolbar.Hide(); else { toolbar.Show(); toolbar.Activate(); BringToolbarForward(); } }
        private void CreateTray()
        {
            using (var stream = System.Reflection.Assembly.GetExecutingAssembly().GetManifestResourceStream("InkFlow.Resources.InkFlow.ico")) trayIcon = new System.Drawing.Icon(stream);
            tray = new Forms.NotifyIcon { Icon = trayIcon, Text = "InkFlow · private annotations", Visible = true };
            var menu = new Forms.ContextMenuStrip();
            Action<string, string> add = (label, action) => menu.Items.Add(label, null, (s, e) => Application.Current.Dispatcher.BeginInvoke(new Action(() => Execute(action))));
            add("Show / hide toolbar", "Toolbar"); add("Toggle drawing", "ToggleDrawing");
            foreach (var tool in new[] { Tool.FinePen, Tool.Highlighter, Tool.Laser, Tool.Eraser }) add(tool.ToString(), tool.ToString());
            menu.Items.Add(new Forms.ToolStripSeparator()); add("Settings", "Settings"); add("Exit InkFlow", "Exit");
            tray.ContextMenuStrip = menu; tray.DoubleClick += (s, e) => Application.Current.Dispatcher.BeginInvoke(new Action(ToggleToolbar));
        }
        public void Exit()
        {
            if (exiting || Busy || !ConfirmDiscard()) return;
            exiting = true; toolbar.RememberPosition(); SavePreferences(); Application.Current.Shutdown();
        }
        public void Guard(Action action) { try { action(); } catch (Exception ex) { Report(ex); } }
        private void Report(Exception ex) { EmergencyPassThrough(); Notify(ex.Message); MessageBox.Show(toolbar, ex.Message, "InkFlow", MessageBoxButton.OK, MessageBoxImage.Warning); }
        public void Dispose()
        {
            if (disposed) return; disposed = true;
            SystemEvents.DisplaySettingsChanged -= DisplaySettingsChanged;
            Document.Changed -= DocumentChanged; laserTimer.Stop(); autosaveTimer.Stop(); shortcuts?.Dispose(); foreground?.Dispose();
            if (tray != null) { tray.Visible = false; tray.ContextMenuStrip?.Dispose(); tray.Dispose(); } trayIcon?.Dispose();
            foreach (var o in overlays.ToArray()) o.Close(); overlays.Clear();
        }
    }
}
