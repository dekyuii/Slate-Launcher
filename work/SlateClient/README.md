# Slate Client 0.6.2 · Fabric for Minecraft Java 1.21.6

Launch Slate with Fabric 1.21.6 and enable Slate Client in Game settings. Restart Minecraft after updating. Press **Right Shift** in a world.

## Module settings

Left-click a card to open settings or the associated tool. Right-click for shortcuts. Enable modules in settings. The settings header has a back arrow, local search and a **…** menu. Ctrl+F filters the open module. Escape clears that filter before returning to the browser. Use arrow keys and Enter to select dropdown values. HUD controls include alignment, scale and placement. The two columns stack when the workspace is narrow.

## Sidebar

Scroll over the category list to reach the workspace tools. The account footer shows your signed-in character and running game version. Click it and choose **Profiles** to switch Slate presets. **Manage profiles** opens the profile editor. Changing a preset leaves your signed-in account alone.

## Getting started

- Select a sidebar category, or press **Ctrl+F** to search names, descriptions and options. Escape closes search. Grid and list are remembered by profile.
- Click a switch to enable a module. Arrows open tools. Right-click any entry to configure it, edit a keybind or reset the module. Delete clears a binding. The Keybinds tool checks registered Minecraft bindings and Slate shortcuts. Mods that read keys directly may have additional conflicts.
- Move and resize the sidebar and workspace independently. Right-click the Slate header to reset window geometry. Use **Edit HUD** to enable and select a widget. Drag to position, hold left Alt to bypass nearby widget snapping and use the scale slider. Configure includes alignment, automatic placement, background and opacity. Native item and effect sprites retain Minecraft's own opacity.
- Each of the three profiles stores its own widget layout, colours, options, visibility and bindings. The two window positions are global. Export writes a visual preset to `config/slate-profiles/slate.properties`. Import requires confirmation. Bindings, private text, waypoint locations, screenshots and profile names stay local. Each export replaces the exchange file.
- Singleplayer-only controls are gated by Minecraft's integrated session check. Respect individual server rules for HUDs and local settings. Reduced debug information disables position, direction, day, speed and biome readouts. Chat filters act locally. Chat search reads the current game chat buffer and does not create an archive. Input history shows recent gameplay key labels only.
- **Pack Studio** lists installed `Slate - *.zip` exports for the running version. Install in the desktop editor first. Refresh rescans and discards pending selections. Use Apply to reload. **Resource packs** opens the entire Minecraft pack list.
- **Waypoints** lets you name and colour up to 20 manually saved locations per local world, dimension and profile. Select a saved row to display it. The item counter tracks the held item's type across the 36 inventory slots. Gear warnings include both hands and have a 30-second cooldown.
- FPS history covers up to 30 one-second samples. The graph shows 90 render intervals. Network reports Minecraft's rolling sent and received packet rates. GPU load is the value Minecraft supplies and can show N/A. A local connection may report 0 ms.
- The crosshair offers plus, dot and ring shapes. Zoom defaults to holding C and scrolling while held. View bobbing scales vanilla motion when enabled in Minecraft. Cinematic camera uses Minecraft's native smoothing. Weather toggles precipitation drawing. Brightness, particles and motion use vanilla option ranges. Chat typography controls the native font scale.
- Performance presets cap foreground FPS at 45, 90 or 240 and refresh HUD data at 3, 6 or 10 Hz. Lower Minecraft caps take precedence. HUD budget overrides the sample rate. Background FPS applies only while unfocused.

## Library

### System

| Entry | Function | Availability |
|---|---|---|
| FPS | Live, average and minimum FPS | Local HUD |
| Ping | Latency and recent history | Local HUD |
| Session time | Time in this connection | Local HUD |
| Watermark | Slate, FPS, ping and local time | Local HUD |
| Frame time | Frame pacing and spikes | Local HUD |
| Network | Received and sent packets/s | Local HUD |
| Memory | Used and allocated Java heap | Local HUD |
| System monitor | System CPU and game GPU load | Local HUD |

### World

| Entry | Function | Availability |
|---|---|---|
| Coordinates | Position, chunk and dimension | Local HUD · full debug info |
| Direction | Compass heading and angle | Local HUD · full debug info |
| World clock | Local time in your world | Local HUD |
| Biome | Current biome at your feet | Local HUD · full debug info |
| Waypoints | Named locations in this world | Singleplayer HUD |
| Local clock | Time on your computer | Local HUD |
| Day counter | World day from the server | Local HUD · full debug info |
| Speed | Movement in blocks per second | Local HUD · full debug info |

### Input

