"""Static checks only: never imports or executes the compiled application."""
from pathlib import Path
import re
import struct
import sys
import xml.etree.ElementTree as ET

root = Path(__file__).resolve().parent.parent
artifacts = root / (sys.argv[1] if len(sys.argv) > 1 else "artifacts")
source = root / "src" / "InkFlow"
checks = []

def check(name, condition):
    checks.append((name, bool(condition)))
    print(("PASS " if condition else "FAIL ") + name)

for relative in ["InkFlow.csproj", "App.config", "app.manifest", "Resources/Theme.xaml"]:
    ET.parse(source / relative)
    check("XML parses: " + relative, True)
ET.parse(root / "tests/InkFlow.Tests/InkFlow.Tests.csproj")
check("Test project XML parses", True)
cs = "\n".join(p.read_text(encoding="utf-8-sig") for p in source.rglob("*.cs") if "obj" not in p.parts and "bin" not in p.parts)
check("No network clients, process launch, unsafe deserializer or registry code", not re.search(r"\b(HttpClient|WebClient|WebRequest|TcpClient|UdpClient|Socket|BinaryFormatter|ProcessStartInfo|RegistryKey)\b|Process\.Start|Microsoft\.Win32\.Registry", cs))
check("No NuGet package references", all("PackageReference" not in p.read_text(encoding="utf-8") for p in root.rglob("*.csproj")))
manifest = (source / "app.manifest").read_text(encoding="utf-8")
check("Manifest uses asInvoker and no UI access", 'level="asInvoker" uiAccess="false"' in manifest)
check("Per-monitor V2 DPI manifest", ">PerMonitorV2<" in manifest)
check("Exactly one explicit desktop capture implementation", cs.count(".CopyFromScreen(") == 1)
check("No timer invokes desktop capture", not re.search(r"Tick\s*\+=[^;]*CopyFromScreen", cs))
preferences = (source / "Models/Preferences.cs").read_text(encoding="utf-8")
check("Autosave defaults off", not re.search(r"Autosave[^\n]*=\s*true", preferences))
check("No startup registration code", not re.search(r"CurrentVersion\\\\Run|StartupFolder|TaskScheduler", cs))
theme = (source / "Resources/Theme.xaml").read_text(encoding="utf-8")
keys = set(re.findall(r'x:Key="([^"]+)"', theme))
used = set(re.findall(r'DynamicResource\s+([^}\s]+)', theme)) | set(re.findall(r'SetResourceReference\([^\n]*?,\s*"([^"]+)"\)', cs))
check("Theme resource keys resolve", used <= keys)
check("XAML loading uses embedded resources only", cs.count("XamlReader.Load(") == 1 and 'GetManifestResourceStream("InkFlow.Resources.Theme.xaml")' in cs)
icon = (source / "Resources/InkFlow.ico").read_bytes()
entries = [struct.unpack_from("<BBBBHHII", icon, 6 + i * 16) for i in range(7)]
check("Local ICO contains seven valid PNG resolutions", struct.unpack("<HHH", icon[:6]) == (0, 1, 7) and
      [e[0] or 256 for e in entries] == [16, 24, 32, 48, 64, 128, 256] and
      all(e[0] == e[1] and e[4:6] == (1, 32) and e[7] >= 118 and e[7] + e[6] <= len(icon) and
          icon[e[7]:e[7]+8] == b"\x89PNG\r\n\x1a\n" and struct.unpack_from(">II", icon, e[7]+16) == (e[0] or 256, e[1] or 256) for e in entries))
test = (root / "tests/InkFlow.Tests/Program.cs").read_text(encoding="utf-8")
check("At least 30 focused runtime test cases supplied", len(re.findall(r'\bTest\("', test)) >= 30)
portable = artifacts / "portable"
check("Portable folder contains only app and config", {p.name for p in portable.iterdir()} == {"InkFlow.exe", "InkFlow.exe.config"})
check("Portable executable has PE signature", (portable / "InkFlow.exe").read_bytes()[:2] == b"MZ")
check("Protected sessions use Windows DPAPI CurrentUser only", "ProtectedData.Protect" in cs and "ProtectedData.Unprotect" in cs and "DataProtectionScope.CurrentUser" in cs and "DataProtectionScope.LocalMachine" not in cs)
check("Partial eraser uses native vector stroke splitting", "stroke.GetEraseResult(path, tip)" in cs)
check("Layer imports have count and ID validation", "layers.Count > 16" in cs and "!layerIds.Contains(a.LayerId)" in cs)
installer = (root / "build/InkFlow.iss").read_text(encoding="utf-8")
check("Setup is per-user, requires the runtime and blocks running apps", "PrivilegesRequired=lowest" in installer and "IsDotNetInstalled(net481, 0)" in installer and '#define RunningMutex "Local\\InkFlow.Running"' in installer and "AppMutex={#RunningMutex}" in installer and 'new Mutex(false, "Local\\\\InkFlow.Running")' in cs)
check("Setup installs explicit app files and retains user data", installer.count('Source: "{#PayloadDir}') == 2 and "[UninstallDelete]" not in installer and "[InstallDelete]" not in installer and "CloseApplications=no" in installer)
setup_files = list(artifacts.glob("InkFlow-Setup-*-win-x64.exe"))
check("Release includes a Windows setup executable", len(setup_files) == 1 and setup_files[0].read_bytes()[:2] == b"MZ")
check("Pocket Dock is the default and Classic remains selectable", 'ToolbarLayout { get; set; } = "PocketDock"' in preferences and '"Classic"' in (source / "Windows/SettingsWindow.cs").read_text(encoding="utf-8") and (source / "Windows/MainToolbarWindow.Dock.cs").is_file())
check("Selected tool icons have a contrasting theme resource", 'x:Key="AccentTextBrush"' in theme and 'active ? "AccentTextBrush" : "TextBrush"' in cs)
check("Quick-save retains document protection and uses create-only writes", 'Preferences.ProtectSessions || sessionProtected' in cs and 'Storage.SaveSession(path, session, protect, overwrite: false)' in cs)
check("Interrupted selection edits only select a successful replacement", 'app.Selected = app.Document.Replace(before, result) ? result : null' in cs)
check("Export controls can scroll on small windows", 'Content = new ScrollViewer' in (source / "Windows/ExportWindow.cs").read_text(encoding="utf-8") and 'ResizeMode.NoResize' not in (source / "Windows/ExportWindow.cs").read_text(encoding="utf-8"))
check("Drawing pixels remain hit-testable only in drawing mode", 'app.Mode == InputMode.Drawing ? new SolidColorBrush(Color.FromArgb(1, 0, 0, 0)) : Brushes.Transparent' in cs)
check("Atomic writes bound lock retries and preserve a recovery backup", 'attempt < 6' in cs and 'error == 32 || error == 33 || error == 1175' in cs and 'File.Replace(temporary, destination, backup)' in cs)
print(f"STATIC RESULT: {sum(ok for _, ok in checks)}/{len(checks)} checks passed")
print("Runtime tests and UI behavior are NOT evaluated by this audit.")
sys.exit(0 if all(ok for _, ok in checks) else 1)
