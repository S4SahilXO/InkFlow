# Security and privacy

InkFlow intentionally contains no network clients, accounts, telemetry, advertising, cloud integration, automatic updates, startup registration or external process launching. Normal operation requires no internet connection and no administrator privileges. The manifest uses `asInvoker` with `uiAccess=false`.

## Local data

Preferences and opt-in annotation recovery are stored in the current user's local application data directory. Explicit Save/Export uses the destination selected by the user. Sessions contain vectors and text and can contain sensitive information. Plain sessions are readable by anyone with access to the file.

Optional session protection uses the installed `System.Security` library's Windows DPAPI with `DataProtectionScope.CurrentUser`. It does not invent encryption, store keys/passwords or use machine-wide protection. Protected bytes wrap the same validated JSON; no plaintext temporary file is written for a protected save. Protected imports have byte limits before and after decryption. These files are tied to the Windows user/profile and may be unavailable on another PC or after profile/key loss. Other software running as the same user can also use DPAPI. This is not protection against a compromised current-user session. See [Microsoft's scope documentation](https://learn.microsoft.com/en-us/dotnet/api/system.security.cryptography.dataprotectionscope?view=netframework-4.8.1).

Protection is off by default and applies to session/recovery files, not PNG/JPEG exports or general preferences. Protection is detected from the same file stream that deserializes the session, then retained for the open document. Save, Save as, Quick save and autosave all retain that status so an off default does not silently create an unprotected copy of an opened protected session. Text-format preferences explicitly reject typed text or stroke coordinates.

JSON uses `DataContractJsonSerializer` with a fixed DTO graph, not an executable or polymorphic object format. Imports are bounded to 32 MiB of JSON (plus bounded DPAPI overhead), 10,000 annotations, 500,000 points in total, 20,000 points per stroke, 16 layers and 10,000 characters per text item. Layer IDs/references, tools, finite coordinates, pressure, dimensions, opacity and colors are validated. External font paths/URIs are rejected. The XAML loader reads only the trusted theme embedded in the executable; user files never reach it.

Writes use a unique temporary sibling and flush, then replace/move. Replacement retains a unique recovery backup until commit succeeds and retries only temporary sharing/locking errors, with six waits totaling at most 1.575 seconds. Permission failures are not bypassed or silently ignored. If exceptional replacement recovery or backup cleanup fails, the error reports the preserved backup path. Cleanup touches only app-created temporary/backup files, never unrelated user files. There is no destructive cleanup utility. The Windows file-replacement error behavior and recovery cases were checked against [Microsoft's ReplaceFile documentation](https://learn.microsoft.com/en-us/windows/win32/api/winbase/nf-winbase-replacefilea).

Generated quick-save names include a random suffix and use a create-only atomic move. Even if the name collides, the existing file is not replaced. Explicit ordinary Save retains replacement behavior for the user's chosen destination.

## Screen capture and input

There is one desktop capture implementation. Only the explicit Export and Freeze command paths call it. Autosave and pointer movement never call it. Freeze holds a still image in memory until released, display reconfiguration or exit; nothing automatically writes it to disk. Explicit exports can include all visible monitors and sensitive content, so the export dialog describes this behavior. Windows may return blank/blocked content for protected windows.

Returning to desktop interaction also releases the frozen image so input is not passed to applications concealed behind a stale capture. Frozen views are temporarily hidden while dialogs need click-through input, and zoomed-out frozen margins stay opaque.

Layer visibility controls rendering/export only; hidden and locked layers remain in saved sessions. Partial erasing uses native WPF vector stroke splitting rather than painting over content, as supported by [WPF's erase-result API](https://learn.microsoft.com/en-us/dotnet/api/system.windows.ink.stroke.geteraseresult?view=netframework-4.8.1). History still retains earlier annotations until trimmed or the document is closed. Erasing is therefore not secure deletion.

Global shortcuts use `RegisterHotKey`, not keyboard hooks. They do not record what users type. Escape is registered only in drawing mode and unregistered for dialogs and click-through mode. Conflicts are reported; Ctrl+Alt+Escape is a configurable fallback. Input-transparent overlay styles and independent toolbar windows prevent intended click-through operation from blocking other apps. If Windows rejects an overlay style change, that overlay is hidden and an error is displayed in the toolbar.

Always-on-top recovery listens only for Windows foreground-app changes using `SetWinEventHook` with `EVENT_SYSTEM_FOREGROUND`, out-of-context delivery and own-process events excluded. It queues a non-activating toolbar reposition, preserves the current input mode, and skips hidden toolbars and modal dialogs. It does not inspect or log window titles, contents, keys or mouse activity, and it releases the notification registration on exit. See [Microsoft's event-hook documentation](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-setwineventhook).

Drawing mode uses an almost transparent alpha-1 fill so the native layered window receives mouse/stylus input; zero-alpha pixels were observed passing through during testing. Normal mode is fully transparent and click-through uses the explicit native style. The input fill is not part of saved annotations or annotation exports. See [Windows layered-window hit testing](https://learn.microsoft.com/en-us/windows/win32/winmsg/window-features).

## Native calls and flagged operations reviewed

| Operation | Purpose |
| --- | --- |
| user32 RegisterHotKey / UnregisterHotKey | User-configurable global commands and cleanup |
| user32 Get/SetWindowLongPtr | Tool-window, no-activate and input transparency styles |
| user32 SetWindowPos / GetWindowRect | Physical-pixel monitor placement and toolbar positioning |
| user32 EnumThreadWindows / GetWindowThreadProcessId / IsWindowVisible / WM_NCHITTEST | Protect only InkFlow's own floating controls from overlay ink/input; no other application content is inspected |
| gdi32 DeleteObject | Release screenshot bitmap handles |
| Graphics.CopyFromScreen | One explicit desktop capture for Export/Freeze |
| File.Replace / Move | Atomic writes with a recovery backup and bounded sharing/lock retries |
| File.Delete | Only unique temporary/backup files created by the same write operation |
| XamlReader.Load | Trusted embedded theme only |
| WindowsIdentity / Mutex | Per-user single-instance guard; no identity is transmitted |
| ProtectedData.Protect / Unprotect | Optional current-user Windows DPAPI session protection |

Source inspection found no HTTP/socket APIs, shell commands, process launching, registry writes, unsafe binary deserialization, hard-coded credentials or admin elevation. XML namespace URLs in XAML/the manifest identify schemas; they are not download operations.

## Dependencies and limits

Application dependencies are installed Microsoft Windows/.NET Framework libraries only. There are no direct or transitive NuGet packages. Ponytail is a project-local development instruction file under the MIT license and is not bundled into or loaded by the app. See [dependency inventory](docs/DEPENDENCIES.md).

The unsigned executable is subject to Windows Application Control. The latest local automated run passed 74 tests without security-setting changes. Source review found no application network clients. Point-in-time endpoint observations do not establish continuous traffic monitoring or penetration-test coverage. Broader UI, mixed-DPI/multi-monitor and physical stylus testing remains necessary. InkFlow does not access secure desktops or bypass protected windows/security controls.

The optional installer is a separate, local PowerShell script, never invoked by the app. It verifies the two expected package files against SHA-256 digests, copies them to the fixed current-user Programs location and can create a desktop shortcut only when requested. Digests detect corruption; they are not publisher signatures. It refuses nonempty destinations and existing shortcut names, uses no recursive deletion, and rolls back only files it just created on failure. It neither launches the app nor changes registry/startup entries, services or security policies. An earlier package passed first installation. The current 1.4.0 binary was updated separately with a verified backup; this first-install script still refuses to overwrite installations.

The protected UI regions use Microsoft-documented [WM_NCHITTEST/HTTRANSPARENT](https://learn.microsoft.com/en-us/windows/win32/inputdev/wm-nchittest) and [EnumThreadWindows](https://learn.microsoft.com/en-us/windows/win32/api/winuser/nf-winuser-enumthreadwindows) on the InkFlow UI thread. Only window bounds are used; no other application content is read.
