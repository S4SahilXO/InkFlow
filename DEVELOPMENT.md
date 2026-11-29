# Development

## Requirements

Windows x64, .NET Framework 4.8.1, PowerShell 5.1+, and an installed Roslyn C# compiler (Visual Studio 18 Build Tools is available on the inspected machine). Python is used only for the optional static audit. No NuGet, package restore, modern .NET SDK, web framework or external build download is required.

`build/Build.ps1` checks known Visual Studio Build Tools compiler paths and uses the installed framework assemblies. The `.csproj` files prefer the installed targeting pack, falling back to installed runtime assemblies when that pack is absent. This fallback is intended for this Windows build environment; install a proper developer targeting pack only with explicit approval if needed elsewhere.

## Structure

```text
InkFlow/
  InkFlow.sln
  src/InkFlow/
    InkFlow.csproj
    App.cs                 # STA WPF entry point, embedded theme, single instance
    App.config
    app.manifest           # asInvoker, per-monitor V2
    Core/                  # Document/layer history, renderer, partial eraser, safe storage
    Models/                # Annotation/session DTOs, preferences and palettes
    Services/              # App coordination, shortcuts, captures, narrow Win32 API
    UI/                    # Drawing surface and shared local controls/icons
    Windows/               # Toolbar, per-monitor overlay, settings/color/text/export
    Resources/             # Embedded local XAML theme and generated icon
  tests/InkFlow.Tests/      # Dependency-free STA assertion-based tests
  build/                   # Build/package, per-user installer, icon and static audit
  docs/                    # Inspection, plan, inventory, validation and report
  artifacts/
    portable/              # Only executable and runtime configuration
    tests/                 # Compiled tests and isolated test data when executable
    InkFlow-portable-win-x64.zip
    InkFlow-installer-win-x64.zip
```

Windows are implemented in C# with WPF controls. The trusted embedded theme is XAML. Imported sessions are JSON, never XAML.

The default generated output is `artifacts/`, which is excluded from Git. Build a separate release with `build/Build.ps1 -Task Release -OutputRoot artifacts\another-build` while the current portable executable is running. Output paths must remain inside the project. Audit a separate package with `python build/Audit.py artifacts/another-build`.

`Core/InputRegions.cs` supplies segment/rectangle interception and a DPI-aware drawing clip. The controller enumerates visible windows on its own UI thread, excluding all drawing overlays and using the toolbar's visible content bounds. The overlay's native hit test passes InkFlow controls through to their windows. Drawing/erasing stops at the last safe sample before a protected region, releases capture and requires a fresh press for another stroke; it never bridges across a floating control. Rendering also excludes those UI regions. No polling timer, external application inspection or global mouse hook is added.

Every full Release also runs `build/PackageSource.ps1`. Its source-only allowlist excludes generated directories, machine-specific reports and local agent files, and verifies the ZIP entries. It includes the solution/projects, tests, scripts, resources, design and public documentation. A clean checkout does not require local agent skills. `SHA256SUMS.txt` covers the executable and the portable, installer and source archives.

`Core/ToolHints.cs` combines names, current configured shortcuts and registration conflicts. `ShortcutService.Display` formats key names for people. Both toolbar layouts refresh hover text with controller state. The embedded theme supplies rounded borderless controls and retains keyboard focus styling. `Resources/InkFlow.svg` is the vector logo source; `build/CreateIcon.ps1` generates seven ICO resolutions (16–256 px) and a PNG preview using installed Windows drawing APIs.

The latest suite has **74 passing cases**. It also renders the actual toolbar content offscreen in light/dark themes to `artifacts/tests/data/toolbar-*.png`, without starting overlays, registering global shortcuts or touching the live document. These renders do not verify live mouse interaction or native window sizing.

## Commands, from InkFlow

```powershell
.\build\Build.ps1 -Task Build
.\build\Build.ps1 -Task Test
.\build\Build.ps1 -Task Release
python .\build\Audit.py
```

