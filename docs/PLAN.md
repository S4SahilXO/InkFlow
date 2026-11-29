# Implementation plan

Native WPF windows: an independent floating toolbar and one transparent window per monitor. A shared document stores vector annotations in physical desktop coordinates. Each overlay converts its own DPI to document coordinates. Standard WPF stroke rendering handles mouse/stylus ink; shapes and text share the document and bounded delta history.

Use C#, WPF, built-in JSON data contracts, Windows Forms only for monitor enumeration, tray icon and explicit screen capture, and narrowly scoped Win32 APIs for window styles, monitor placement and global shortcuts. No NuGet packages or network code in the application.

Implement tools, history, validated atomic session storage, explicit exports, palettes, configurable shortcuts/settings, annotation zoom, freeze and spotlight. Persist preferences only; annotation autosave is opt-in. Screen captures only follow an explicit user command and remain in memory until exported. Session imports have byte, count, coordinate and text limits; no XAML or executable content is imported.

Validation: compile release with installed Roslyn; run dependency-free STA tests of history, geometry, malformed imports, JSON round trips, settings, colors and rendering. Run native UI smoke tests where available. Document untested hardware paths (stylus, mixed-DPI monitors) honestly. Audit source and release dependencies and produce a minimal portable folder and ZIP.

Risks: secure desktop/exclusive fullscreen applications are outside normal overlay support; global shortcuts can conflict; mixed-DPI hardware requires real hardware verification; screen captures can include confidential visible content and therefore are never automatic. Optional installer, startup registration and layers are excluded initially as allowed by the brief.
