# Native preview in Pack Studio

Open the Pack Studio shortcut in outputs, or choose Java 1.21.6 in Slate and open Pack Studio. The shortcut respects the saved target version and uses the same draft store as the launcher. Selecting a version can change the launcher's saved version. This build depends on the local JDK, client and libraries listed in blocks/runtime.txt. Keep them in place. It targets Windows x64 with WGL_NV_DX_interop and Direct3D 9Ex on the same adapter.

The renderer runs in a hidden Java process. It initializes rendering and resource classes without a game session. Play, account and entitlement checks are unchanged. The editor never launches a gameplay world. No client JAR, game libraries or credentials are bundled with the build.

## Phase 5 controls and limits

In Lighting and biome, choose Block scene for native local propagation under open sky or in sealed, torch and glowstone rooms. The room is a lighting fixture. Its walls are not drawn. Manual samples remain available. Use the gear for breaking stages, player poses, equipment and playback options on supported assets. Import a cape at entity/cape to use it instead of wings.

Java 1.21.1 has a separate inventory adapter only. Java 1.21.6 has the widest coverage. Its right-hand apple, potion, bow, crossbow and blocking shield use recorded native hand matrices from the matching client at 120 samples per second. These are replayed poses, not a live player simulation. Keep the five .poses files beside the base runtime.txt. Java 1.21.7 and 1.21.8 do not borrow these poses. Other targets without a backend stay in 2D.

Equipment combinations are limited to the provided diamond set, sword, torch, wings and cape. Action timing, mining stages and gait inputs are preview sequences. Glint, tinted potions and crossbow charge still differ from gameplay. No claim of parity for equipment, mobs, every pack layout or full worlds. See Validation/Phase5 for measured differences.

## Using the preview

- Select a texture. The model selector appears when the asset has multiple associations. Use Jump to model or the page controls for large sets. Select an item association to see the inventory and hand options on a block.
- Drag to orbit, Shift-drag or right-drag to pan, and scroll to zoom. First-person projection is fixed. The footer arrow resets the view.
- Use the gear for neighbours, the stone base, smooth lighting, item display contexts, swing, glint, entity poses or equipment where available. For skins, turn on Isolate selected faces and select pixels on the canvas. This shows faces with overlapping UV bounds.
- The sun menu controls light samples, brightness, mipmap level, five biome samples and neutral backgrounds. The four presets set sky and block light levels. They do not run a weather or sun cycle.
- Drag the divider to resize. The panel icon switches between browsing and painting. At 1200 pixels of workspace width the browser can stay visible beside both panes. Use Panels to detach the preview, or the cube icon to reopen it.
- Imported non-default texture namespaces use ns/<namespace>/<path> in the editor. ZIP export restores assets/<namespace>/textures/<path>.png. Companion sprites are loaded from saved draft layers on demand. Switching textures flushes changes. Switching packs rebuilds the resource index.
- Invalid assets display a message in the viewport. Choose a different texture to keep working. A failed running worker gets one automatic restart per Studio instance. Close and reopen the panel to retry manually.

## Inspection scope

The worker uses the local game registry, BlockModel parser, FaceBakery, native smooth-light calculation, ItemModelGenerator, item display transforms, ItemInHandRenderer swing, LayerDefinitions, ModelPart, selected native animation states, SpriteContents, animation tickers, mip generation, lightmap and game shaders. A local index resolves model parents and blockstates. A bounded block view provides lighting samples and neighbours. A 1024 atlas handles ordinary sprites, with a 2048 atlas for large ones. The render target is 960 × 540. WPF receives a GPU surface. Readback is restricted to explicit validation runs.

This is an inspection scene. There is no claim of full game parity.

- Java 1.21.6, 1.21.7 and 1.21.8 use separate adapters and client hash checks. Other releases retain texture editing and export. No substitute rendering is used. Initial Java startup takes several seconds.
- Named variants and cardinal multipart combinations are selectable. Weighted alternatives use the native selector at (0, 201, 0) for the first matching group. Arbitrary multipart predicates, world-derived updates and block entities are incomplete. The neighbour option repeats the same state to the left and right. The base is stone. Water and lava use native source geometry with a fixed water tint. Flowing slopes, neighbouring fluid interactions, and underwater surfaces are unverified. A flow sprite can be loaded without being visible on a still source. Unregistered custom blocks have no native registry state and use stone for occlusion and render type.
- The adapter enumerates simple model, condition, select and range branches. Alternate item stages can reference other sprites. They do not evaluate live game predicates. Composite and special renderers, exact item tints, glint phase and scale, left-handed player preferences, player arms, mining, blocking and continuous item use are incomplete. Third person uses the held-item transformation alone. First person uses a fixed 70-degree 16:9 camera.
- Player skins, selected mob layers, armour, capes and wings are matched by texture name. Automatic matching and pose support vary by model. Some layers use their resting pose. Equipment previews use a player or diamond reference layer. Extra effects, nonstandard skins, dye, damage, trim combinations and many specialised mob renderers are unverified or absent.
- The lightmap runs on inspection inputs. Directional shade values follow the overworld face contract. There is no light propagation, live biome blending, dimension fog, weather, shader pack integration or full graphics menu. Texture frames must fit the atlas and be 16–1024 pixels per side. Mipmaps are generated through level four. Editing animated textures can restart their cycle. Newly imported model definitions are indexed on pack open.
- Preview shutdown saves camera and light preferences. Model picks last for the studio session. The divider width is saved with launcher preferences. The editor drives a single outstanding frame at a time and stops frame requests while hidden. It preserves the last surface while idle.

## Specialised inspection

Select entity/chest/normal, entity/bed/red, entity/banner_base, entity/shield_base, block/water_still or block/lava_still. The gear menu exposes lid positions and animation for chests. Bow stages read use-duration thresholds from the item definition. Speed and pause use the same preview clock as native sprite ticking. A stationary chest can still request frames. Banner patterns, shield decorations, seasonal combinations and block-entity world state are outside these base-layer inspections.

## Rebuilding and testing

Run work/NativeRenderer/Build.ps1 with Jdk, Libraries, ClientJar and Zig pointing to Java 21, the game dependency directory, an official local 1.21.6 client and Zig 0.14.1. This makes a new output folder. Run BuildVersions.ps1 with App pointing to that app folder and Metadata pointing to the folder containing the official version-named client mappings (.txt) and 1.21.7 and 1.21.8 JARs. Keep those client paths stable. The design.ps1 host build reuses locally provisioned binaries.

Set SLATE_BLOCK_TEST=yes for a test process only. Start Slate.exe in an empty writable directory. The harness uses an isolated draft profile and writes test frames and timing logs. SLATE_TEST_SUBJECT accepts block, player or item. SLATE_TEST_VERSION accepts one installed backend. SLATE_TEST_RECOVERY=yes interrupts the Java test worker once. SLATE_TEST_LONG=yes collects 7200 intervals. Never set these variables for normal editing. See Validation for test evidence. Measured intervals are submission intervals. The next WPF rendering callback is a latency proxy. Neither it nor the surface comparison measures monitor latency or accuracy against a running Minecraft client.


