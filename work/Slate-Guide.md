# Slate for Windows

## Start here

Extract the full ZIP and run **Slate.exe**. Keep the runtime folder and DLLs next to it. The launcher opens first. Choose **Editor** to switch the same window to the full editor workspace. Click the Slate logo or name to return Home. With both hidden, choose **File → Minecraft launcher**. Open documents, caret position and undo history stay in memory while you switch views. The window close button exits Slate.
 
Drag a divider to snap between sizes. The panel moves a little past each stop, then springs back into place. Double-click to restore the default. On Home, resize the game banner and Workspace panel. In Pack Studio, adjust the texture browser, canvas, inspector, color picker and layers. Widen Textures to reveal the folder list. Drag its divider to resize it. Narrowing the panel keeps your folder filter. Expand in a detached panel maximizes only that window. Editor panes use the same motion, including the split between two files. Turn off **Interface animations** in editor preferences for instant snapping and navigation. Windows still controls resizing the outer window.

## Panels and separate windows

Drag a panel heading into its own window, or right-click the heading and choose **Move to window**. Use **Remove panel** to hide it and give the space to the other panels. This keeps your work intact. Open **Panels** beside Settings in the title bar and choose **Show** followed by the panel name. Hidden panels come first. In a narrow window, look for the split rectangle icon. You can also right-click a blank area of the title bar.

You can move and resize several panels independently. The dock icon in a floating title bar or Alt+F4 returns that panel. Choose **Dock all panels** to bring everything back together. Switching workspaces docks their windows automatically. Window positions are temporary.

## Minecraft Java launcher

