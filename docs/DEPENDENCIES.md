# Dependencies

## Runtime

InkFlow uses Windows and .NET Framework 4.8.1 libraries only. There are no direct or transitive NuGet packages and no bundled third-party runtime.

| Component | Purpose |
| --- | --- |
| WPF, WindowsBase, System.Xaml | Native controls, drawing, text, and geometry |
| System.Drawing, Windows Forms | Explicit screen capture, monitors, tray icon |
| System.Runtime.Serialization | Validated session and preference JSON |
| System.Security, Windows DPAPI | Optional Windows-account session protection |
| user32.dll, gdi32.dll | Window placement, input styles, shortcuts, bitmap cleanup |

The portable folder contains only `InkFlow.exe` and `InkFlow.exe.config`. Microsoft framework assemblies are referenced during compilation and are not redistributed.

## Build and packaging

| Tool | Purpose | Source |
| --- | --- | --- |
| Visual Studio Build Tools / Roslyn / MSBuild | C# compilation | [Microsoft](https://visualstudio.microsoft.com/downloads/) |
| PowerShell 5.1+ | Build and packaging scripts | Included with Windows |
| Inno Setup 6.6+ or 7 | Setup executable and uninstaller | [Jordan Russell and Martijn Laan](https://jrsoftware.org/inno-setup) |
| Python 3 | Optional static audit | [Python Software Foundation](https://www.python.org/) |
| Node.js | Optional design-fragment check | [Node.js](https://nodejs.org/) |

Inno Setup's compiled setup/uninstall engine is distributed with the installer under its upstream license. Its compiler is not shipped with InkFlow. See [Inno Setup licensing](https://github.com/jrsoftware/issrc/blob/main/license.txt). None of these build tools is downloaded by project scripts or required to run the installed app.
