# Dependency inventory

| Name | Version | Purpose | Source / license | Type / necessity |
| --- | --- | --- | --- | --- |
| .NET Framework | Installed 4.8.1; CLR v4 | C#, collections, safe JSON, file I/O, WPF text/ink/geometry | Microsoft, installed Windows framework licensing | Platform runtime; required |
| WPF: PresentationCore, PresentationFramework, WindowsBase, System.Xaml | Framework 4.x assemblies shipped with 4.8.1 | Native UI, transparent windows, strokes and image encoders | Microsoft, installed framework | Platform libraries; required |
| System.Drawing / System.Windows.Forms | Framework 4.x assemblies shipped with 4.8.1 | Explicit capture, monitor enumeration and tray integration | Microsoft, installed framework | Platform libraries; no extra distribution |
| System.Security / Windows DPAPI | Framework 4.x assembly shipped with 4.8.1 | Optional current-user session protection | Microsoft, installed framework | Platform library; no download or extra distribution |
| user32.dll / gdi32.dll | Installed Windows build 26300 | Window styles/position, shortcuts, bitmap handle disposal | Microsoft Windows | OS libraries; required |
| Visual Studio Build Tools / Roslyn / MSBuild | Installed Visual Studio 18 toolchain | Compile source and test projects | Microsoft, existing installation | Development only |
| Windows SDK | Installed 10.0.26100.0 | Environment capability; no SDK binaries distributed | Microsoft, existing installation | Development only; not used as a downloadable dependency |
| Python | Installed 3.14 | Static audit and official skill installer helper | Python Software Foundation | Development only; no application dependency |
| Ponytail | Optional development guidance | Development instructions used during implementation | [DietrichGebert/ponytail](https://github.com/DietrichGebert/ponytail), MIT | Local development tool only; not required to build and not included in the published source |

**NuGet packages: none. Transitive NuGet packages: none.**

No third-party executable dependency is bundled. Optional local agent instructions are excluded from Git and are not needed for compilation, tests, packaging or runtime. Consult the upstream repository for that tool and its license.

Builds use installed framework DLLs as references. Framework files are not copied into the portable folder. The folder contains only `InkFlow.exe` and `InkFlow.exe.config`.
