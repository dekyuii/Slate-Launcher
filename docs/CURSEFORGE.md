# CurseForge integration review

[Slate overview](../README.md) · [Development roadmap](../ROADMAP.md) · [UI source](../work/Launch.cs) · [Request implementation](../work/LaunchBuild/runtime/slate.py)

## Purpose

Slate is an independent Windows launcher and creation workspace for Minecraft Java Edition. A player can select a Minecraft version, find compatible content, edit project files and build resource packs. CurseForge discovery would let that player find relevant projects without leaving the selected game version or confusing results from different providers.

The requested integration covers **catalog search and project links** for mods, resource packs, shaders, data packs and modpacks. A player chooses CurseForge explicitly. Selecting a result opens its project on CurseForge, where the player can review the creator’s information and obtain files.

![Slate’s CurseForge website search for data packs without an API key](images/curse.png)

## What is working today

- Without a key, Slate opens a CurseForge website search on request. A player can enter a query and choose a content type.
- The native provider has offline tests for all five content types. **Live keyed results have not been verified.**
- Slate does not install, mirror or redistribute CurseForge project files. The direct install and archive workflows shown in the main guide are Modrinth features.

## Request and data flow

| User action | Request | Data used |
| --- | --- | --- |
| Select a content type | `GET /v1/categories` | Minecraft game ID 432 and the classes-only flag. Resolve the matching class ID. |
| Search, sort or change page | `GET /v1/mods/search` | Game and class IDs, selected Minecraft version, search text, sorting and a page of 12 results. Mod searches also specify Fabric. |
| View cards | HTTPS requests to allowed ForgeCDN image hosts | Project thumbnail and optional gallery image. |
| Open a project | Browser navigation to `www.curseforge.com/minecraft/…` | The project’s public category and slug. |

The browser shows project names, creator names where available, descriptions, download counts and imagery. Provider-specific cache keys keep results separate. Search and artwork caches are in memory. No background catalog crawl is included. The CurseForge requests do not send Microsoft account data, player tokens, worlds or local pack files.

## How to review

1. [Build Slate](BUILD.md) and open **Mods** as a guest.
2. Select a game version, pick **Data packs**, then choose **CurseForge**. Test the website search without credentials.
3. Inspect `LibraryTabs`, `WebsiteSearch` and `FetchMods` in [Launch.cs](../work/Launch.cs). Inspect `curse_search` in [slate.py](../work/LaunchBuild/runtime/slate.py).
4. Run the [offline provider tests](../work/provider_audit.py) to see the simulated requests, host checks and response mapping.
5. After approval, validate live searches, attribution, result counts, error states and project links before enabling a public integration.

## Key handling and release boundaries

The developer test path reads `CURSEFORGE_API_KEY` from the process environment and uses the `x-api-key` header for CurseForge API calls. The key is excluded from source, saved app preferences and screenshots. API redirects are disabled. Image requests use separate headers. Use a private development session and keep keys out of shared builds and issue reports.

Before any public keyed release, confirm an approved credential deployment model with CurseForge. Keep website search available if authorization is unavailable. Direct CurseForge file installation is outside this milestone. Any future proposal must address creator distribution preferences, attribution and authenticated downloads.

[CurseForge API reference](https://docs.curseforge.com/rest-api/) · [Third-party API terms](https://support.curseforge.com/support/solutions/articles/9000207405-curse-forge-3rd-party-api-terms-and-conditions) · [File download authentication](https://blog.curseforge.com/introducing-api-key-authentication-for-curseforge-file-downloads/)
