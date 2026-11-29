# InkFlow

A private Windows desktop annotation application built with C# and WPF. No accounts, subscriptions, advertisements, telemetry, automatic updates, or application network code. No third-party application packages.

**Current source version: 1.4.1.** The latest local automated run passed 74 tests and 30 static checks. The application includes a compact toolbar, an eye toggle, undoable one-click clearing, protected floating controls and always-on-top recovery when switching apps. Full stylus, multi-monitor and long-duration UI verification remains necessary.

## Run

On Windows x64 with **.NET Framework 4.8.1**, build from source using the commands below. Generated executables, installers and test data are excluded from Git. After building, open `artifacts/portable/InkFlow.exe`, keeping `InkFlow.exe.config` beside it. A full Release also creates portable, installer and source ZIPs plus `SHA256SUMS.txt` under `artifacts/`.

This is a framework-dependent portable application; the Windows framework is not bundled. The executable is unsigned, so application-control policies may prevent it from running. Save your drawing and exit an existing copy before opening another build.

InkFlow starts in Normal mode. Select a tool, or press **Ctrl+Alt+P**, to start drawing. **Escape**, **right-click**, or **Ctrl+Alt+Escape** returns to click-through interaction. The toolbar stays independently accessible. Hide it with the dash button or Ctrl+Alt+H; use the tray icon to show it again. Use **Exit** on the toolbar or tray menu to quit.

**Pocket Dock is now the default native toolbar.** It uses a narrow vertical rail. Click the pointer button to switch drawing/desktop interaction; right-click it for all three modes. Click a pen, highlighter, eraser or shape tool again (or right-click it) for its options. The color circle opens favorites and opacity; More contains selection, redo, layers, save/open/export, presentation tools, zoom, settings, hide and exit. Text formatting is on the text tool's right-click menu. Drag the grip at the top to move the dock. Settings → Toolbar → Layout switches between Pocket Dock and the original Classic full panel. Existing settings without a layout field migrate to Pocket Dock while retaining other preferences.

## Tools and controls