- **Home** lists 86 releases from 1.7.2 through 26.4.1. Click a version to filter by number. Fabric is offered from 1.14 onward and checked against loader support at launch. Older releases use Vanilla. Each version has separate worlds, mods, settings and packs under `%LOCALAPPDATA%\SlateNative\Minecraft\instances`. Vanilla and Fabric share the same version folder. Back up worlds before changing mods.
- **Accounts** opens when you click Guest or your profile name. Guest mode supports editing, packs and mod management. Full play requires Minecraft Java access.
  - **One-time setup for the launcher owner** — [Register Slate in Microsoft Entra](https://learn.microsoft.com/en-us/entra/identity-platform/quickstart-register-app) with support for personal Microsoft accounts. Under Authentication, add a mobile and desktop platform with the redirect URI `http://localhost:36471/`. Copy the Application (client) ID from Overview and [request Minecraft Java API approval](https://aka.ms/mce-reviewappid) for this ID. This build ships without an approved ID.
  - **Sign in** — Go to Guest → Microsoft sign-in. Paste Slate’s approved public application ID once, then choose Sign in with Microsoft. Complete sign-in in your default browser and return to Slate. Only enter credentials on Microsoft’s website. Never paste a client secret into Slate.
  - **Troubleshooting** — Look just above the application ID field. If no browser opens, check the ID and the Windows default browser. If the redirect fails, confirm the redirect URI and close any other Slate sign-in window. See [Microsoft’s desktop app guidance](https://learn.microsoft.com/en-us/entra/identity-platform/scenario-desktop-app-registration) and the [launcher library sign-in guide](https://minecraft-launcher-lib.readthedocs.io/en/latest/tutorial/microsoft_login.html).
- **Sign in with Microsoft** opens your browser. Repeat for additional profiles. Use **Switch** to choose one for play. Removing an account removes its local Windows-protected refresh token. Signing out of Slate does not sign you out of your browser.
- **Play** prepares the game and its required Java runtime. The first launch requires internet access and disk space for Minecraft. Select the folder shortcut to find the current instance and its logs.
- **Mods** searches [Modrinth](https://modrinth.com/mods) for client-compatible Fabric mods. Click a name to review its page. Installation lists required dependencies, verifies the downloaded files, then selects Fabric. Only install mods you trust. A checksum does not establish that a mod is safe. Review existing mods for conflicts. Manage enabled files in **Installed**. Restart Minecraft after changes.
- **Settings** is the gear beside Accounts. It controls memory, resolution and fullscreen. Leave RAM for Windows and other apps. These settings apply on the next launch.
- **Right Shift** opens the in-game menu only while the Minecraft window started by Slate has focus. Keep Slate open. Use windowed play, since exclusive fullscreen may obscure the panel. If Minecraft holds the pointer, pause it first. The overlay does not pause multiplayer. Press Escape or Right Shift to dismiss. Waypoints are named, manually entered coordinates with a world and dimension. Copy coordinates from the list. These are saved notes, with no in-world markers or teleportation.

## Pack Studio

Open **Pack Studio**, the brush tab to the right of Editor. You can use it as a guest. Select your Java release at the top left. Changing it also changes the version on Home. Pack Studio keeps separate autosaved, layered drafts for each version under `%LOCALAPPDATA%\SlateNative\Minecraft\packs`. It imports the old single draft into the first version you open and keeps the original file.

**Manage packs.** Choose **ZIP → Manage packs** to switch packs, create a blank pack, duplicate the current one or import a Java ZIP. Rename the active pack in the top bar. Use **ZIP → Import PNG** for a texture or **ZIP → Import ZIP** for a pack. ZIP import copies the archive into a separate draft, reads PNGs and animation metadata under `assets/minecraft/textures`, and carries other files into exports. Export regenerates pack.mcmeta for the selected release. Choose a matching version first. Archives can be up to 256 MB compressed, 512 MB expanded and 24,000 entries.

**Switch textures.** Open textures from the explorer and scroll the tab row with the mouse wheel. Cycle through tabs with Ctrl + Tab or Ctrl + Shift + Tab. Tabs remember zoom, pan and selection during a session. Close with ×. Use Texture history in the canvas menu to restore a previous autosave. Slate retains up to 20 prior saves per texture, with a 64 MB budget and at least the most recent snapshot.

**Color and drawing tools.** Open Adjust colors from the canvas menu to preview hue, saturation, brightness and contrast on the active layer or selection. Press D for Gradient. Pick an end color, click Set end, pick the start color and drag. The oval toggles radial mode. The circular arrow beside the pencil, brush and eraser wraps strokes across edges for seamless tiles.

**Animate a texture.** Open Animation timeline from the canvas menu. Start with a square texture or vertical strip of square frames. Add blank frames, duplicate, reorder or remove them. Select a thumbnail and adjust its duration with − and +. Each tick is 50 ms. Play previews the sequence. Apply writes a vertical strip with timing metadata, ready to paint on the canvas. Removing all but one frame makes the image static. The 3D view still shows the first frame.

**Preview in 3D.** Click the cube next to the canvas eye. You can browse and select textures while the world is visible. Click a textured surface to open it in the live split editor. While walking, use Shift + click. Drag to orbit, use the wheel to zoom, or click the curved arrow to spin. Pick an environment at the top left. The sun menu changes the time and weather. On narrow panels, look under the three dots for additional controls.

- **Walk** with W, A, S and D. Drag to look around. Click without dragging to swing the equipped item. Press Space to jump, R to reset or Esc to go back to painting. Turn off motion in Preferences to suppress bobbing and swing animations. In split view, click the world first so keyboard shortcuts control the camera.
- **Paint live** with the split-panel button. Drag the divider to resize. Changes follow the visible layers. The eye cycles between your draft, vanilla and a draggable comparison.
- **Inspect your kit** with E or the grid button. Click an inventory item to preview it. Choose PvP to see armor and the hotbar, then click the scene for a swing preview. Showcase puts several common blocks together.
- **Test in game** prepares a snapshot of saved edits for the chosen Java release. Sign in with Minecraft Java access. Slate launches a separate vanilla instance under `%LOCALAPPDATA%\SlateNative\Minecraft\preview`. Create a test world or open a previous one there. Check Resource Packs for Slate-Preview if it is missing. Close Minecraft before starting a fresh test.
- The built-in scenes are small, handcrafted approximations. Blocks use the chosen image on a cube, item silhouettes use a depth effect, and animation strips show a single frame. Exact models, shaders, animation and game lighting require Minecraft.

**Find a texture.** Search Vanilla for a name such as “diamond sword” or “netherrack”. The funnel filters by folder, including blocks, items, entities and GUI. Scroll continuously through the thumbnails. Click the expand icon beside Textures for a full-window explorer with filenames and folder counts. Hover over a file for dimensions and its exact path. Use + or − below the grid or Ctrl + mouse wheel to adjust thumbnail size. Click a file to open it for painting. Esc returns to the canvas. The library reads the selected version’s installed client archive in Slate or .minecraft. If absent, Slate downloads the official release archive, verifies it and caches the texture PNGs and animation metadata locally. The first load requires internet unless the version is installed. Slate does not launch the game to load textures.

**Paint.** Selecting a thumbnail opens it for editing. Use + in Layers for a transparent layer over the original. Hold the eye above the canvas to compare with vanilla. The layer eye toggles visibility. The layer menu provides rename, reorder and merge. Choose Normal, Multiply, Screen, Overlay, Darken, Lighten, Add or Difference above the opacity slider. Blend modes are saved with each layer. Older drafts open in Normal mode. Use the canvas menu to flip, rotate square images, double or halve resolution with nearest-neighbor sampling, clear a layer, change the texture path or restore vanilla. Animated textures are shown as a full image strip.

**Choose colors.** Click the left or right color chip to edit it. The left mouse button paints with the primary color and the right button uses the secondary. Press X to swap them or E to erase. Alt-click samples into the corresponding chip. Drag in the color field, hue and transparency strips, or enter #RRGGBB or #AARRGGBB. The fan icon switches between recent colors and frequently used colors from the current image. Pencil writes exact pixels. Brush blends with the selected layer.

| Shortcut | Action |
| --- | --- |
| P / B / E | Pencil, round brush, eraser |
| F / Shift + fill | Fill a connected area or replace a color across the layer |
| I / Alt + click | Sample the composite color |
| L / R / O | Line, rectangle, ellipse |
| S / Esc | Select a region or deselect |
| Ctrl + C / X / V | Copy or cut selected layer pixels, paste into a new layer within Pack Studio |
| V / H | Move the current layer or pan |
| Wheel / Space + drag / Ctrl + 0 | Zoom at the pointer, pan, fit to window |
| [ / ] | Decrease or increase tool size |
| G / M | Toggle grid or mirror strokes |
| Ctrl + Z / Y | Undo or redo on the current texture |
| Ctrl + S / E | Save draft or export ZIP |

**New and imported art.** New creates a blank texture. Click the size to cycle from 16 to 512 px. Use a matching path from the selected release, without .png. **ZIP → Import PNG** adds a same-sized PNG as a layer or offers to replace the canvas. Imports support non-square PNGs up to 1,048,576 pixels and 4,096 px per side.

**Export.** My pack lists your edits. Right-click a thumbnail there to remove it. **ZIP → Export ZIP** flattens visible layers for the edited textures only, with version-specific metadata. Install writes the ZIP into the selected Slate instance. Enable the pack in Minecraft’s Resource Packs screen. The local draft retains the separate layers. The canvas menu also exports individual PNGs.

This independent launcher is not an official Minecraft product. It is not approved by or associated with Mojang or Microsoft. No game installation or account credentials are bundled.

## Choose a platform

Choose **File → New project** and select Minecraft Java or Minecraft Bedrock. Slate starts with a Java project. Click the project card to switch between saved projects.

**Tools → Project tools** switches between editions without changing existing files. Slate imports existing Minecraft projects into minecraft-workspace.json and leaves the earlier workspace intact.

| Platform | Starter | F5 | Ctrl+B |
| --- | --- | --- | --- |
| Minecraft Java | Fabric client mod for 1.21.1 | Check metadata and JSON | Export Gradle source ZIP |
| Minecraft Bedrock | Behavior pack with JavaScript and a function | Check manifest, IDs and JSON | Export .mcpack |

**Minecraft Java** starts in Client.java. The Project panel opens the mod metadata or Gradle settings and creates new classes. Extract the exported ZIP and use JDK 21 with Gradle 8.14 for the starter. Run `gradle runClient` to test or `gradle build` to compile the JAR into `build/libs`. Only run builds from trusted projects. See the [Fabric build guide](https://docs.fabricmc.net/develop/getting-started/building-a-mod).

**Minecraft Bedrock** starts in scripts/main.js. Use the Project panel to open manifest.json, add a JavaScript file or create a function. Import additional scripts from main.js. Open the exported .mcpack in Minecraft for Windows and activate the behavior pack for a test world. See [Bedrock scripting](https://learn.microsoft.com/en-us/minecraft/creator/documents/scripting/introduction?view=minecraft-bedrock-stable).

Both Minecraft modes have a project guide on **Ctrl+L**. **Ctrl+Enter** opens the main source file. Project checks cover JSON and common manifest or entrypoint problems. Compile Java and test gameplay in the appropriate game tools. Slate imports and exports supported text files only. Keep original assets, wrapper binaries and other non-text files in your own project folder.

## Customize Slate

Open **View → Customize appearance** or press **Ctrl+Alt+T**. The editor changes the current theme. Switch between Dark and Indigo with the moon button before opening it to give each a different look.

- Search for a setting with **Ctrl+F**, or browse sections on the left. Select a row, pick a color or paste a hex value such as `#71E7C9`. The lower slider controls opacity. Eight-digit values use `#AARRGGBB` with alpha first.
- Use **Presets** to try Tide, Ember, Iris or Daybreak. The Appearance window follows your theme as you edit it. Press and hold **Hold to preview** to see the workspace behind it. Press **Esc** to discard unsaved edits if a color makes the controls hard to read.
- **Workspace** controls common colors. A label such as “Follows accent” means that setting inherits another color until you override it. Use the reset icon next to a setting to restore inheritance. **Syntax** also offers bold and italic styles.
- **Logo & title** links the Slate logo to your accent. Change **Logo color** to give it a separate color or adjust individual folds. Reset a color to restore the link. The running Windows icon follows the logo and uses the title bar color for its background by default. **Save .ico** exports a copy for a Windows shortcut.
- Turn off **Show Slate logo** or **Show app name** independently. Turning both off moves File and the other menus to the start of the title bar. These two choices apply across themes and stay on this computer.
- Use **File icons** and **File names** to style types separately. Right-click a file or folder in Explorer and choose **Customize colors** for just that path. Its icon and Explorer name stay local to that project and theme. Reset both in **This item** to go back to the shared colors.
- **Size & shape** adjusts borders, corners, spacing, tab dimensions, Explorer density and editor and console text sizes. Choose the editor font family under **Preferences**.
- **Ctrl+Z** and **Ctrl+Y** undo and redo preview changes. **Apply** or **Ctrl+Enter** keeps the theme. **Cancel** or **Esc** discards the preview.
- Export and import the current theme as JSON. Theme files include colors, syntax styles and sizing. Project paths and item overrides stay private. Reset theme also preserves item overrides.

## Resize the workspace

Drag the gap beside the Explorer, Project or Source Control panel, or drag the gap above Output. The editor fills the remaining space. Slate remembers each size and adjusts the layout for smaller windows. Double-click a divider to restore its default.

## Everyday convenience

- **Split editor** with Ctrl+\ or drag a tab or Explorer file onto the editor. Right-click a file and choose **Open to the side** for the same action. Click a pane to edit it. Drag the center divider or double-click to balance the two panes. Use the small × in the path bar to return to one editor. Slate temporarily hides Project on narrower layouts.
- **Move files** by dragging a file or folder onto its destination folder or the project root. This changes Slate’s workspace copy. Drag tabs onto one another to reorder them. Pinned tabs stay first.
- **Alt+click** to add or remove extra carets. Type, paste, press Enter or Tab, or use Backspace or Delete at all carets. Esc, arrow navigation or an ordinary click returns to a single caret. Each multi-caret edit is one undo step.
- **Ctrl+Shift+T** reopens the most recently closed tab in this project during the current session. **Ctrl+Shift+O** opens recent projects.
- **F11** toggles Zen mode. Esc exits it. **Ctrl+Alt+L** opens workspace layouts. Save pane sizes, side panel visibility and the split ratio under a name. The preset applies to the current files.
- **Ctrl+Alt+K** or **Preferences → Shortcuts** lets you change common shortcuts. Click a binding, then press the new combination. **Reset all** restores defaults.
- Click a folder in the editor breadcrumb to browse its files. **Ctrl+K** now prioritizes frequently and recently used files and commands.

## Editor shortcuts

| Shortcut | Action |
| --- | --- |
| Ctrl+K or Ctrl+Shift+P | Find a command or open a file |
| Ctrl+L | Open the project guide |
| Ctrl+Space | Suggest functions, local symbols and import paths |
| Ctrl+F | Filter project files by path or contents |
| Ctrl+Shift+F | Show matching lines across the project and jump to a result |
| Ctrl+H | Find or replace in the active file. The buttons toggle case, whole words and regular expressions |
| F3 or Shift+F3 | Select the next or previous match |
| Ctrl+G or F12 | Go to a line or jump to a definition |
| Ctrl+/ | Toggle line comments |
| Ctrl+Tab or Ctrl+Shift+Tab | Move between tabs |
| Ctrl+W | Close the active tab |
| Ctrl+S | Save a revision |
| Ctrl+Shift+G | Open Source Control |
| F5 or Ctrl+Enter | Check the project or open the main source |
| Ctrl+B | Export Java sources or package a Bedrock add-on |

Use **Preferences** to switch themes, choose a font, enable word wrap, or turn off automatic suggestions. Scroll with the wheel or a precision touchpad. Hold Shift to move across wide lines. Scrolling follows the Windows wheel setting and supports reduced motion. Right-click a tab to pin it. Select code and use **Snippets → Save selection** in the library to reuse it later.

## Git and source control

Slate uses Git for Windows. Open **View → Source control** or press **Ctrl+Shift+G**. The history icon still opens Slate’s saved revisions.

1. Choose **Open repository** for a trusted local working tree, **Create repository** to link the current project to an empty folder, or **Clone from URL** to clone an HTTPS repository into an empty folder. Git can run configured hooks and filters.
2. Select a change in the right dock to open its diff. Press **Esc** to return to the editor. Tick a file to stage it or clear its tick to unstage it. **Save & stage** writes an editor copy to the repository. The top checkbox stages eligible files together. Confirm deletions separately. Renames appear as a deletion and an addition.
3. Choose **Stage** for a change already on disk. **Unstage** leaves the working file intact. To bring an external edit into Slate, choose **Use disk**. Slate blocks saving over simultaneous disk changes. If both copies changed, review the diff before replacing the editor copy.
4. Review the checked files, enter a summary and optional description, then press **Commit** or **Ctrl+Enter**. Use **Amend last commit** only when you intend to replace the previous commit. Slate asks before amending. This commits everything in the index, including changes staged elsewhere. Slate uses your Git author settings or asks for a name and email for this commit. **History** shows up to 40 recent commits with diffs.
5. Use the branch dropdown to create or switch local branches when the project is clean. **Disconnect** preserves your files and local history. **Refresh** after working in another Git client.

Use **Connect** to add an HTTPS origin to a local repository. The **…** menu offers fetch, fast-forward pull and push for the current branch on origin. Push asks for confirmation. Authentication uses your local Git setup. Keep credentials out of URLs. Resolve merge conflicts or divergent histories in your preferred Git client, then refresh Slate.

Autosave and Ctrl+S keep Slate’s workspace copy. They do not stage, commit or push. The editor imports supported UTF-8 text, including Java, Gradle, JavaScript, TypeScript, MCFunction, JSON and project configuration files, up to 1,000 files and 8 MB. Other formats can appear in Git status.

The Explorer filter groups scripts, data files and documentation. Both themes use teal folders and matching file type colors in the Explorer and tabs. Git letters distinguish added (A), modified (M), deleted (D) and untracked (U) files. Green and coral counts show added and removed lines where available.