Test supplies 74 checks of parsing, history, trust boundaries, persistence, geometry, rendering, partial vector erasing, layer history/visibility, Windows DPAPI sessions, toolbar layout defaults/migration/persistence, stale replacement, transactional document loading, create-only writes, source-protection reporting, finite zoom, PNG/JPEG encoding, transient/persistent file locks, shortcut hints and rounded native templates. All 74 passed in the latest permitted run. It is a console runner without a package-based test framework. Data stays in the selected output root's `tests/data` folder. It does not capture the desktop.

To compile tests and package when execution is unavailable:

```powershell
.\build\Build.ps1 -Task Release -CompileTestsOnly
```

This emits an explicit warning and is not evidence that tests passed. Earlier Windows Application Control failures were observed; the latest test run was allowed without changing security settings. Filesystem replacement checks require normal file-operation permissions; sandbox restrictions can cause access-denied failures. No policy bypass is part of the build.

The Visual Studio solution provides conventional source/test projects. Build with MSBuild `/p:Configuration=Release /p:Platform=x64`; this compiles but does not execute tests. Compiler warnings are treated as errors. `build/CreateIcon.ps1` regenerates the already-included icon using local Windows drawing APIs.

## Design constraints

- One document in physical desktop coordinates; each overlay applies its monitor DPI and annotation zoom.
- Completed annotations are treated as immutable. Selection changes replace a clone so history and renderer caches stay correct.
- History stores changed annotations and indexes rather than whole-document snapshots; up to 120 operations, trimmed by retained point count.
- Drawing groups are weakly cached, shared across monitor views and frozen when possible. No continuous rendering or capture loop.
- Laser timer runs only while temporary ink exists. Optional autosave timer checks changes every 30 seconds; it never captures images.
- User files are validated before loading and written atomically via a temporary sibling followed by replace/move.
- `AtomicFile.Commit` shares replacement logic between JSON and image writes, retries only sharing/lock/1175 errors (six waits, at most 1.575 seconds), and keeps a unique backup until replacement succeeds. Exceptional recovery/cleanup failures report the preserved backup path; permissions are not relaxed.
- Drawing mode renders a black fill at alpha 1/255 so Windows layered-window hit testing receives input. Click-through relies on the independent window style; normal mode is fully transparent. This fill is excluded from document/image export rendering.
- Version 2 sessions retain named layer metadata. Version 1 JSON without layers receives a default visible layer. Protected files add a versioned header and Windows DPAPI bytes around validated JSON.
- Partial erasing uses WPF `GetEraseResult` to produce editable vector fragments and commits the gesture as one history operation. Layer order, visibility, rename and deletion also participate in history.
- The optional first-install script is packaged separately and supports `-WhatIf`. It does not run as part of Build/Release. No app startup or OS-policy changes are made.
- Undo, redo, clear and zoom cancel unfinished input transactions before changing the document/view. Replacing a removed selection returns false instead of leaving a phantom selected item. Document loading snapshots and validates before mutating live state.
- Loading a session reports source protection from the same stream; the controller retains that status for all save paths. Generated quick saves use create-only writes; ordinary user-selected saves can replace an existing destination.
- Never add network behavior or an automatic updater without explicit user instruction.

`MainToolbarWindow.Dock.cs` holds the compact native Pocket Dock view and its contextual menus. `MainToolbarWindow.cs` retains the Classic view and common window lifecycle. Both share one controller and the same tools, shortcuts and document. `ToolbarLayout` is validated as `PocketDock` or `Classic`; missing legacy values migrate to Pocket Dock. Both views use the same local theme and scaling/position preferences. Selected icons use `AccentTextBrush` to remain legible in the light theme and expose selected status to accessibility tools.

## Release gate

Run the runtime suite and manually check click-through, Escape fallback, toolbar switching, foreground-app changes, tray cleanup, rendering, session save/open, modal/export transitions, monitor hotplug and mixed-DPI hardware before calling a build fully verified. Build success and static audit success do not establish those properties. Keep machine-specific reports and generated test data outside the published source.
