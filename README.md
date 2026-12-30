# Slate Launcher

Slate is an independent Windows launcher and editing workspace for Minecraft Java Edition. It lets players choose a game version, manage Fabric mods and create resource packs in one desktop app.

![Slate Launcher in guest mode with version selection, Modrinth results and editing tools](./launcher.png)

## What players can do

- Choose Vanilla or Fabric and adjust memory, resolution and fullscreen settings.
- Search Modrinth for compatible mods and manage installations by game version.
- Paint textures, import PNGs and export a resource pack as a ZIP.
- Edit project files and keep a list of named waypoints.

## Why Slate requests Minecraft services access

Slate is in development. Guest mode provides access to the editing and mod management tools. Launching the full game requires a Microsoft account with Minecraft Java Edition access.

Slate needs Minecraft services access to authenticate the player, retrieve their Java profile and start the selected game version with the correct account. Microsoft sign-in opens in the system browser using OAuth with PKCE. Slate does not ask for the player's Microsoft password. It protects saved refresh tokens locally with Windows Data Protection. Players can remove saved accounts from the Accounts screen.

Slate is an independent project. It is not an official Minecraft product and is not approved by or associated with Mojang or Microsoft.
