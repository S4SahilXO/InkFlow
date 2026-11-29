using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using InkFlow.Core;
using InkFlow.Models;
using InkFlow.Services;
using InkFlow.Windows;

internal static class Program
{
    private static int passed, failed;
    private static string directory;
    [STAThread]
    private static int Main(string[] args)
    {
        directory = Path.GetFullPath(args[0]); Directory.CreateDirectory(directory); Storage.DataDirectory = directory;
        Test("RGB and ARGB colors round trip", () => { Check(ColorsEx.Parse("#123456") == Color.FromRgb(18, 52, 86)); Check(ColorsEx.Parse("#80123456").A == 128); });
        Test("Color parser rejects names, invalid hex and whitespace", () => { Color c; foreach (string s in new[] { "red", "#123", "#GG1122", "#123456 ", "file:///x" }) Check(!ColorsEx.TryParse(s, out c)); });
        Test("HSV primary colors", () => { Check(ColorPickerWindow.FromHsv(0, 1, 1) == Colors.Red); Check(ColorPickerWindow.FromHsv(120, 1, 1) == Colors.Lime); Check(ColorPickerWindow.FromHsv(240, 1, 1) == Colors.Blue); });
        Test("Document undo redo and save point", () => { var d = new Document(); d.Add(Ink()); Check(d.Dirty && d.CanUndo); d.MarkSaved(); d.Add(Ink()); d.Undo(); Check(!d.Dirty && d.CanRedo); d.Redo(); Check(d.Dirty && d.Items.Count == 2); });
        Test("Erase preserves z order through undo redo", () => { var d = new Document(); var a = Ink(); var b = Ink(); var c = Ink(); d.Add(a); d.Add(b); d.Add(c); d.Remove(new[] { a, c }); Check(d.Items.Single() == b); d.Undo(); Check(d.Items.SequenceEqual(new[] { a, b, c })); d.Redo(); Check(d.Items.Single() == b); });
        Test("Clear can be undone", () => { var d = new Document(); d.Add(Ink()); d.Add(Ink()); d.Clear(); Check(d.Items.Count == 0); d.Undo(); Check(d.Items.Count == 2); });
        Test("Replace keeps z order and original data", () => { var d = new Document(); var a = Ink(); var b = Ink(); d.Add(a); d.Add(b); var moved = a.Clone(); moved.Points[0].X += 50; d.Replace(a, moved); Check(d.Items[0] == moved && a.Points[0].X == 10); d.Undo(); Check(d.Items[0] == a); });
        Test("Branching invalidates redo", () => { var d = new Document(); d.Add(Ink()); d.Undo(); d.Add(Ink()); Check(!d.CanRedo); });
        Test("History is bounded to 120 operations", () => { var d = new Document(); for (int i = 0; i < 150; i++) d.Add(Ink()); int count = 0; while (d.CanUndo) { d.Undo(); count++; } Check(count == 120 && d.Items.Count == 30); });
        Test("Load resets history and dirty state", () => { var d = new Document(); d.Add(Ink()); d.Load(new[] { Ink() }); Check(!d.CanUndo && !d.CanRedo && !d.Dirty); });
        Test("Session preserves ink, shapes and text", () => { var s = new Session { Annotations = new List<Annotation> { Ink(), Shape(Tool.Arrow), Text() } }; string p = FilePath("roundtrip.inkflow"); Storage.Write(p, s); var loaded = Storage.LoadSession(p); Check(loaded.Annotations.Count == 3 && loaded.Annotations[2].Text == "Hello Ω\nInkFlow"); Check(loaded.Annotations[0].Points[0].Pressure == .7f); });
        Test("Atomic replace saves new content", () => { string p = FilePath("replace.inkflow"); Storage.Write(p, new Session()); Storage.Write(p, new Session { Annotations = new List<Annotation> { Ink() } }); Check(Storage.LoadSession(p).Annotations.Count == 1); Check(!Directory.GetFiles(directory, ".inkflow-*.tmp").Any()); });
        Test("Reject truncated JSON", () => { string p = FilePath("truncated.inkflow"); File.WriteAllText(p, "{\"Version\":1,"); Reject(() => Storage.LoadSession(p)); });
        Test("Reject unknown version", () => Reject(() => Storage.Validate(new Session { Version = 999 })));
        Test("Reject null annotations", () => Reject(() => Storage.Validate(new Session { Annotations = null })));
        Test("Reject unknown tool", () => { var a = Ink(); a.Tool = (Tool)999; RejectAnnotation(a); });
        Test("Reject laser persistence", () => { var a = Ink(); a.Tool = Tool.Laser; RejectAnnotation(a); });
        Test("Reject invalid pressure and nonfinite coordinates", () => { var a = Ink(); a.Points[0].Pressure = 2; RejectAnnotation(a); a = Ink(); a.Points[0].X = double.NaN; RejectAnnotation(a); a.Points[0].Y = double.PositiveInfinity; RejectAnnotation(a); });
        Test("Reject oversized stroke", () => { var a = Ink(); a.Points = Enumerable.Range(0, 20001).Select(i => new InkPoint(i, i)).ToList(); RejectAnnotation(a); });
        Test("Reject oversized session", () => Reject(() => Storage.Validate(new Session { Annotations = Enumerable.Range(0, 10001).Select(i => Ink()).ToList() })));
        Test("Reject oversized input file before JSON parsing", () => { string p = FilePath("large.inkflow"); using (var f = File.Create(p)) f.SetLength(Storage.MaxFileBytes + 1); Reject(() => Storage.LoadSession(p)); });
        Test("Reject external font resource paths", () => { var a = Text(); a.FontFamily = "https://example.invalid/font#Family"; RejectAnnotation(a); a.FontFamily = @"C:\font.ttf#Family"; RejectAnnotation(a); });
        Test("Reject unsafe shape and text dimensions", () => { var a = Shape(Tool.Rectangle); a.Points.RemoveAt(0); RejectAnnotation(a); a = Text(); a.TextWidth = double.NaN; RejectAnnotation(a); });
        Test("Preference and palette persistence", () => { var p = new Preferences(); p.Palettes.Add(new Palette { Name = "Lesson", Colors = new List<string> { "#FF123456" } }); p.Shortcuts["ToggleDrawing"] = "Ctrl+Shift+P"; Storage.Write(Storage.SettingsPath, p); var loaded = Storage.LoadPreferences(); Check(loaded.Palettes[0].Colors[0] == "#FF123456" && loaded.Shortcuts["ToggleDrawing"] == "Ctrl+Shift+P"); });
        Test("Reject invalid preference scale and palette color", () => { var p = new Preferences { ToolbarScale = 20 }; Reject(() => Storage.ValidatePreferences(p)); p = new Preferences(); p.Favorites.Add("invalid"); Reject(() => Storage.ValidatePreferences(p)); });
        Test("Shortcut parser and disabled actions", () => { uint m, k; Check(ShortcutService.TryParse("Ctrl+Alt+P", out m, out k) && m == 3 && k == 80); Check(ShortcutService.TryParse("", out m, out k) && k == 0); Check(ShortcutService.TryParse("Ctrl+Alt+D1", out m, out k) && k == 49); });
        Test("Reject unsafe shortcut syntax", () => { uint m, k; foreach (var s in new[] { "P", "Ctrl+NoSuchKey", "Ctrl+Alt+9999", "Ctrl+LeftCtrl", "Execute+P" }) Check(!ShortcutService.TryParse(s, out m, out k)); });
        Test("Constrained rectangle is square in every direction", () => { foreach (var q in new[] { new Point(40, 25), new Point(-40, 25), new Point(-40, -25), new Point(40, -25) }) { var end = Renderer.Constrain(new Point(), q, Tool.Rectangle, true); Check(Math.Abs(end.X) == Math.Abs(end.Y)); } });
        Test("Line snapping and circle constraint", () => { var end = Renderer.Constrain(new Point(), new Point(100, 5), Tool.Line, true); Check(Math.Abs(end.Y) < .001); end = Renderer.Constrain(new Point(), new Point(100, 5), Tool.Circle, false); Check(end.X == end.Y); });
        Test("Hit test distinguishes shape outline from interior", () => { var a = Shape(Tool.Rectangle); Check(Renderer.Hit(a, new Point(10, 30), 3)); Check(!Renderer.Hit(a, new Point(50, 50), 3)); a.Fill = true; Check(Renderer.Hit(a, new Point(50, 50), 3)); });
        Test("Ink hit test and text bounds", () => { Check(Renderer.Hit(Ink(), new Point(20, 20), 5)); Check(!Renderer.Hit(Ink(), new Point(80, 10), 2)); Check(Text().Bounds.Contains(new Point(40, 40))); });
        Test("Every drawable tool renders and freezes", () => { foreach (Tool tool in Enum.GetValues(typeof(Tool))) { if (tool == Tool.Eraser || tool == Tool.Select) continue; var a = tool == Tool.Text ? Text() : Renderer.IsInk(tool) ? Ink() : Shape(tool); a.Tool = tool; Check(Renderer.Create(a).IsFrozen); } });
        Test("PNG alpha and JPEG encoders produce readable images", () => { var visual = new DrawingVisual(); using (var dc = visual.RenderOpen()) dc.DrawRectangle(Brushes.Red, null, new Rect(8, 8, 20, 20)); var bitmap = new RenderTargetBitmap(40, 40, 96, 96, PixelFormats.Pbgra32); bitmap.Render(visual); string png = FilePath("export.png"); CaptureService.Save(png, bitmap, false); CaptureService.Save(FilePath("export.jpg"), bitmap, true); var image = BitmapFrame.Create(new Uri(png)); byte[] pixel = new byte[4]; image.CopyPixels(new Int32Rect(0, 0, 1, 1), pixel, 4, 0); Check(pixel[3] == 0 && image.PixelWidth == 40); Check(File.ReadAllBytes(FilePath("export.jpg"))[0] == 0xff); });
        Test("Capture export replace is atomic", () => { var image = BitmapSource.Create(1, 1, 96, 96, PixelFormats.Bgra32, null, new byte[] { 0, 0, 255, 255 }, 4); string p = FilePath("overwrite.png"); CaptureService.Save(p, image, false); CaptureService.Save(p, image, false); Check(new FileInfo(p).Length > 0); Check(!Directory.GetFiles(directory, ".inkflow-export-*.tmp").Any()); });
        Test("Partial eraser splits actual ink around a gap", () => { var a = HorizontalInk(); var parts = InkEraser.Erase(a, new Point(50, 30), new Point(50, 70), 6); Check(parts.Count == 2); Check(parts.All(p => !Renderer.Hit(p, new Point(50, 50), 1))); Check(a.Points.Count == 11); });
        Test("Partial eraser preserves style and layer", () => { var a = HorizontalInk(); a.Color = "#FF22D3EE"; a.LayerId = 3; var parts = InkEraser.Erase(a, new Point(50, 30), new Point(50, 70), 6); Check(parts.Count == 2 && parts.All(p => p.Color == a.Color && p.LayerId == 3 && p.Tool == a.Tool && p.Opacity == a.Opacity)); });
        Test("Partial eraser leaves distant ink unchanged", () => { var a = HorizontalInk(); Check(InkEraser.Erase(a, new Point(50, 150), new Point(50, 170), 6).Single() == a); });
        Test("Fragment replacement is one undoable operation with z order", () => { var d = new Document(); var a = Ink(); var b = Ink(); var c = Ink(); d.AddRange(new[] { a, b, c }); var p = a.Clone(); var q = a.Clone(); d.ReplaceMany(new Dictionary<Annotation, List<Annotation>> { [a] = new List<Annotation> { p, q }, [b] = new List<Annotation>() }); Check(d.Items.SequenceEqual(new[] { p, q, c })); d.Undo(); Check(d.Items.SequenceEqual(new[] { a, b, c })); d.Redo(); Check(d.Items.SequenceEqual(new[] { p, q, c })); });
        Test("Layer visibility and order affect rendering enumeration", () => { var d = new Document(); d.SetLayers(new[] { new DrawingLayer { Id = 0 }, new DrawingLayer { Id = 1, Name = "Notes", Visible = false } }); var a = Ink(); var b = Ink(); b.LayerId = 1; d.AddRange(new[] { b, a }); Check(d.VisibleItems.SequenceEqual(new[] { a })); d.SetLayers(new[] { new DrawingLayer { Id = 1, Name = "Notes" }, new DrawingLayer { Id = 0 } }); Check(d.VisibleItems.SequenceEqual(new[] { b, a })); d.Undo(); Check(d.VisibleItems.SequenceEqual(new[] { a })); });
        Test("Layer deletion and content restore with undo", () => { var d = new Document(); d.SetLayers(new[] { new DrawingLayer { Id = 0 }, new DrawingLayer { Id = 7, Name = "Notes", Locked = true } }); var a = Ink(); a.LayerId = 7; d.Add(a); d.SetLayers(new[] { new DrawingLayer { Id = 0 } }); Check(d.Items.Count == 0 && d.Layers.Count == 1); d.Undo(); Check(d.Items.Single() == a && d.Layers.Last().Locked); });
        Test("Legacy version one sessions receive a default layer", () => { string p = FilePath("legacy.inkflow"); File.WriteAllText(p, "{\"Version\":1,\"Annotations\":[]}"); var loaded = Storage.LoadSession(p); Check(loaded.Layers.Count == 1 && loaded.Layers[0].Id == 0 && loaded.Layers[0].Visible); });
        Test("Reject invalid layer references and duplicate IDs", () => { var a = Ink(); a.LayerId = 99; RejectAnnotation(a); Reject(() => Storage.ValidateLayers(new List<DrawingLayer> { new DrawingLayer { Id = 0 }, new DrawingLayer { Id = 0 } })); Reject(() => Storage.ValidateLayers(new List<DrawingLayer>())); });
        Test("Protected sessions use DPAPI and reopen for current user", () => { string p = FilePath("protected.inkflow"); Storage.SaveSession(p, new Session { Annotations = new List<Annotation> { Text() } }, true); Check(Storage.IsProtectedSession(p)); Check(!Encoding.UTF8.GetString(File.ReadAllBytes(p)).Contains("Hello")); Check(Storage.LoadSession(p).Annotations.Single().Text == Text().Text); });
        Test("Tampered protected sessions are rejected", () => { string p = FilePath("tampered.inkflow"); Storage.SaveSession(p, new Session(), true); var bytes = File.ReadAllBytes(p); bytes[bytes.Length - 1] ^= 0xff; File.WriteAllBytes(p, bytes); Reject(() => Storage.LoadSession(p)); });
        Test("Invalid protected save preserves existing destination", () => { string p = FilePath("safe-protected.inkflow"); Storage.SaveSession(p, new Session(), true); var original = File.ReadAllBytes(p); Reject(() => Storage.SaveSession(p, new Session { Version = 999 }, true)); Check(original.SequenceEqual(File.ReadAllBytes(p))); });
        Test("Text defaults cannot leak typed text into preferences", () => { var p = new Preferences { TextStyle = Text() }; Reject(() => Storage.ValidatePreferences(p)); p.TextStyle.Text = ""; p.TextStyle.Points.Clear(); Storage.ValidatePreferences(p); Storage.Write(Storage.SettingsPath, p); Check(Storage.LoadPreferences().TextStyle.Text == ""); });
        Test("Pocket Dock is the default layout", () => { var p = new Preferences(); Check(p.ToolbarLayout == "PocketDock"); Storage.ValidatePreferences(p); });
        Test("Classic toolbar choice survives settings persistence", () => { var p = new Preferences { ToolbarLayout = "Classic", ToolbarScale = 1.2 }; Storage.Write(Storage.SettingsPath, p); var loaded = Storage.LoadPreferences(); Check(loaded.ToolbarLayout == "Classic" && loaded.ToolbarScale == 1.2); });
        Test("Legacy settings receive Pocket Dock without losing preferences", () => { var p = new Preferences { ToolbarLayout = null, Color = "#FF22D3EE", PenWidth = 7 }; Storage.Write(Storage.SettingsPath, p); var loaded = Storage.LoadPreferences(); Check(loaded.ToolbarLayout == "PocketDock" && loaded.Color == "#FF22D3EE" && loaded.PenWidth == 7); });
        Test("Unknown toolbar layouts are rejected", () => Reject(() => Storage.ValidatePreferences(new Preferences { ToolbarLayout = "external://layout" })));
        Test("Stale selection replacement leaves document and history unchanged", () => { var d = new Document(); var a = Ink(); d.Add(a); d.Remove(new[] { a }); Check(!d.Replace(a, a.Clone()) && d.Items.Count == 0); d.Undo(); Check(d.Items.Single() == a); });
        Test("Loading document-owned collections preserves their content", () => { var d = new Document(); d.Add(Ink()); d.Load(d.Items, d.Layers); Check(d.Items.Count == 1 && d.Layers.Count == 1 && !d.Dirty && !d.CanUndo); });
        Test("Rejected document load preserves existing content and history", () => { var d = new Document(); var a = Ink(); d.Add(a); var invalid = Ink(); invalid.LayerId = 99; Reject(() => d.Load(new[] { invalid })); Check(d.Items.Single() == a && d.CanUndo && d.Dirty); });
        Test("Plain session reports an unprotected source", () => { string p = FilePath("source-plain.inkflow"); Storage.SaveSession(p, new Session(), false); var loaded = Storage.LoadSession(p, out bool protectedFile); Check(!protectedFile && loaded.Annotations.Count == 0); });
        Test("Protected session reports protection from the same read", () => { string p = FilePath("source-protected.inkflow"); Storage.SaveSession(p, new Session(), true); var loaded = Storage.LoadSession(p, out bool protectedFile); Check(protectedFile && loaded.Annotations.Count == 0); });
        Test("Create-only plain save cannot overwrite existing data", () => { string p = FilePath("collision-plain.inkflow"); Storage.SaveSession(p, new Session(), false); var original = File.ReadAllBytes(p); Reject(() => Storage.SaveSession(p, new Session { Annotations = new List<Annotation> { Ink() } }, false, overwrite: false)); Check(original.SequenceEqual(File.ReadAllBytes(p))); Check(!Directory.GetFiles(directory, ".inkflow-*.tmp").Any()); });
        Test("Create-only protected save cannot overwrite existing data", () => { string p = FilePath("collision-protected.inkflow"); Storage.SaveSession(p, new Session(), true); var original = File.ReadAllBytes(p); Reject(() => Storage.SaveSession(p, new Session { Annotations = new List<Annotation> { Ink() } }, true, overwrite: false)); Check(original.SequenceEqual(File.ReadAllBytes(p))); });
        Test("Zoom rejects nonfinite values without changing the view", () => { var app = new AppController(); app.SetZoom(2); Reject(() => app.SetZoom(double.NaN)); Check(app.Zoom == 2); Reject(() => app.SetZoom(double.PositiveInfinity)); Check(app.Zoom == 2); app.SetZoom(99); Check(app.Zoom == 4); app.SetZoom(.01); Check(app.Zoom == .25); });
        Test("Atomic replacement survives a brief delete-sharing lock", () =>
        {
            string p = FilePath("brief-lock.inkflow"); Storage.SaveSession(p, new Session(), false);
            using (var held = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                var release = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(120); held.Dispose(); });
                try { Storage.SaveSession(p, new Session { Annotations = new List<Annotation> { Ink() } }, false); }
                finally { release.GetAwaiter().GetResult(); }
            }
            Check(Storage.LoadSession(p).Annotations.Count == 1);
            Check(!Directory.GetFiles(directory, ".inkflow-backup-*.bak").Any());
        });
        Test("Persistent file lock preserves the previous file", () =>
        {
            string p = FilePath("persistent-lock.inkflow"); Storage.SaveSession(p, new Session(), false); var before = File.ReadAllBytes(p);
            using (var held = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.Read))
                Reject(() => Storage.SaveSession(p, new Session { Annotations = new List<Annotation> { Ink() } }, false));
            Check(before.SequenceEqual(File.ReadAllBytes(p)));
        });
        Test("Shortcut display normalizes configured modifiers and key labels", () =>
        {
            Check(ShortcutService.Display("shift+ctrl+f") == "Ctrl + Shift + F");
            Check(ShortcutService.Display("Ctrl+Alt+D1") == "Ctrl + Alt + 1");
            Check(ShortcutService.Display("Ctrl+Alt+OemPlus") == "Ctrl + Alt + Plus");
            Check(ShortcutService.Display("Ctrl+Escape") == "Ctrl + Esc");
            Check(ShortcutService.Display("") == "Not assigned" && ShortcutService.Display("P") == "Invalid shortcut");
        });
        Test("Hover hints follow shortcut overrides and disabled assignments", () =>
        {
            var shortcuts = Preferences.DefaultShortcuts(); shortcuts["FinePen"] = "Ctrl+Shift+F";
            Check(ToolHints.Text("Fine pen", "FinePen", shortcuts).Contains("Ctrl + Shift + F"));
            shortcuts["FinePen"] = ""; Check(ToolHints.Text("Fine pen", "FinePen", shortcuts).Contains("Not assigned"));
            Check(ToolHints.Shortcut("Save", shortcuts) == "Not assigned");
        });
        Test("Hover hints mark only the conflicted action and preserve help", () =>
        {
            var shortcuts = Preferences.DefaultShortcuts(); var conflicts = new[] { "FinePen: Ctrl+Alt+D1" };
            Check(ToolHints.Text("Fine pen", "FinePen", shortcuts, "Right-click for options.", conflicts).EndsWith("(unavailable)\nRight-click for options."));
            Check(!ToolHints.Text("Bold pen", "BoldPen", shortcuts, null, conflicts).Contains("unavailable"));
            Check(ToolHints.ToolName(Tool.FinePen) == "Fine Pen");
        });
        Test("Visibility hides and restores every annotation without changing history", () =>
        {
            using (var controller = new AppController())
            {
                controller.Document.AddRange(new[] { Ink(), Text(), Shape(Tool.Rectangle) }); controller.Document.MarkSaved();
                var original = controller.Document.Items.ToArray(); controller.SetTool(Tool.FinePen);
                controller.Execute("Visibility");
                Check(!controller.AnnotationsVisible && controller.Mode == InputMode.ClickThrough);
                Check(controller.Document.Items.SequenceEqual(original) && !controller.Document.Dirty && controller.Document.CanUndo);
                controller.Execute("Visibility");
                Check(controller.AnnotationsVisible && controller.Mode == InputMode.ClickThrough && controller.Document.Items.SequenceEqual(original));
                Check(!controller.Document.Dirty); controller.Document.Undo(); Check(controller.Document.Items.Count == 0);
            }
        });
        Test("Visibility shows normal-mode annotations on the first click", () =>
        {
            using (var controller = new AppController())
            {
                controller.Document.Add(Text()); Check(controller.Mode == InputMode.Normal);
                controller.Execute("Visibility"); Check(controller.AnnotationsVisible && controller.Mode == InputMode.ClickThrough);
                controller.Execute("Visibility"); Check(!controller.AnnotationsVisible);
                controller.SetTool(Tool.FinePen); Check(controller.AnnotationsVisible && controller.Mode == InputMode.Drawing);
            }
        });
        Test("Input exclusion catches crossing segments without a sample inside the toolbar", () =>
        {
            var regions = new[] { new Rect(100, 100, 52, 500) };
            Check(InputRegions.Crosses(regions, new Point(20, 200), new Point(200, 200)));
            Check(InputRegions.Crosses(regions, new Point(125, 50), new Point(125, 700)));
            Check(InputRegions.Crosses(regions, new Point(125, 200), new Point(125, 200)));
            Check(!InputRegions.Crosses(regions, new Point(10, 20), new Point(70, 60)));
            Check(!InputRegions.Crosses(new[] { new Rect(50, 50, 10, 10) }, new Point(0, 90), new Point(90, 0)));
        });
        Test("Input exclusion respects empty regions, popup bounds and thick tip padding", () =>
        {
            var regions = new[] { Rect.Empty, new Rect(100, 100, 52, 500), new Rect(160, 150, 250, 200) };
            Check(InputRegions.Crosses(regions, new Point(200, 200), new Point(200, 200)));
            Check(!InputRegions.Crosses(regions, new Point(20, 95), new Point(200, 95)));
            Check(InputRegions.Crosses(regions, new Point(20, 95), new Point(200, 95), 6));
            Check(!InputRegions.Crosses(new Rect[0], new Point(), new Point(200, 200)));
        });
        Test("Input exclusion and native hit-test decoding retain negative monitor coordinates", () =>
        {
            var regions = new[] { new Rect(-1300, -200, 52, 500) };
            Check(InputRegions.Crosses(regions, new Point(-1400, -150), new Point(-1200, -150)));
            var method = typeof(AppController).Assembly.GetType("InkFlow.Services.Native").GetMethod("HitTestPoint", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static);
            long packed = unchecked((ushort)-1200) | ((long)unchecked((ushort)-150) << 16);
            Check((Point)method.Invoke(null, new object[] { new IntPtr(packed) }) == new Point(-1200, -150));
        });
        Test("Drawing clip protects floating UI independently of monitor origin and DPI", () =>
        {
            var regions = new[] { new Rect(-1850, 120, 60, 120) };
            var clip = InputRegions.DrawingClip(new Rect(0, 0, 800, 600), regions, new Point(-1920, 0), new DpiScale(1.5, 1.5));
            Check(!clip.FillContains(new Point(60, 100)));
            Check(clip.FillContains(new Point(10, 100)) && clip.FillContains(new Point(100, 100)));
            Check(!clip.FillContains(new Point(900, 100)));
            var moved = InputRegions.DrawingClip(new Rect(0, 0, 800, 600), new[] { new Rect(-1700, 120, 60, 120) }, new Point(-1920, 0), new DpiScale(1.5, 1.5));
            Check(moved.FillContains(new Point(60, 100)));
        });
        Test("Clear all removes ink, text, shapes and temporary laser while retaining undo", () =>
        {
            using (var controller = new AppController())
            {
                typeof(AppController).GetProperty("Preferences").SetValue(controller, new Preferences());
                controller.Document.SetLayers(new[] { new DrawingLayer { Id = 0 }, new DrawingLayer { Id = 1, Name = "Hidden", Visible = false, Locked = true } });
                var text = Text(); text.LayerId = 1; var items = new[] { Ink(), text, Shape(Tool.Rectangle) };
                controller.Document.AddRange(items); controller.Selected = items[0];
                var laser = Ink(); laser.Tool = Tool.Laser; controller.Add(laser); Check(controller.Lasers.Count == 1);
                controller.SetTool(Tool.FinePen); controller.Execute("Clear");
                Check(controller.Document.Items.Count == 0 && controller.Lasers.Count == 0 && controller.Selected == null);
                Check(controller.Mode == InputMode.Drawing && controller.Tool == Tool.FinePen);
                controller.Execute("Undo"); Check(controller.Document.Items.SequenceEqual(items));
                Check(!controller.Document.Layers[1].Visible && controller.Document.Layers[1].Locked);
            }
        });
        Test("Always-on-top remains enabled in normal and click-through modes", () =>
        {
            using (var controller = new AppController())
            {
                var preferences = new Preferences(); typeof(AppController).GetProperty("Preferences").SetValue(controller, preferences);
                Check(controller.KeepToolbarAboveApps);
                controller.SetMode(InputMode.ClickThrough); Check(controller.KeepToolbarAboveApps);
                preferences.Topmost = false; Check(!controller.KeepToolbarAboveApps);
                controller.SetTool(Tool.FinePen); Check(controller.KeepToolbarAboveApps);
                controller.SetMode(InputMode.Normal); Check(!controller.KeepToolbarAboveApps);
                preferences.Topmost = true; Check(controller.KeepToolbarAboveApps);
            }
        });
        Test("Embedded rounded styles load and instantiate native templates", () =>
        {
            if (Application.Current == null) new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            using (var stream = typeof(AppController).Assembly.GetManifestResourceStream("InkFlow.Resources.Theme.xaml"))
                Application.Current.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Load(stream));
            var button = new Button { Style = (Style)Application.Current.FindResource("DockButtonStyle"), Content = "Pen" };
            button.ApplyTemplate();
            var chrome = (Border)button.Template.FindName("Chrome", button);
            Check(chrome.CornerRadius.TopLeft == 22 && chrome.BorderThickness == new Thickness(0));
            Check(ToolTipService.GetInitialShowDelay(button) == 300 && ToolTipService.GetShowOnDisabled(button));
            var item = new MenuItem { Style = (Style)Application.Current.FindResource(typeof(MenuItem)), Header = "Fine pen", IsChecked = true };
            item.ApplyTemplate(); Check(((TextBlock)item.Template.FindName("Check", item)).Visibility == Visibility.Visible);
            var field = new TextBox { Style = (Style)Application.Current.FindResource(typeof(TextBox)), Text = "Editable text" };
            field.ApplyTemplate(); Check(field.Template.FindName("PART_ContentHost", field) is ScrollViewer);
            var tip = new ToolTip { Style = (Style)Application.Current.FindResource(typeof(ToolTip)), Content = "Fine pen\nShortcut: Ctrl + Alt + 1" };
            tip.ApplyTemplate(); Check(tip.Template != null);
        });
        Test("Foreground notification registration survives GC and stops after disposal", () =>
        {
            int notifications = 0; Action changed = () => notifications++;
            var type = typeof(AppController).Assembly.GetType("InkFlow.Services.ForegroundWatcher");
            var watcher = (IDisposable)Activator.CreateInstance(type, new object[] { changed });
            try
            {
                GC.Collect(); GC.WaitForPendingFinalizers();
                var callback = type.GetMethod("OnForeground", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                int before = notifications;
                callback.Invoke(watcher, new object[] { IntPtr.Zero, (uint)3, new IntPtr(123), 0, 0, (uint)0, (uint)0 });
                Check(notifications == before + 1);
                callback.Invoke(watcher, new object[] { IntPtr.Zero, (uint)2, new IntPtr(123), 0, 0, (uint)0, (uint)0 });
                callback.Invoke(watcher, new object[] { IntPtr.Zero, (uint)3, IntPtr.Zero, 0, 0, (uint)0, (uint)0 });
                Check(notifications == before + 1);
                watcher.Dispose(); before = notifications;
                callback.Invoke(watcher, new object[] { IntPtr.Zero, (uint)3, new IntPtr(123), 0, 0, (uint)0, (uint)0 });
                Check(notifications == before); watcher.Dispose();
            }
            finally { watcher.Dispose(); }
        });
        Test("Actual toolbar renders offscreen and refreshes configured hover hints", () =>
        {
            using (var controller = new AppController())
            {
                var preferences = new Preferences();
                typeof(AppController).GetProperty("Preferences").SetValue(controller, preferences);
                var toolbar = new MainToolbarWindow(controller);
                var pen = (Button)typeof(MainToolbarWindow).GetField("dockPen", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(toolbar);
                controller.SetTool(Tool.FinePen); Check(pen.ToolTip.ToString().Contains("Ctrl + Alt + 1"));
                var command = typeof(MainToolbarWindow).GetMethod("DockCommand", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new[] { typeof(string), typeof(string), typeof(bool) }, null);
                var item = (MenuItem)command.Invoke(toolbar, new object[] { "Fine pen", "FinePen", true });
                preferences.Shortcuts["FinePen"] = "Ctrl+Shift+F"; controller.Refresh();
                Check(pen.ToolTip.ToString().Contains("Ctrl + Shift + F"));
                item.RaiseEvent(new RoutedEventArgs(FrameworkElement.LoadedEvent));
                Check(item.InputGestureText == "Ctrl + Shift + F" && item.ToolTip.ToString().Contains("Ctrl + Shift + F"));
                var content = (FrameworkElement)toolbar.Content;
                content.Measure(new Size(136, 800)); content.Arrange(new Rect(0, 0, 136, content.DesiredSize.Height));
                Check(content.ActualWidth == 52, "Dock width: " + content.ActualWidth);
                RenderControl(content, "toolbar-dark.png");
                var ui = typeof(AppController).Assembly.GetType("InkFlow.UI.Ui"); ui.GetMethod("Theme").Invoke(null, new object[] { true });
                RenderControl(content, "toolbar-light.png");
                var eye = (Button)typeof(MainToolbarWindow).GetField("dockVisibility", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(toolbar);
                var classicEye = (Button)typeof(MainToolbarWindow).GetField("visibility", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(toolbar);
                Check(System.Windows.Automation.AutomationProperties.GetName(eye) == "Hide all annotations");
                var openEye = ((System.Windows.Shapes.Path)eye.Content).Data.ToString();
                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Check(!controller.AnnotationsVisible && eye.ToolTip.ToString().Contains("Show all annotations"));
                Check(eye.ToolTip.ToString().Contains("Ctrl + Alt + D") && ((System.Windows.Shapes.Path)eye.Content).Data.ToString() != openEye);
                Check(System.Windows.Automation.AutomationProperties.GetName(classicEye) == "Show all annotations");
                RenderControl(content, "toolbar-hidden.png");
                eye.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Check(controller.AnnotationsVisible);
                Check(controller.Mode == InputMode.ClickThrough && toolbar.Topmost);
                preferences.Topmost = false; controller.Refresh(); Check(!toolbar.Topmost);
                preferences.Topmost = true; controller.Refresh(); Check(toolbar.Topmost);
                var bin = (Button)typeof(MainToolbarWindow).GetField("dockClear", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic).GetValue(toolbar);
                controller.Document.Add(Ink());
                bin.RaiseEvent(new RoutedEventArgs(Button.ClickEvent)); Check(controller.Document.Items.Count == 0);
                Check(bin.ToolTip.ToString().Contains("Ctrl + Alt + X"));
                controller.Execute("Undo"); Check(controller.Document.Items.Count == 1);
                foreach (double scale in new[] { .8, 1.2 })
                {
                    preferences.ToolbarScale = scale; toolbar.ApplyPreferences();
                    content.InvalidateMeasure(); content.Measure(new Size(136, 900)); content.Arrange(new Rect(0, 0, 136, content.DesiredSize.Height)); content.UpdateLayout();
                    Check(Math.Abs(content.ActualWidth - 52 * scale) < .01, "Dock width at " + scale + ": " + content.ActualWidth);
                }
                toolbar.Close();
            }
        });
        Test("Inline text drafts retain content, formatting and coordinates without mutating the source", () =>
        {
            var before = Text(); before.Bold = true; before.Underline = true; before.TextWidth = 480;
            Annotation after; string error;
            Check(TextEditing.TryBuild(before, "Answer: 42\nNext step", "#38BDF8", "36", out after, out error));
            Check(after.Text == "Answer: 42\nNext step" && after.FontSize == 36 && after.Color == "#FF38BDF8");
            Check(after.Bold && after.Underline && after.TextWidth == 480 && after.Points[0].X == before.Points[0].X);
            after.Points[0].X += 20; Check(before.FontSize == 28 && before.Text != after.Text && before.Points[0].X == 10);
        });
        Test("Inline text validates empty labels, limits, colours and finite sizes", () =>
        {
            Annotation result; string error;
            foreach (string value in new[] { "", " ", new string('a', 10001) }) Check(!TextEditing.TryBuild(Text(), value, "#123456", "28", out result, out error));
            foreach (string value in new[] { "NaN", "Infinity", "7", "201", "abc" }) Check(!TextEditing.TryBuild(Text(), "Label", "#123456", value, out result, out error));
            Check(!TextEditing.TryBuild(Text(), "Label", "red", "28", out result, out error));
            Check(TextEditing.TryBuild(Text(), "Label", "#80123456", "200", out result, out error) && result.Color == "#80123456");
        });
        Test("Inline text coordinates respect negative monitor origins and annotation zoom", () =>
        {
            var label = Text(); label.Points[0] = new InkPoint(-1820, -200);
            Check(TextEditing.ScreenBounds(label, new Point(-1920, -300), 2) == new Rect(-1720, -100, 640, 240));
            Check(TextEditing.ScreenBounds(label, new Point(-1920, -300), .5) == new Rect(-1870, -250, 160, 60));
        });
        Test("Large on-screen labels grow to fit their rendered text", () =>
        {
            Annotation result; string error;
            Check(TextEditing.TryBuild(Text(), "Large label", "#123456", "200", out result, out error));
            Check(result.TextHeight > 200 && result.TextHeight <= 4000);
            var drawing = Renderer.Create(result); Check(drawing.IsFrozen && !drawing.Bounds.IsEmpty);
        });
        Test("Applying inline text is one undoable edit and preferences contain no typed label", () =>
        {
            using (var controller = new AppController())
            {
                var preferences = new Preferences(); typeof(AppController).GetProperty("Preferences").SetValue(controller, preferences);
                var label = Text(); Check(controller.ApplyText(null, label)); Check(controller.Document.Items.Single() == label);
                var edited = label.Clone(); edited.Text = "Edited in place"; edited.FontSize = 48; edited.Color = "#FF38BDF8"; edited.TextHeight = 480;
                Check(controller.ApplyText(label, edited)); Check(controller.Document.Items.Single() == edited);
                Check(preferences.TextStyle.Text == "" && preferences.TextStyle.Points.Count == 0 && preferences.TextStyle.FontSize == 48 && preferences.TextStyle.TextHeight == 120);
                controller.Document.Undo(); Check(controller.Document.Items.Single() == label && label.Text == "Hello Ω\nInkFlow");
                controller.Document.Redo(); Check(controller.Document.Items.Single() == edited);
                var path = FilePath("inline-text.inkflow"); Storage.SaveSession(path, new Session { Annotations = controller.Document.Items.ToList() }, false);
                var loaded = Storage.LoadSession(path).Annotations.Single(); Check(loaded.Text == edited.Text && loaded.FontSize == 48 && loaded.Color == edited.Color);
            }
        });
        Test("Inline text rejects stale, locked and invalid edits before changing the document", () =>
        {
            using (var controller = new AppController())
            {
                typeof(AppController).GetProperty("Preferences").SetValue(controller, new Preferences());
                var label = Text(); controller.Document.Add(label); var stale = Text();
                Check(!controller.ApplyText(stale, stale.Clone()));
                controller.Document.SetLayers(new[] { new DrawingLayer { Id = 0, Locked = true } });
                Check(!controller.ApplyText(label, label.Clone()) && !controller.ApplyText(null, Text()));
                var invalid = label.Clone(); invalid.FontSize = double.NaN; Reject(() => controller.ApplyText(label, invalid));
                Check(controller.Document.Items.Single() == label && controller.TextDefaults.Text == "");
            }
        });
        Test("Short arrowheads stay within their shaft length and thin arrowheads remain selectable", () =>
        {
            var arrow = Shape(Tool.Arrow); arrow.Points = new List<InkPoint> { new InkPoint(0, 0), new InkPoint(4, 0) };
            var geometry = Renderer.ShapeGeometry(arrow); Check(geometry.Bounds.Left >= 0 && geometry.Bounds.Right <= 4 && geometry.IsFrozen);
            arrow.Points = new List<InkPoint> { new InkPoint(10, 10), new InkPoint(100, 10) }; arrow.Width = .5;
            Check(arrow.Bounds.Contains(new Point(88, 4)) && Renderer.Hit(arrow, new Point(88, 4), .5));
            foreach (var tool in new[] { Tool.Line, Tool.Arrow, Tool.Rectangle, Tool.Ellipse })
                Check(Renderer.Create(Shape(tool)).IsFrozen);
        });
        Test("On-screen editor previews colour and size without changing the document or preferences", () =>
        {
            using (var controller = new AppController())
            {
                var preferences = new Preferences(); typeof(AppController).GetProperty("Preferences").SetValue(controller, preferences);
                var owner = new Window(); Application.Current.MainWindow = owner;
                var editor = new OnScreenTextWindow(controller, null, new Point(-860, 120), new System.Drawing.Rectangle(-960, 0, 960, 540));
                var flags = System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic;
                var input = (TextBox)typeof(OnScreenTextWindow).GetField("text", flags).GetValue(editor);
                var color = (TextBox)typeof(OnScreenTextWindow).GetField("color", flags).GetValue(editor);
                var size = (TextBox)typeof(OnScreenTextWindow).GetField("size", flags).GetValue(editor);
                var format = (Border)typeof(OnScreenTextWindow).GetField("format", flags).GetValue(editor);
                input.Text = "Answer: 42\nType exactly where you click"; color.Text = "#38BDF8"; size.Text = "36";
                Check(input.FontSize == 36 && ((SolidColorBrush)input.Foreground).Color == ColorsEx.Parse("#38BDF8"));
                Check(controller.Document.Items.Count == 0 && preferences.TextStyle == null);
                var canvas = (Canvas)editor.Content; canvas.Measure(new Size(960, 540)); canvas.Arrange(new Rect(0, 0, 960, 540)); canvas.UpdateLayout();
                typeof(OnScreenTextWindow).GetMethod("PositionControls", flags).Invoke(editor, null); canvas.UpdateLayout();
                Check(Canvas.GetLeft(input) == 100 && Canvas.GetTop(input) == 120);
                Check(Canvas.GetLeft(format) >= 0 && Canvas.GetLeft(format) + format.DesiredSize.Width <= 960);
                Check(Canvas.GetTop(format) >= 0 && Canvas.GetTop(format) + format.DesiredSize.Height <= 540);
                Check(VisualTreeHelper.HitTest(canvas, new Point(900, 500)).VisualHit == canvas && !input.AcceptsTab, "Outside clicks and keyboard navigation must remain available.");
                var image = new RenderTargetBitmap(1440, 810, 144, 144, PixelFormats.Pbgra32); image.Render(canvas);
                var draft = (Annotation)typeof(OnScreenTextWindow).GetField("draft", flags).GetValue(editor);
                Annotation applied; string error; Check(TextEditing.TryBuild(draft, input.Text, color.Text, size.Text, out applied, out error));
                applied.Points[0] = new InkPoint(100, 120);
                var visual = new DrawingVisual(); using (var dc = visual.RenderOpen()) Renderer.Draw(dc, applied);
                var savedImage = new RenderTargetBitmap(1440, 810, 144, 144, PixelFormats.Pbgra32); savedImage.Render(visual);
                var region = new Int32Rect(150, 180, 480, (int)Math.Ceiling(input.Height * 1.5));
                var previewInk = PixelBounds(image, region); var savedInk = PixelBounds(savedImage, region);
                Check(Math.Abs(previewInk.X - savedInk.X) <= 3 && Math.Abs(previewInk.Y - savedInk.Y) <= 3 && Math.Abs(previewInk.Width - savedInk.Width) <= 3 && Math.Abs(previewInk.Height - savedInk.Height) <= 3, "Preview/saved ink: " + previewInk + " / " + savedInk);
                var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
                using (var output = File.Create(FilePath("inline-text-editor.png"))) encoder.Save(output);
                draft.Points[0] = new InkPoint(-10, 530); draft.TextWidth = 320; draft.TextHeight = 120;
                typeof(OnScreenTextWindow).GetMethod("PositionControls", flags).Invoke(editor, null);
                Check(Canvas.GetLeft(input) == 640 && Canvas.GetTop(input) == 420);
                size.Text = "NaN"; Check(input.FontSize == 36); editor.Close(); owner.Close(); Application.Current.MainWindow = null;
                Check(controller.Document.Items.Count == 0 && preferences.TextStyle == null);
            }
        });
        Test("Compact shape options expose vector tools, thickness, colour and relevant fill controls", () =>
        {
            using (var controller = new AppController())
            {
                typeof(AppController).GetProperty("Preferences").SetValue(controller, new Preferences()); controller.SetTool(Tool.Arrow);
                var toolbar = new MainToolbarWindow(controller);
                var method = typeof(MainToolbarWindow).GetMethod("ShapeOptions", System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic);
                var items = ((IEnumerable<object>)method.Invoke(toolbar, null)).OfType<MenuItem>().ToArray();
                foreach (var tool in new[] { Tool.Line, Tool.Arrow, Tool.Rectangle, Tool.Circle, Tool.Ellipse, Tool.Triangle })
                    Check(items.Any(item => item.ToolTip?.ToString().StartsWith(ToolHints.ToolName(tool) + "\n") == true && item.Header is StackPanel));
                Check(items.Count(item => item.Header is StackPanel panel && panel.Children.OfType<Slider>().Any()) == 2);
                Check(!items.Single(item => item.Header as string == "Fill shape").IsEnabled);
                controller.SetTool(Tool.Rectangle); items = ((IEnumerable<object>)method.Invoke(toolbar, null)).OfType<MenuItem>().ToArray();
                Check(items.Single(item => item.Header as string == "Fill shape").IsEnabled && controller.Document.Items.Count == 0); toolbar.Close();
            }
        });
        Console.WriteLine("RESULT: " + passed + " passed, " + failed + " failed"); return failed == 0 ? 0 : 1;
    }
    private static void Test(string name, Action body) { try { body(); passed++; Console.WriteLine("PASS " + name); } catch (Exception ex) { failed++; Console.WriteLine("FAIL " + name + ": " + ex.Message); } }
    private static void Check(bool result, string message = "Assertion failed") { if (!result) throw new Exception(message); }
    private static void Reject(Action body) { bool rejected = false; try { body(); } catch { rejected = true; } Check(rejected); }
    private static string FilePath(string name) => Path.Combine(directory, name);
    private static void RenderControl(FrameworkElement content, string filename)
    {
        content.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); content.Arrange(new Rect(content.DesiredSize)); content.UpdateLayout();
        Check(content.ActualWidth >= 52 && content.ActualHeight > 300);
        var image = new RenderTargetBitmap((int)Math.Ceiling(content.ActualWidth * 2), (int)Math.Ceiling(content.ActualHeight * 2), 192, 192, PixelFormats.Pbgra32);
        image.Render(content); var encoder = new PngBitmapEncoder(); encoder.Frames.Add(BitmapFrame.Create(image));
        using (var output = File.Create(FilePath(filename))) encoder.Save(output);
    }
    private static void RejectAnnotation(Annotation a) => Reject(() => Storage.Validate(new Session { Annotations = new List<Annotation> { a } }));
    private static Rect PixelBounds(BitmapSource image, Int32Rect region)
    {
        int stride = region.Width * 4; var pixels = new byte[stride * region.Height]; image.CopyPixels(region, pixels, stride, 0);
        int left = region.Width, top = region.Height, right = -1, bottom = -1;
        for (int y = 0; y < region.Height; y++) for (int x = 0; x < region.Width; x++)
            if (pixels[y * stride + x * 4 + 3] >= 32) { left = Math.Min(left, x); top = Math.Min(top, y); right = Math.Max(right, x); bottom = Math.Max(bottom, y); }
        return right < left ? Rect.Empty : new Rect(left, top, right - left + 1, bottom - top + 1);
    }
    private static Annotation Ink() => new Annotation { Points = new List<InkPoint> { new InkPoint(10, 10, .7f), new InkPoint(100, 100) } };
    private static Annotation Shape(Tool tool) => new Annotation { Tool = tool, Points = new List<InkPoint> { new InkPoint(10, 10), new InkPoint(100, 100) } };
    private static Annotation Text() => new Annotation { Tool = Tool.Text, Points = new List<InkPoint> { new InkPoint(10, 10) }, Text = "Hello Ω\nInkFlow" };
    private static Annotation HorizontalInk() => new Annotation { Points = Enumerable.Range(0, 11).Select(i => new InkPoint(i * 10, 50)).ToList() };
}