| Entry | Function | Availability |
|---|---|---|
| Keystrokes | Movement keys and mouse | Local HUD |
| Clicks per second | Left and right mouse clicks | Local HUD |
| CPS graph | Recent click rate history | Local HUD |
| Input history | Recent gameplay shortcuts | Local HUD |
| Keybinds | Review shortcuts and conflicts | Local tool |

### Gear

| Entry | Function | Availability |
|---|---|---|
| Armour | Durability by armour slot | Local HUD |
| Effects | Active effects and timers | Local HUD |
| Held item | Name and remaining durability | Local HUD |
| Durability alerts | Warn before gear breaks | Local alerts |
| Inventory | Your inventory contents | Local HUD |
| Item counter | Track a chosen item type | Local HUD |
| Equipment | Armour and both hands | Local HUD |

### View

| Entry | Function | Availability |
|---|---|---|
| Smooth zoom | Hold and scroll to zoom | Singleplayer |
| Crosshair | Custom first-person reticle | Local visuals |
| Cinematic camera | Minecraft mouse smoothing | Singleplayer |
| View bobbing | Adjust walking camera motion | Singleplayer |
| Held position | Adjust first-person items | Singleplayer |
| Particles | Vanilla particle density | Singleplayer |
| Motion effects | FOV changes and distortion | Singleplayer |
| Weather visuals | Local rain and snow rendering | Singleplayer |
| Damage tint | Colour flash when hurt | Local visuals |
| Fire overlay | Lower first-person flames | Singleplayer |
| Brightness | Vanilla brightness range | Singleplayer |

### Social

| Entry | Function | Availability |
|---|---|---|
| Chat timestamps | Local time beside messages | Local chat |
| Chat filters | Hide terms and repeated lines | Local chat |
| Chat appearance | Text scale, spacing and size | Local chat |
| Chat search | Find recent visible messages | Local tool |
| Mentions | Flag your name in chat | Local chat |
| Notifications | Slate alerts and shortcut status | Local HUD |

### Utilities

| Entry | Function | Availability |
|---|---|---|
| Screenshots | Browse and star local images | Local tool |
| Resource packs | Order packs and apply changes | Local tool |
| Pack Studio | Refresh installed pack exports | Local tool |
| Profiles | Name and switch presets | Local tool |
| Profile transfer | Import or export settings | Local tool |
| Quick actions | Open a custom shortcut menu | Local tool |
| Settings search | Search options across modules | Local tool |

### Performance

| Entry | Function | Availability |
|---|---|---|
| Background FPS | Cap FPS while unfocused | Local performance |
| HUD budget | Limit graph and data updates | Local performance |
| Performance preset | Frame cap and HUD refresh rate | Local performance |

## Validation scope

Tested in an authenticated, isolated singleplayer game. The validation folder contains the per-check results and captures. Profile and screen checks for each entry are separate from gameplay assertions. No public multiplayer server, third-party mod pack, real network latency or long-duration soak was tested. In particular, visual parity for fire, precipitation, camera motion, damage and held-item transforms needs further manual testing. Some tests supply local test data, including a durability change on a local item restored immediately, an effect, test chat and a sample Studio ZIP. Frame timing samples cover short runs at 1440 × 900 with a 60 FPS cap.

## Build

Keep this directory under work. ExportDesign.ps1 reads the shared desktop tokens from Design.cs, the Dark palette from Theme.cs and vector geometry from icons.json, then bundles slate.properties and the original IBM Plex Sans fonts and licence. Run on Windows with WPF available. Use build.ps1 with JDK 21, a Fabric 1.21.6 client-intermediary.jar and its matching launcher libraries directory. The client uses intermediary names directly and pins the Minecraft version in fabric.mod.json. A new version requires mapping and gameplay validation before enabling it. Place the resulting JAR alongside slate.py in Desktop/runtime.
## HUD editor

Shift-click to extend the selection. Drag or scale the selection together. Right-click a widget for controls or right-click empty space for paste and history. Group creates numbered groups and attaches widgets relative to the hotbar, title or subtitle areas. Alt-click an individual group member to isolate it after clearing selection. Orange handles indicate a lock.

Use Ctrl+E for settings, Ctrl+H to hide, Ctrl+L to lock, Ctrl+C/X/V for the editor clipboard and Ctrl+D to duplicate. Copies share the module data and appearance options with their source, with separate positions, scale and locks. The layout holds up to 64 placements including the primary widgets. Ctrl+R restores widget display defaults. Reset position is separate.

Ctrl+Z and Ctrl+Shift+Z navigate the current editor session history. Undo all returns to the first snapshot. Saved positions, groups and locks belong to the active profile. Use arrow keys and Enter in menus. Left returns from a submenu and Escape dismisses it.