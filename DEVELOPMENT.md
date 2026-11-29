# Development

## Requirements

- Windows x64 and .NET Framework 4.8.1
- Visual Studio Build Tools with a Roslyn C# compiler
- PowerShell 5.1 or later
- Inno Setup 6.6+ or 7 for the setup executable
- Python 3 for the optional static audit; Node.js for the optional design check

No NuGet packages are used. Scripts use installed tools and never download prerequisites. `Build.ps1` searches the Visual Studio 18 and 2022 Build Tools compiler paths. The solution projects prefer the targeting pack and otherwise reference installed framework assemblies.

## Structure

```text
src/InkFlow/
  App.cs              WPF entry point and single-instance guard
  Core/               Document, history, geometry, rendering, storage
  Models/             Session and preferences data
  Services/           Controller, shortcuts, capture, Win32 APIs
  UI/                 Drawing surface and shared controls
  Windows/            Dock, overlays, settings, and dialogs
  Resources/          Theme, vector logo, and application icon
tests/InkFlow.Tests/   Dependency-free STA runtime tests
build/                Build, setup, packaging, and audit scripts
design/               Design notes and standalone layout concepts
docs/                 Usage and platform dependencies
```

Windows use native WPF controls. Sessions are validated JSON; imported files never reach the XAML loader. Only the embedded theme is loaded as XAML.

## Build and verify

```powershell
.\build\Build.ps1 -Task Test
.\build\Build.ps1 -Task Release
python .\build\Audit.py
node .\build\CheckDesign.cjs
```

Release runs the runtime suite before creating the setup executable, portable ZIP, source ZIP, and `SHA256SUMS.txt`. Warnings are errors. MSBuild supports `/p:Configuration=Release /p:Platform=x64`; it compiles the solution but does not run tests or create the installer.

Use `-OutputRoot artifacts\another-build` to isolate a build. Audit it with `python build/Audit.py artifacts/another-build`. Outputs must remain inside the repository. `-CompileTestsOnly` explicitly creates an unverified build. File-replacement tests require normal Windows file permissions.

Runtime tests cover parsing, history, import validation, atomic writes, DPAPI, layers, partial erasing, rendering, toolbar templates, shortcuts, protected input regions, visibility, and foreground notifications. Offscreen toolbar renders are saved in the test data directory; they do not verify live input or window ordering.

`OnScreenTextWindow` hosts the inline editor and its small formatting bar on the clicked monitor. Drafts remain separate from the document until Apply. `TextEditing` validates fields, measures text with the shared renderer, and converts document coordinates to screen bounds. Applying creates one history entry and stores only sanitized style defaults in preferences. While editing, the original text is hidden, frozen views stay visible, drawing input is blocked, and the editor's full-screen HWND is excluded from UI masking; only the formatting bar masks annotations. The session schema is unchanged, preserving compatibility with earlier files.

## Installer

`build/InkFlow.iss` defines the per-user installer. `BuildSetup.ps1` locates ISCC or accepts `-InnoCompiler`. Setup installs the app and configuration, adds a Start menu shortcut, offers a desktop shortcut, and registers an uninstaller. Launching the app is an unchecked finish-page option. No framework download, startup entry, service, or security-policy change is included.

The application holds `Local\InkFlow.Running` for its lifetime. Setup and uninstall require it to exit, with automatic application closing disabled. A stable AppId supports in-place upgrades, including the earlier portable installation at the default location. Personal settings, recovery, and saved sessions are never installer payloads and are retained on uninstall.

Test setup with a separate product identity:

```powershell
.\build\TestSetup.ps1 -OutputRoot artifacts
```

This checks the running-app guard, installation/reinstallation, hashes, shortcuts, registration, uninstall, and preservation of unrelated files. It uses `artifacts/setup-smoke/app`, separate test shortcuts, and a separate uninstall entry. It does not update the real app or profile. Existing test installations cause a stop; review failures and use a fresh output root to rerun.

## Core constraints

- Documents use physical desktop coordinates; each overlay applies monitor DPI and annotation zoom.
- Committed annotations are immutable. Edits replace clones; history is bounded by operation and point counts.
- Floating InkFlow windows are excluded from input and rendering. Crossing them ends a gesture and releases capture.
- Drawing mode uses alpha 1/255 input pixels for layered-window hit testing; exports exclude that fill.
- Atomic writes use temporary siblings, bounded lock retries, and recovery backups. Permission errors are reported.
- Imports validate size/count limits, IDs, coordinates, pressure, colors, tools, and fonts before changing the document.
- Recovery stores annotation data only. Captures follow explicit commands. No continuous capture or network client is present.

## Release checks

Run runtime tests, the release audit, and isolated setup tests. Review the Git diff and source ZIP for generated files, credentials, and private paths. Build outputs, annotation data, settings, signing keys, and local reports stay out of Git.

Manually check drawing, Escape, tool switching, hints, eye/bin/undo, save/open/export, tray cleanup, foreground changes, and settings. Verify stylus input, mixed-DPI monitors, monitor hotplug, and extended use on suitable hardware. Report coverage gaps. Production signing needs a publisher certificate; checksums do not replace a signature.
