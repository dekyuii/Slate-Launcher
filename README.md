# Slate Launcher

[Download Slate 0.1.2 for Windows x64](https://github.com/dekyuii/Slate-Launcher/releases/download/v0.1.2/Slate-0.1.2-Windows-x64.zip) · [Release notes](https://github.com/dekyuii/Slate-Launcher/releases/tag/v0.1.2) · [In-game client](work/SlateClient/README.md)

**Launch Minecraft Java Edition, manage mods and paint resource packs in one Windows workspace.**

[CurseForge integration](docs/CURSEFORGE.md) · [Build from source](docs/BUILD.md) · [Roadmap](ROADMAP.md) · [User guide](work/Slate-Guide.md)

![Slate full-bleed home screen with floating navigation and the Play 1.21.1 Fabric button over Tricky Trials artwork](docs/images/launcher-0.1.2.png)

Slate keeps each Minecraft version in its own instance. Pick a release, browse compatible projects, then switch to the editor or Pack Studio without closing your work. Guest mode lets you explore and create. Playing requires a Microsoft account with Minecraft Java Edition access.

## New in 0.1.2 · In-game module browser

Slate Client 0.6.2 gives all 55 modules distinct, rounded illustrations. The icons follow your accent colour in both grid and list views. The sidebar now shares the HUD menu’s row spacing and highlights, with the account menu aligned to the footer.

To try it, select **Minecraft Java 1.21.6** with **Fabric**, enable **Slate Client** in Game settings and restart Minecraft. Press **Right Shift** in a world. Click a module to configure it or right-click for shortcuts.

![All 55 Slate module illustrations rendered together in the default lavender accent](docs/images/modules.png)

[Module settings, profiles and HUD controls](work/SlateClient/README.md)

## Discover content for your version

![Modrinth texture results with resolution filters, creator attribution and the provider switch](docs/images/textures.png)

Ctrl-click to select multiple items. Right-click an item or selection to see available actions. Expand the confirmation to review the files before installing or removing them.

Switch between a visual grid and a compact list. Filter textures by resolution, browse shaders by style, or check a mod’s release history and supported environments before installing it.

| Content | Modrinth workflow |
| --- | --- |
| Mods | Review shared Fabric dependencies, install a selection or remove files with Undo. |
| Textures | Install a resource pack in the selected instance and enable it in Minecraft. |
| Shaders | Install a shader ZIP and select it in a compatible shader loader. |
| Data packs | Download a ZIP and choose the world that receives it. |
| Modpacks | Download a verified `.mrpack` archive for import in a compatible launcher. |

**CurseForge is a separate provider.** Website search works without an API key. The native integration is designed for read-only discovery and links back to creator project pages. It has passed offline tests and awaits live API validation. The screenshots of populated results show Modrinth. [Review the exact requests, key handling and test plan](docs/CURSEFORGE.md).

## Create and inspect

![Pack Studio with a pixel canvas, layers and the native block inspector](docs/images/inspector.png)

Paint on layers, inspect animated textures and export a resource pack ZIP. The optional native inspector shares a GPU surface with the editor. Preview support depends on the exact game version and graphics hardware. [Renderer scope and limitations](work/Native-preview.md)

| Shader discovery | Code editor |
| --- | --- |
| [![Compact shader results](docs/images/shaders.png)](docs/images/shaders.png) | [![Java project in the Slate editor](docs/images/editor.png)](docs/images/editor.png) |
| Browse compatible projects in a list. | Edit project files, check metadata and use Git. |

## Try the development build

Use Windows x64 and PowerShell from the repository root. The first build downloads dependencies. Review [the build guide](docs/BUILD.md) for prerequisites, optional rendering components and tests.

```powershell
.\Build.ps1
.\outputs\Desktop\Slate.exe
```

The repository contains development source. The screenshots show the development setup with optional artwork and rendering components. Game binaries, user accounts, installed projects and provider keys are excluded.

## Explore the code

- [Launcher and content browser](work/Launch.cs) · [Python provider and launch worker](work/LaunchBuild/runtime/slate.py)
- [Texture workspace](work/StudioView.cs) · [Inspector](work/Inspector.cs) · [Native renderer](work/NativeRenderer)
- [Authentication tests](work/auth_audit.py) · [Discovery tests](work/provider_audit.py) · [Roadmap and validation](ROADMAP.md)

**Independent project.** Slate is not an official Minecraft product. It is not approved by or associated with Mojang or Microsoft. CurseForge and Modrinth are independent services. Project names, artwork and trademarks belong to their respective owners. [Third-party notices](docs/NOTICES.md)
