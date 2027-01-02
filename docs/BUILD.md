# Building Slate on Windows

[Overview](../README.md) · [Renderer notes](../work/Native-preview.md)

## Desktop application

Use Windows x64, PowerShell 7 and .NET Framework 4.8 with the WPF assemblies and compiler under `C:\Windows\Microsoft.NET\Framework64\v4.0.30319`. Start in the repository root with a writable working directory.

```powershell
.\Build.ps1
.\outputs\Desktop\Slate.exe
```

The script restores AvalonEdit, embeddable CPython 3.12, Python packages and identification icons from their publishers. It checks downloads against [dependencies.json](../dependencies.json), embeds the fonts and compiles the desktop host. It does not launch Minecraft. After the first successful restore, use `.\Build.ps1 -Offline` to rebuild locally.

Keep the output directory together. The worker expects its Python libraries beside it. The launcher uses built-in fallback artwork when optional cover images are absent. Local game clients, libraries, installed mods and personal configuration are excluded from Git. A fresh build does not include the optional GPU inspector.

## Guest mode and accounts

Browse as a guest to review the interface without signing in. Launching the full game requires Java Edition access. For a separately registered build, configure an authorized public client ID in Accounts. The loopback redirect is `http://localhost:36471/`. Microsoft sign-in opens in the system browser. The Windows launcher uses local data protection for saved refresh tokens. The optional `SLATE_DIAGNOSTIC_CLIENT_ID` pins the expected public ID for diagnostic checks. Do not commit credentials, account files or diagnostic logs.

CurseForge website search requires no key. See [integration review](CURSEFORGE.md) for the private developer test path and current limitations.

## Offline checks

```powershell
.\outputs\Desktop\runtime\python.exe -B work\auth_audit.py
.\outputs\Desktop\runtime\python.exe -B work\provider_audit.py
```

These tests use simulated responses. The separate desktop harness in [LaunchTests.cs](../work/LaunchTests.cs) exercises network services, optional artwork and test installs. Run it only in a prepared development environment.

## Optional native inspector

Build the desktop first. Supply a local JDK 21, matching Java Edition client and dependencies, and Zig 0.14.1. The renderer expects Windows x64, Direct3D 9Ex and WGL_NV_DX_interop on the same adapter.

```powershell
.\work\NativeRenderer\Build.ps1 -Jdk $jdk -Libraries $libraries -ClientJar $client1216 -Zig $zig
```

The script prints the new app path under `outputs/NativeBuild-…/app`. For 1.21.7 and 1.21.8 use `BuildVersions.ps1` with that app directory and matching client JARs and mappings. For the limited 1.21.1 inventory adapter use `BuildInventory.ps1` with the app directory, matching libraries and client. Keep referenced client files in place.

The validation hooks, legacy preview bridge and earlier laboratory prototypes are development tools. They do not run during the desktop build. The production inspector uses the native renderer and GPU sharing. Review [known differences](../ROADMAP.md) before relying on a preview for release decisions.

## Optional in-game client

The 0.1.2 Windows download includes Slate Client 0.6.2 for Fabric on Minecraft Java 1.21.6. To build it from source, put JDK 21 on PATH, set $intermediary to your local Fabric intermediary client JAR for 1.21.6 and $libraries to your Minecraft libraries directory. Run the following from the repository root after the desktop build.

```powershell
.\work\SlateClient\build.ps1 -Intermediary $intermediary -Libraries $libraries -Output "$PWD\outputs\Desktop\runtime\slate-client-1.21.6.jar"
```

See the [client guide](../work/SlateClient/README.md) for module and HUD controls. The desktop and Fabric client have separate version numbers.