- **Trash button:** one click clears ink, shapes and text across all layers and removes temporary laser trails. Undo restores cleared document annotations. The pen can stay selected.
- InkFlow's toolbar, menus and other floating controls have protected input/rendering regions. An active stroke or eraser gesture ends at the last safe sample when it approaches a control, including a pointer jump across the whole control. Mouse/stylus capture is released so the next idle click can select a button without Escape. These protections apply to InkFlow's own UI.
- Pocket Dock now fits its controls automatically: about **52 logical pixels wide** at normal size, with only a small outer margin. The **eye button** hides all writing/text with one click and restores it with the next. A crossed-out eye means hidden. Nothing is deleted or removed from undo history. Both actions leave the desktop clickable; select a drawing tool to resume. The same action is available in Classic and through the configured visibility shortcut (default Ctrl+Alt+D).
- Hover toolbar buttons or menu commands for their names, configured shortcuts and help. Tooltips appear after about 300 ms, work on disabled buttons, and update when shortcuts change. Actions without a shortcut say **Not assigned**; failed registrations say **unavailable**. Fields and sliders explain their editing keys.
- The UI update adds a borderless rounded dock, rounded buttons, menus, fields and tooltips, and a minimal lavender pen-nib logo. Keyboard focus remains visible.
- Fine pen, bold pen, highlighter and marker share a pressure-aware WPF stroke renderer. Thickness sets the base width; bold, marker and highlighter apply wider tips.
- Laser ink fades near its configurable expiry and is excluded from sessions and exports unless explicitly preserved with Ctrl+Alt+L (or the laser tool's right-click menu).
- Eraser offers whole strokes/objects or true partial ink erasing through its right-click menu or Settings. Partial erasing uses WPF vector splitting, retains editable fragments, and leaves shapes/text alone. Both modes use the active, visible, unlocked layer. Clear is undoable. History retains up to 120 operations with a point budget.
- Layers supports up to 16 named layers, selection, ordering, visibility, locks, per-layer clear and undoable deletion. Hidden layers are excluded from image exports. All layers remain in editable sessions. Right-click Clear for active-layer clearing; its normal click clears all layers, including locked layers, with undo protection.
- Line, arrow, rectangle, circle, ellipse and triangle support color, thickness and optional fill. Shift constrains proportions or snaps lines to 45-degree angles. The line tool and optional grid serve as alignment guides.
- Text opens an editor at the clicked location, with local font selection, color, size, bold, italic, underline, background and box dimensions.
- Select moves an annotation; drag its bottom-right handle to resize. Double-click text to edit it.
- The color studio supports HEX, RGBA and HSV, stroke opacity, recent colors, up to 24 favorites and up to 16 named palettes. The toolbar displays the first seven favorites; all favorites are available in the color studio.
- Zoom scales annotations from each monitor's origin, from 25% to 400%; it does not magnify the desktop. Reset with 1:1, or right-click 1:1 for preset levels.
- Freeze explicitly captures a still desktop into memory. Zoom then magnifies the frozen image and its annotations without further screen captures. Click Freeze again or return to desktop interaction with Escape to release it. Zoomed-out frozen views use opaque margins. Spotlight dims around the pointer; Grid supplies alignment guides.

Drag the Pocket Dock grip or the Classic toolbar heading to move it. Settings controls layout, theme, compact/normal/expanded size, opacity, topmost behavior, edge pinning, auto-collapse, pen defaults, laser duration, spotlight radius, shortcuts and local storage. Auto-collapse keeps Pocket Dock's grip and interaction button available and waits while a dock menu is open. While drawing, the toolbar stays above the drawing layer even if the usual topmost option is off.

## Save and export

**Save** writes an editable `.inkflow` JSON session. Right-click Save for **Save as** or **Quick save**. **Open** validates a session before replacing the document. Unsaved work prompts before opening another session or exiting. Quick save uses the configured local folder, or opens Save when no folder is configured.

Quick save creates a uniquely named copy and refuses to replace an existing file; it leaves the main Save destination unchanged. Opening or saving a protected document retains its protected status for subsequent Save, Save as, Quick save and recovery writes, even when the default protection setting is off. Finish a drawing gesture before saving if you want it included in that save.

**Export** offers annotations only, desktop only, or desktop plus annotations; PNG or JPEG. PNG annotations have transparency. JPEG annotations use white. Desktop export performs one user-requested capture of all monitors; when Freeze is active, it uses the magnified in-memory still instead. Exports omit temporary laser ink, hidden layers, selection handles, spotlight and grid. The drawing visibility toggle does not change layer visibility or export contents.

Preferences are stored in `%LOCALAPPDATA%\InkFlow\settings.json`. Optional autosave, **off by default**, stores only annotation data in `recovery.inkflow` every 30 seconds after changes. Startup asks before restoring recovery. Disabling autosave does not delete an existing recovery file. No screenshots or sessions are automatically uploaded or transmitted. User-selected session/image destinations are respected.

For isolated local testing, launch with `--data-dir "C:\path\to\a\test-folder"` to use a different preferences/recovery directory.

**Optional protected sessions:** enable Windows account protection in Settings → Storage. The built-in Windows DPAPI protects session and optional recovery content for the current Windows user; it is not a password-based, portable encryption format. Other accounts/PCs may be unable to reopen the file. Keep a plain copy before protecting content if portability matters. An opened/protected document retains protection across Save as, Quick save and recovery as well as Save; turning off the default applies to new, unprotected documents. Image exports are not encrypted.

**Optional per-user installation:** after building a Release, extract `artifacts/InkFlow-installer-win-x64.zip` and, where local script policy permits, run `Install.ps1` (or `Install.ps1 -DesktopShortcut`). It verifies package hashes and copies only the app/config to `%LOCALAPPDATA%\Programs\InkFlow`. `-WhatIf` previews without installing. It refuses a nonempty destination, does not register startup/services, and does not start the application. This is a first-install PowerShell package, not an updater, MSI or signed setup executable. It never changes execution policy or Application Control.

## Default global shortcuts

All entries can be changed or disabled in Settings. Registration conflicts are reported. Names use WPF key syntax: `D1` is the number-row 1 key; `OemPlus` / `OemMinus` are + / −.

| Keys | Action |
| --- | --- |
| Ctrl+Alt+P | Drawing / click-through |
| Ctrl+Alt+D | Show/hide ink |
| Ctrl+Alt+1–5 | Fine, bold, highlighter, marker, laser |
| Ctrl+Alt+E / S / T | Eraser / rectangle / text |
| Ctrl+Alt+Z / Y | Undo / redo |
| Ctrl+Alt+C | Color studio |
| Ctrl+Alt+Plus / Minus | Increase/decrease base thickness |
| Ctrl+Alt+Up / Down / 0 | Zoom in / out / reset |
| Ctrl+Alt+X | Clear, with undo |
| Ctrl+Alt+H | Hide/show toolbar |
| Ctrl+Alt+Q | Quick-save annotation session |
| Ctrl+Alt+L | Preserve active laser strokes as normal editable ink |
| Ctrl+Alt+Escape | Return to click-through |
| Escape, during drawing | Return to click-through, if registration succeeds |

## Build and check

Use the installed Visual Studio Build Tools Roslyn compiler and .NET Framework 4.8.1. Nothing is automatically downloaded or installed.

```powershell
.\build\Build.ps1 -Task Build
.\build\Build.ps1 -Task Test
.\build\Build.ps1 -Task Release
python .\build\Audit.py
```

`Release` builds the application, compiles and runs tests, and creates the portable ZIP only if those steps succeed. The current package followed this full workflow. `-CompileTestsOnly` explicitly skips test execution and produces an **unverified** package; it was used for earlier builds when execution was blocked. The solution also builds with installed MSBuild:

```powershell
& 'C:\Program Files (x86)\Microsoft Visual Studio\18\BuildTools\MSBuild\Current\Bin\MSBuild.exe' .\InkFlow.sln /p:Configuration=Release /p:Platform=x64
```

See [DEVELOPMENT.md](DEVELOPMENT.md) for structure and commands, [SECURITY.md](SECURITY.md) for the security review, and [dependency inventory](docs/DEPENDENCIES.md) for platform requirements. Machine-specific inspection, test logs and deployment history stay local.

## Limits

Normal visible Windows applications are the target. Secure desktop, UAC prompts, protected content and some exclusive fullscreen applications cannot be overlaid or captured. Mixed-DPI multi-monitor operation and physical stylus input need hardware verification. Session coordinates are physical pixels; changed monitor arrangements can leave older content offscreen. Cross-monitor strokes start separately on each monitor.

No startup registration, live desktop magnification, raster erasing of text/shapes, signed setup/MSI or automatic laser preservation is implemented. Text formatting defaults are remembered without storing the typed annotation text in preferences. The per-user installer supports first installation and refuses to overwrite existing files. Automated checks and limited native smoke tests pass; full performance, latency, hardware and long-run stability coverage is still pending.
