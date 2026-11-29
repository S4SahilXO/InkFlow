using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Windows;
using System.Windows.Controls;
using InkFlow.Core;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.UI;

namespace InkFlow.Windows
{
    public sealed class SettingsWindow : Window
    {
        public SettingsWindow(AppController app)
        {
            Ui.Dialog(this, Application.Current.MainWindow, "InkFlow · Settings", 650, 660);
            Preferences draft;
            using (var stream = new MemoryStream())
            {
                var serializer = new DataContractJsonSerializer(typeof(Preferences)); serializer.WriteObject(stream, app.Preferences); stream.Position = 0; draft = (Preferences)serializer.ReadObject(stream);
            }
            var root = new DockPanel { Margin = new Thickness(16) }; Content = root;
            var header = Ui.Text("Settings", 24); DockPanel.SetDock(header, Dock.Top); root.Children.Add(header);
            var footer = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) }; DockPanel.SetDock(footer, Dock.Bottom); root.Children.Add(footer);
            var tabs = new TabControl { Margin = new Thickness(3, 12, 3, 0) }; root.Children.Add(tabs);
            Func<string, StackPanel> tab = title =>
            {
                var panel = new StackPanel { Margin = new Thickness(14) };
                tabs.Items.Add(new TabItem { Header = title, Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } }); return panel;
            };
            var general = tab("Toolbar");
            var layout = new ComboBox { ItemsSource = new[] { "Pocket Dock · narrow rail", "Classic · full tool panel" }, SelectedIndex = draft.ToolbarLayout == "Classic" ? 1 : 0 };
            Ui.Label(general, "Toolbar layout", layout);
            var light = Ui.Check("Light theme", draft.LightTheme); general.Children.Add(light);
            var topmost = Ui.Check("Keep toolbar above other apps", draft.Topmost); general.Children.Add(topmost);
            general.Children.Add(Ui.Text("While drawing, the toolbar stays above the overlay so it remains accessible.", 12, true));
            var pin = Ui.Check("Pin toolbar to the nearest screen edge", draft.PinToEdge); general.Children.Add(pin);
            var autoHide = Ui.Check("Collapse toolbar when the pointer leaves", draft.AutoHide); general.Children.Add(autoHide);
            var scale = new ComboBox { ItemsSource = new[] { "Compact · 80%", "Normal · 100%", "Expanded · 120%" }, SelectedIndex = draft.ToolbarScale < .9 ? 0 : draft.ToolbarScale > 1.1 ? 2 : 1 };
            Ui.Label(general, "Toolbar size", scale);
            var toolbarOpacity = Ui.Slider(.35, 1, draft.ToolbarOpacity, "Toolbar opacity"); Ui.Label(general, "Toolbar opacity", toolbarOpacity);
            general.Children.Add(Ui.Text("Drag the InkFlow heading to move the toolbar. Its physical screen position is remembered. Display changes rebuild one overlay per monitor.", 12, true));
            var pen = tab("Drawing");
            var penSize = Ui.Slider(.5, 100, draft.PenWidth, "Default pen width"); Ui.Label(pen, "Base pen width · 0.5–100 physical pixels", penSize);
            var penOpacity = Ui.Slider(.05, 1, draft.PenOpacity, "Default pen opacity"); Ui.Label(pen, "Stroke opacity", penOpacity);
            var laser = Ui.Slider(.3, 15, draft.LaserSeconds, "Laser duration"); Ui.Label(pen, "Laser lifetime · 0.3–15 seconds", laser);
            var radius = Ui.Slider(30, 600, draft.SpotlightRadius, "Spotlight radius"); Ui.Label(pen, "Spotlight radius · physical pixels", radius);
            var partialEraser = Ui.Check("Partial ink eraser instead of whole-object eraser", draft.PartialEraser); pen.Children.Add(partialEraser);
            pen.Children.Add(Ui.Text("Partial erasing splits freehand ink into editable vector fragments. It leaves shapes/text alone; use whole-object erasing for those. Both modes edit only the active, visible, unlocked layer. Shift constrains shapes; Select moves and resizes annotations.", 12, true));
            pen.Children.Add(Ui.Text("Zoom scales annotations around each display origin (25–400%). With Freeze on, it also magnifies the captured still image. It does not continuously capture the live desktop. Laser ink fades near expiry; Ctrl+Alt+L explicitly preserves active laser strokes.", 12, true));
            var shortcutPanel = tab("Shortcuts");
            shortcutPanel.Children.Add(Ui.Text("Use Ctrl+Alt+P syntax. D1–D5 are number keys; OemPlus / OemMinus are + / −. Leave blank to disable. Escape is temporarily registered during drawing; Ctrl+Alt+Escape is the fallback.", 12, true));
            if (app.ShortcutErrors.Count > 0) shortcutPanel.Children.Add(Ui.Text("Unavailable: " + string.Join(", ", app.ShortcutErrors), 12));
            var shortcutFields = new Dictionary<string, TextBox>();
            foreach (var pair in Preferences.DefaultShortcuts())
            {
                string current; if (!draft.Shortcuts.TryGetValue(pair.Key, out current)) current = "";
                var label = Ui.Text(pair.Key, 12); label.Width = 145;
                var field = Ui.Field(current, pair.Key + " shortcut", 230); shortcutFields[pair.Key] = field;
                shortcutPanel.Children.Add(Ui.Row(label, field));
            }
            var storage = tab("Storage");
            var autosave = Ui.Check("Autosave annotations locally every 30 seconds", draft.Autosave); storage.Children.Add(autosave);
            var protectSessions = Ui.Check("Protect saved sessions with my Windows account (DPAPI)", draft.ProtectSessions); storage.Children.Add(protectSessions);
            storage.Children.Add(Ui.Text("Off by default. Protected sessions are tied to this Windows user/profile and may be unavailable after moving to another account or PC. Keep a plain session copy if portability is required. Saving an already-protected file keeps its protection even if this default is turned off. PNG/JPEG exports are not encrypted.", 12, true));
            storage.Children.Add(Ui.Text("Off by default. Autosave stores vectors and text only, never the desktop. On startup, InkFlow asks before restoring recovery data. Turning this off leaves the last recovery file available for manual removal.", 12, true));
            var folder = Ui.Field(draft.QuickSaveFolder, "Quick save folder"); Ui.Label(storage, "Quick-save folder · blank opens Save dialog", folder);
            var browse = Ui.Button("Browse…", () =>
            {
                using (var dialog = new System.Windows.Forms.FolderBrowserDialog { Description = "Choose a local quick-save folder", ShowNewFolderButton = true })
                    if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK) folder.Text = dialog.SelectedPath;
            }); storage.Children.Add(browse);
            storage.Children.Add(Ui.Text("Session: .inkflow (validated JSON, optionally Windows-protected). Image: PNG or JPEG. Only explicitly preserved laser strokes are persisted as normal ink. Text formatting defaults are remembered without storing typed text in preferences.", 12, true));
            storage.Children.Add(Ui.Heading("Local settings and optional recovery")); storage.Children.Add(Ui.Text(Storage.DataDirectory, 12, true));
            var privacy = tab("Privacy / About");
            privacy.Children.Add(Ui.Text("InkFlow 1.5.0", 23)); privacy.Children.Add(Ui.Text("Private desktop annotations", 13, true));
            privacy.Children.Add(Ui.Heading("Offline by design"));
            privacy.Children.Add(Ui.Text("No accounts, telemetry, advertisements, network clients, uploads, update services or startup registration. No administrator permissions. Captures occur only after Export or Freeze. Frozen images stay in memory and are released when Freeze is turned off or the app exits.", 13));
            privacy.Children.Add(Ui.Heading("Platform")); privacy.Children.Add(Ui.Text("C# · WPF · .NET Framework 4.8.1 · Win32\nNo third-party application dependencies.", 13));
            privacy.Children.Add(Ui.Heading("Limits")); privacy.Children.Add(Ui.Text("Normal desktop windows only; secure desktops and some exclusive fullscreen/protected windows cannot be overlaid or captured. Partial erasing affects ink only. Up to 16 layers; frozen-image magnification rather than live capture. No startup registration. Session coordinates use physical pixels; a changed display layout may place older annotations offscreen. Runtime checks remain required.", 12, true));
            footer.Children.Add(Ui.Button("Cancel", () => Close())); footer.Children.Add(Ui.Button("Save settings", () =>
            {
                var seen = new HashSet<string>();
                foreach (var pair in shortcutFields)
                {
                    string text = pair.Value.Text.Trim(); uint mod, key;
                    if (!ShortcutService.TryParse(text, out mod, out key) || (!string.IsNullOrEmpty(text) && !seen.Add(mod + ":" + key))) { MessageBox.Show(this, "Invalid or duplicate shortcut for " + pair.Key + ". Use Ctrl+Alt+P, or leave it blank."); return; }
                    draft.Shortcuts[pair.Key] = text;
                }
                string saveFolder = folder.Text.Trim();
                if (saveFolder.Length > 0)
                {
                    try { if (!Path.IsPathRooted(saveFolder) || saveFolder.StartsWith(@"\\") || !Directory.Exists(saveFolder)) throw new ArgumentException(); saveFolder = Path.GetFullPath(saveFolder); }
                    catch { MessageBox.Show(this, "Choose an existing local folder for quick save."); return; }
                }
                draft.LightTheme = light.IsChecked == true; draft.Topmost = topmost.IsChecked == true; draft.PinToEdge = pin.IsChecked == true; draft.AutoHide = autoHide.IsChecked == true;
                draft.ToolbarLayout = layout.SelectedIndex == 1 ? "Classic" : "PocketDock";
                draft.ToolbarScale = scale.SelectedIndex == 0 ? .8 : scale.SelectedIndex == 2 ? 1.2 : 1; draft.ToolbarOpacity = toolbarOpacity.Value;
                draft.PenWidth = penSize.Value; draft.PenOpacity = penOpacity.Value; draft.LaserSeconds = laser.Value; draft.SpotlightRadius = radius.Value;
                draft.Autosave = autosave.IsChecked == true; draft.QuickSaveFolder = saveFolder;
                draft.ProtectSessions = protectSessions.IsChecked == true; draft.PartialEraser = partialEraser.IsChecked == true;
                app.Guard(() => { app.ReplacePreferences(draft); DialogResult = true; });
                if (app.ShortcutErrors.Count > 0) MessageBox.Show(Application.Current.MainWindow, "Some shortcuts are already in use:\n" + string.Join("\n", app.ShortcutErrors), "InkFlow shortcut conflicts");
            }));
        }
    }
}
