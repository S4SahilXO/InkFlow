using System;
using System.IO;
using System.Linq;
using System.Runtime.Serialization.Json;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using InkFlow.Models;

namespace InkFlow.Core
{
    public static class Storage
    {
        public const long MaxFileBytes = 32 * 1024 * 1024;
        private static readonly byte[] protectedHeader = Encoding.ASCII.GetBytes("INKFLOW-DPAPI-1\n");
        public static string DataDirectory { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "InkFlow");
        public static string SettingsPath => Path.Combine(DataDirectory, "settings.json");
        public static string AutosavePath => Path.Combine(DataDirectory, "recovery.inkflow");
        public static bool IsProtectedSession(string path)
        {
            if (!File.Exists(path)) return false;
            using (var stream = File.OpenRead(path))
            {
                var header = new byte[protectedHeader.Length];
                return stream.Read(header, 0, header.Length) == header.Length && header.SequenceEqual(protectedHeader);
            }
        }
        public static T Read<T>(string path)
        {
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaxFileBytes) throw new InvalidDataException("File exceeds the 32 MB import limit.");
                return (T)new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 2000000 }).ReadObject(stream);
            }
        }
        public static void Write<T>(string path, T value, bool overwrite = true)
        {
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(T), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 2000000 }).WriteObject(stream, value);
                if (stream.Length > MaxFileBytes) throw new InvalidDataException("Data exceeds the 32 MB save limit.");
                WriteBytes(path, stream.ToArray(), overwrite);
            }
        }
        private static void WriteBytes(string path, byte[] bytes, bool overwrite)
        {
            path = Path.GetFullPath(path);
            string directory = Path.GetDirectoryName(path);
            Directory.CreateDirectory(directory);
            string temp = Path.Combine(directory, ".inkflow-" + Guid.NewGuid().ToString("N") + ".tmp");
            try
            {
                using (var stream = new FileStream(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    stream.Write(bytes, 0, bytes.Length);
                    stream.Flush(true);
                }
                AtomicFile.Commit(temp, path, overwrite);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
        }
        public static Session LoadSession(string path) => LoadSession(path, out _);
        public static Session LoadSession(string path, out bool isProtected)
        {
            isProtected = false;
            Session session;
            using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read))
            {
                if (stream.Length > MaxFileBytes + 65536) throw new InvalidDataException("Session exceeds the import limit.");
                var header = new byte[protectedHeader.Length]; int count = stream.Read(header, 0, header.Length);
                if (count == header.Length && header.SequenceEqual(protectedHeader))
                {
                    isProtected = true;
                    var encrypted = new byte[checked((int)(stream.Length - stream.Position))];
                    int read = 0; while (read < encrypted.Length) { int next = stream.Read(encrypted, read, encrypted.Length - read); if (next == 0) throw new EndOfStreamException(); read += next; }
                    byte[] plain;
                    try { plain = ProtectedData.Unprotect(encrypted, null, DataProtectionScope.CurrentUser); }
                    catch (CryptographicException ex) { throw new InvalidDataException("This protected session cannot be opened by the current Windows user, or the file is damaged.", ex); }
                    try
                    {
                        if (plain.LongLength > MaxFileBytes) throw new InvalidDataException("Protected session exceeds the 32 MB content limit.");
                        using (var json = new MemoryStream(plain)) session = (Session)new DataContractJsonSerializer(typeof(Session), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 2000000 }).ReadObject(json);
                    }
                    finally { Array.Clear(plain, 0, plain.Length); }
                }
                else
                {
                    if (stream.Length > MaxFileBytes) throw new InvalidDataException("Session exceeds the 32 MB import limit.");
                    stream.Position = 0;
                    session = (Session)new DataContractJsonSerializer(typeof(Session), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 2000000 }).ReadObject(stream);
                }
            }
            Validate(session); return session;
        }
        public static void SaveSession(string path, Session session, bool protect, bool overwrite = true)
        {
            Validate(session);
            if (!protect) { Write(path, session, overwrite); return; }
            using (var stream = new MemoryStream())
            {
                new DataContractJsonSerializer(typeof(Session), new DataContractJsonSerializerSettings { MaxItemsInObjectGraph = 2000000 }).WriteObject(stream, session);
                if (stream.Length > MaxFileBytes) throw new InvalidDataException("Session exceeds the 32 MB content limit.");
                var plain = stream.ToArray();
                try
                {
                    var encrypted = ProtectedData.Protect(plain, null, DataProtectionScope.CurrentUser);
                    if (encrypted.LongLength > MaxFileBytes + 65000) throw new InvalidDataException("Protected session exceeds the save limit.");
                    WriteBytes(path, protectedHeader.Concat(encrypted).ToArray(), overwrite);
                }
                finally { Array.Clear(plain, 0, plain.Length); Array.Clear(stream.GetBuffer(), 0, (int)stream.Length); }
            }
        }
        public static void ValidateLayers(List<DrawingLayer> layers)
        {
            if (layers == null || layers.Count < 1 || layers.Count > 16 || layers.Any(l => l == null || l.Id < 0 || l.Id > 1000000 || string.IsNullOrWhiteSpace(l.Name) || l.Name.Length > 40) || layers.Select(l => l.Id).Distinct().Count() != layers.Count)
                throw new InvalidDataException("Use 1–16 layers with unique IDs and names of 1–40 characters.");
        }
        public static void Validate(Session session)
        {
            if (session == null || (session.Version != 1 && session.Version != 2) || session.Annotations == null || session.Annotations.Count > 10000)
                throw new InvalidDataException("Unsupported or oversized InkFlow session.");
            if (session.Layers == null && session.Version == 1) session.Layers = new List<DrawingLayer> { new DrawingLayer { Id = 0 } };
            ValidateLayers(session.Layers);
            var layerIds = new HashSet<int>(session.Layers.Select(l => l.Id));
            long points = 0;
            foreach (var a in session.Annotations)
            {
                if (a == null || !layerIds.Contains(a.LayerId) || !Enum.IsDefined(typeof(Tool), a.Tool) || a.Tool == Tool.Laser || a.Tool == Tool.Eraser || a.Tool == Tool.Select)
                    throw new InvalidDataException("Invalid annotation tool.");
                if (a.Points == null || a.Points.Count == 0 || a.Points.Count > 20000 || (points += a.Points.Count) > 500000)
                    throw new InvalidDataException("Invalid or excessive stroke points.");
                foreach (var p in a.Points)
                    if (p == null || !Within(p.X, -1000000, 1000000) || !Within(p.Y, -1000000, 1000000) || !Within(p.Pressure, 0, 1))
                        throw new InvalidDataException("Invalid stroke coordinates or pressure.");
                ColorsEx.Parse(a.Color);
                if (!Within(a.Width, .5, 200) || !Within(a.Opacity, .01, 1)) throw new InvalidDataException("Invalid pen size or opacity.");
                if (a.Tool == Tool.Text && (a.Points.Count != 1 || a.Text == null || a.Text.Length > 10000 || string.IsNullOrWhiteSpace(a.FontFamily) || a.FontFamily.Length > 100 || a.FontFamily.IndexOfAny(new[] { ':', '/', '\\', '#' }) >= 0 || !Within(a.FontSize, 8, 200) || !Within(a.TextWidth, 30, 4000) || !Within(a.TextHeight, 30, 4000)))
                    throw new InvalidDataException("Invalid text annotation.");
                if (a.Tool >= Tool.Line && a.Tool <= Tool.Triangle && a.Points.Count != 2) throw new InvalidDataException("A shape must contain two points.");
            }
            if (session.Displays != null && (session.Displays.Count > 64 || session.Displays.Any(d => d == null || d.Name == null || d.Name.Length > 256 || d.Width < 1 || d.Width > 100000 || d.Height < 1 || d.Height > 100000))) throw new InvalidDataException("Invalid display metadata.");
        }
        public static Preferences LoadPreferences()
        {
            if (!File.Exists(SettingsPath)) return new Preferences();
            var p = Read<Preferences>(SettingsPath); ValidatePreferences(p); return p;
        }
        public static void ValidatePreferences(Preferences p)
        {
            if (p != null && p.ToolbarLayout == null) p.ToolbarLayout = "PocketDock";
            if (p != null && p.ToolbarLayout != "PocketDock" && p.ToolbarLayout != "Classic") throw new InvalidDataException("Choose the Pocket Dock or Classic toolbar layout.");
            if (p == null || !Within(p.ToolbarScale, .75, 1.3) || !Within(p.ToolbarOpacity, .35, 1) || !Within(p.PenWidth, .5, 100) || !Within(p.PenOpacity, .05, 1) || !Within(p.LaserSeconds, .3, 15) || !Within(p.SpotlightRadius, 30, 600) || !Within(p.Left, -1000000, 1000000) || !Within(p.Top, -1000000, 1000000)) throw new InvalidDataException("Invalid preference values.");
            ColorsEx.Parse(p.Color);
            if (p.Favorites == null || p.RecentColors == null || p.Palettes == null || p.Favorites.Count > 24 || p.RecentColors.Count > 12 || p.Palettes.Count > 16) throw new InvalidDataException("Invalid color palettes.");
            foreach (var color in p.Favorites.Concat(p.RecentColors)) ColorsEx.Parse(color);
            foreach (var palette in p.Palettes)
            {
                if (palette == null || string.IsNullOrWhiteSpace(palette.Name) || palette.Name.Length > 40 || palette.Colors == null || palette.Colors.Count > 24) throw new InvalidDataException("Invalid saved palette.");
                foreach (var color in palette.Colors) ColorsEx.Parse(color);
            }
            if (p.Shortcuts == null || p.Shortcuts.Count > 40 || p.Shortcuts.Keys.Any(k => !Preferences.DefaultShortcuts().ContainsKey(k)) || p.Shortcuts.Values.Any(v => v == null || v.Length > 80)) throw new InvalidDataException("Invalid shortcut settings.");
            if (p.QuickSaveFolder == null || p.QuickSaveFolder.Length > 2000) throw new InvalidDataException("Invalid quick save folder.");
            if (p.TextStyle != null)
            {
                if (p.TextStyle.Tool != Tool.Text || p.TextStyle.Text != "" || p.TextStyle.Points == null || p.TextStyle.Points.Count != 0) throw new InvalidDataException("Text defaults must not contain annotation content.");
                var style = p.TextStyle.Clone(); style.Points.Add(new InkPoint(0, 0)); style.LayerId = 0;
                Validate(new Session { Annotations = new List<Annotation> { style } });
            }
        }
        public static bool Within(double v, double min, double max) => ColorsEx.Finite(v) && v >= min && v <= max;
    }
}
