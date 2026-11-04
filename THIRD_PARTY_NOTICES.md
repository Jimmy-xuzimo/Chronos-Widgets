# Third-party notices

- **Microsoft .NET 10 / WPF / Windows Forms**: runtime and framework libraries, primarily MIT. The self-contained payload includes the framework packages' original license and third-party notice files under `licenses/`. See [dotnet/runtime](https://github.com/dotnet/runtime/blob/main/LICENSE.TXT) and [dotnet/wpf](https://github.com/dotnet/wpf/blob/main/LICENSE.TXT).
- **Inno Setup**: installer bootstrap and uninstall engine, distributed according to [its own license](https://github.com/jrsoftware/issrc/blob/main/license.txt). It is a build tool and installer engine, not a library linked into the WPF app. The source repository does not vendor the compiler.
- **System fonts**: Windows-provided Segoe UI / Microsoft YaHei are referenced by name; font files are not redistributed.
- **Workspace SVG icons**: owner-created icons reused from Chronos Monitoring. This repository's Apache-2.0 permission applies to the copies here; it does not assert a license change for unrelated upstream files.

No Lively Wallpaper or other wallpaper application's source is included. The shell integration is a small independent Win32 interop implementation; Explorer's desktop-layer discovery is undocumented and has a visible fallback.
