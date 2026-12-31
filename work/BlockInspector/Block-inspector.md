# Slate Blocks · Experimental Pack Studio

Start Slate.exe in the Slate-Blocks directory. This build uses a separate BlockStudio profile under LocalAppData/SlateNative. It opens Pack Studio on Java 1.21.6. Give the Java process a moment to initialize. The cube button reopens the inspector after closing it.

Pick diamond ore, stone, oak planks, oak stairs, bricks, oak trapdoor, glass or red stained glass from the viewport menu. Stairs and planks share the oak planks texture. Paint on the left. Static square textures from 16 to 512 pixels in powers of two are supported. The experimental model set uses the vanilla geometry, not imported custom models or animated textures.

Drag to orbit. Shift-drag or right-drag to pan. Scroll to zoom. The arrow resets the camera. The stacked layers button adds a stone base for inspecting occlusion. The sun menu changes sky and block light. The rotation button spins the view.

## Scope

This machine's build depends on the JDK, Minecraft client and libraries referenced in blocks/runtime.txt. Keep those files in place. The test targets Windows x64 with NVIDIA WGL_NV_DX_interop and Direct3D 9Ex on the same GPU. No authentication token, game session, world or external game window is used.

The renderer uses the local Java 1.21.6 model JSON, BlockModel parser, FaceBakery, SpriteContents and native mip generation. A dedicated GPU atlas holds the selected texture and a reference stone tile. The game terrain and lightmap programs run in a hidden context. A small read-only block view supplies block states, uniform sky and block light samples and the normal Overworld directional factors to Minecraft's ambient occlusion code. It does not propagate light through a simulated world. The camera, scene arrangement, pass selection and atlas slot placement are Slate's. No synthetic fallback or screenshot streaming is used.

## Verification

The installed build ran a rotating view with 1,200 measured edits of the 16×16 diamond ore layer after warmup. The test uses synchronization after the draw to separate native drawing from GPU handoff. Frame intervals measure WPF submissions. The WPF render callback is a latency proxy, not a physical monitor measurement. Memory samples are process working sets in bytes, excluding dedicated GPU memory.

Fifteen validation frames were compared at 960×540 before the timed loop. The native framebuffer and D3D surface matched for every RGB pixel. This checks the display pipeline rather than parity with gameplay. A full game comparison remains unverified. Test-only readbacks are disabled during normal use.

Source builds use Build.ps1 with paths to the 1.21.6 client, Java 21 JDK, verified game libraries and Zig 0.14.1. The build derives the experimental editor from the adjacent Slate source. Set SLATE_BLOCK_TEST=yes only in a test process with a writable working directory to run the automated checks. This creates an isolated test profile and writes measurements and reference frames into that directory.
