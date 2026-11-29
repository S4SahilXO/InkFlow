<img src="src/InkFlow/Resources/InkFlow.svg" alt="InkFlow logo" width="64">

# InkFlow

A compact desktop annotation app for Windows. Draw over your apps, explain an idea, and save your work without leaving the desktop.

Built with C# and WPF. Works offline, with no accounts, ads, telemetry, or subscriptions.

## Install

Requires **Windows 10 21H2 or later (x64)** and **.NET Framework 4.8.1**.

1. Download `InkFlow-Setup-1.6.0.0-win-x64.exe` from the [latest release](https://github.com/S4SahilXO/InkFlow/releases/latest).
2. Open the installer and follow the setup wizard. Administrator access is not required.
3. Open **InkFlow** from the Start menu. A desktop shortcut is optional during setup.

To upgrade, save your drawing, exit InkFlow from its tray menu, and run the newer installer. Settings and drawings are preserved. To remove the app, use **Settings > Apps > Installed apps > InkFlow > Uninstall**. Uninstall keeps your personal files and preferences.

A portable ZIP is also available. Extract it and run `InkFlow.exe`, keeping `InkFlow.exe.config` beside it.

**Signing:** current builds are unsigned. Windows may display an unknown-publisher warning. Download only from this repository; releases include SHA-256 checksums.

## Using InkFlow

Drag the grip to move the floating dock. Select a drawing tool to annotate; press **Escape** to return to desktop interaction. Hover a button for its name and shortcut. Click a selected tool again, or right-click it, to open its options.

The **eye** hides or restores all annotations. The **bin** clears the screen in one click; Undo restores document annotations. InkFlow's floating controls stay clickable while a pen is selected, and strokes stop before crossing them.

Open **More** for save/open, image export, layers, presentation tools, settings, and exit. The tray icon restores a hidden dock. Settings includes light/dark themes, dock sizing, shortcuts, and the wider Classic toolbar.

**Type on screen:** choose **T**, click anywhere, and type directly on the desktop. The small formatting bar offers colour swatches, custom HEX colour, and size. Press **Ctrl+Enter**, choose Apply, or click outside the label to finish. Enter starts a new line; Escape cancels. Use Select and double-click a label to edit it in place.

**Clean arrows and shapes:** choose the shape tool and drag. Click it again or right-click for lines, arrows, boxes, circles, ellipses, and triangles, with thickness, colour, and fill controls. Hold **Shift** to snap lines/arrows or constrain proportions. Shapes remain vectors in editable sessions.

## Features

- Pressure-aware pens, highlighter, marker, and fading laser ink
- Partial or whole-stroke erasing, clean vector shapes, arrows, and inline formatted text
- Undo/redo and up to 16 named layers with visibility and locking
- HEX, RGB, and HSV colors, opacity, favorites, and saved palettes
- Editable `.inkflow` sessions and transparent PNG or JPEG export
- Freeze-frame annotation, spotlight, grid, and annotation zoom
- Configurable global shortcuts and optional local recovery

| Shortcut | Action |
| --- | --- |
| `Ctrl+Alt+P` | Toggle drawing / desktop interaction |
| `Ctrl+Alt+D` | Hide / show annotations |
| `Ctrl+Alt+1` through `5` | Fine pen, bold pen, highlighter, marker, laser |
| `Ctrl+Alt+E` / `S` / `T` | Eraser / rectangle / text |
| `Ctrl+Alt+Z` / `Y` | Undo / redo |
| `Ctrl+Alt+X` | Clear the screen |
| `Ctrl+Alt+H` | Hide / show the dock |
| `Ctrl+Alt+Q` | Quick save |
| `Ctrl+Alt+Escape` | Return to desktop interaction |

Shortcuts can be changed or disabled in Settings. Conflicts with other applications are reported.

## Your data

InkFlow stores preferences locally under `%LOCALAPPDATA%\InkFlow`. Annotation recovery is opt-in and disabled by default. Screen capture happens only when you choose Freeze or an export that includes the desktop. Nothing is uploaded.

Sessions can optionally use Windows account protection (DPAPI). Protected files are tied to your Windows account; keep an unprotected copy if you need to move them to another PC. Image exports are not encrypted. See [security and privacy](SECURITY.md).

## Build from source

Install Visual Studio Build Tools with a Roslyn C# compiler and .NET Framework 4.8.1. Building the installer also requires [Inno Setup 6.6+ or 7](https://jrsoftware.org/inno-setup/downloads). No NuGet packages are used, and the build does not download tools.

From the repository root in PowerShell:

```powershell
.\build\Build.ps1 -Task Build    # App only
.\build\Build.ps1 -Task Test     # App and runtime tests
.\build\Build.ps1 -Task Release  # Tests, setup EXE, portable ZIP, source ZIP, checksums
python .\build\Audit.py        # Optional release audit
```

Outputs go to `artifacts/`, which is excluded from Git. If the installer compiler is installed elsewhere, pass `-InnoCompiler "C:\path\to\ISCC.exe"` to the Release command.

See [DEVELOPMENT.md](DEVELOPMENT.md) for project structure, installer tests, and release checks, and [the usage guide](docs/USAGE.md) for tool and storage details.

## Known limits

InkFlow targets ordinary desktop applications. Secure desktop, UAC prompts, protected content, and some exclusive fullscreen applications cannot be overlaid or captured. Physical stylus input and mixed-DPI multi-monitor behavior still need broader hardware testing. Desktop zoom uses a frozen image; live desktop magnification is not included.
