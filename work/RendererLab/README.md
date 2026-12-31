# Slate rendering lab · Windows x64

**Experimental.** This directory is excluded from Slate's normal build. The test injects a D3DImage into a temporary copy of the real Pack Studio preview panel. It exercises game code and GPU transport using a validation pattern. It cannot establish scene accuracy or determine gameplay frame rate. The installed Slate application is unchanged.

## Audit

The previous path calls ScreenshotRecorder (intermediary method_1663) at most 20 times per second in PreviewBridge/Bridge.java. It reads native pixels, swizzles every pixel on the CPU and writes an entire mapped frame. SceneGame.cs polls on a 33 ms UI timer, copies the full frame again and calls WritePixels. The editor waits for its 490 ms save and then another 650 ms queue interval before rebuilding a ZIP. Bridge.java calls method_1521, a full resource reload. The attached world's save path, player game mode and teleport commands control the view. Faster timers cannot solve these design constraints.

## Decision record

| Approach | Evidence and tradeoffs | Decision |
|---|---|---|
| Hidden JVM and off-screen game target | A hidden GLFW context successfully initialized Minecraft 1.21.6 RenderSystem and a depth-enabled TextureTarget. No visible Java window or world was needed for the lab. A context alone supplies no biome, entities, world lightmaps or camera. | Keep the dedicated render thread and separate JVM. |
| Direct GPU sharing | WGL_NV_DX_interop bridges an OpenGL renderbuffer to a shared D3D9Ex surface. A second GPU blit copies it into a WPF-owned D3DImage under Lock. Windows x64 only. Requires compatible OpenGL and D3D adapters and driver support. Same-adapter RTX 5060 tested. Device loss, hybrid GPUs, other drivers and HDR untested. | Verified transport candidate. No CPU frame fallback. Require capability checks, recovery, and bounded fences for production. |
| Managed Fabric client | Strongest candidate for complete world rendering because the client can own the resource manager, tied world and render state. High startup and memory cost. Requires an entitled session, version-specific lifecycle hooks, a managed scene and no foreground input. Existing snapshot mod does not meet those constraints. | Unverified. Do not connect the old mod to this transport or release until the client test passes. |
| Direct native renderer invocation | FaceBakery, NativeImage, SpriteContents, MipmapGenerator, TextureTarget and GpuTexture worked independently. Direct calls avoid booting gameplay for these operations. WorldRenderer, held items and entities depend on additional runtime state. Maintaining version-specific adapters is a substantial cost. | Use native sprite updates for compatible edits. Actual lighting, camera and scene rendering remain open. |

References include [Khronos WGL sharing](https://registry.khronos.org/OpenGL/extensions/NV/WGL_NV_DX_interop.txt), [WPF Direct3D interoperability](https://learn.microsoft.com/en-us/dotnet/desktop/wpf/advanced/performance-considerations-for-direct3d9-and-wpf-interoperability) and [Fabric world renderer mappings](https://maven.fabricmc.net/docs/yarn-1.21.6+build.1/net/minecraft/client/render/WorldRenderer.html).

## Measured results

Windows, NVIDIA GeForce RTX 5060, driver 32.0.16.1088, JDK 21, Minecraft Java 1.21.6. Each trial has 400 measured samples after warm-up. Results are individual runs, without a performance guarantee.

| Experiment | Median | p95 |
|---|---:|---:|
| Native mip generation and five GL subregion writes, with GPU completion | 0.0211 ms | 0.0366 ms |
| SpriteContents creation, pixel edit, native mips and uploadFirstFrame to five levels of a 1024² test atlas, with GPU completion | 0.0228 ms | 0.0664 ms |
| GL pattern through shared D3D to isolated WPF, before adding game classes | 0.452 ms | 0.822 ms |
| Integrated sprite edit through game target to standalone WPF | 0.595 ms | 1.031 ms |
| Integrated sprite edit through game target to Pack Studio test build | 0.497 ms | 0.956 ms |

The final trial's p99 was 1.717 ms. It passed 250 test assertions in the launcher harness including editor and viewport visibility. See checks.txt and gpu.txt. The Java and WPF processes synchronize each sample over a pipe passing a sequence number, never pixels. Timing includes the request, test draw, new 16² sprite with a varying pixel, five native mip levels, a one-pixel atlas-to-target blit, the full target handoff, the consumer GPU fence and WPF Unlock. The pattern is deliberately simple and has no lighting. The test does not measure editor brush input, frame presentation, or a fully loaded world. A single shared buffer and synchronous fence are for this experiment only. Production needs a small reusable pool, independent clocks, suspension on hide, and nonblocking latest-ready-frame selection.

For each integrated run, ten full 960 × 540 consumer surfaces were read **only outside timing** and checked against expected colors, row order and the changing pixel. Zero mismatches across 5,184,000 pixel comparisons per run. Four warm-up frames and six measured frames were checked. Native FaceBakery produced six faces with 24 UVs within the assigned sprite. The sprite is a test entry, not a live stitched world atlas. Animated frames, transparent foliage, weighted models, AO, glint, shader packs and in-game comparison are untested.

## Reproduce

Run Run.ps1 from PowerShell with -ClientJar pointing to the official 1.21.6 client file, -Jdk pointing to a JDK 21 root, -Zig pointing to zig.exe (0.14.1 tested), and -Python pointing to a Python interpreter with requests. The optional -Editor runs the temporary Slate build with public launcher integration tests. The script uses a new temporary folder, verifies the client hash, and downloads libraries from the official release manifest. No client, game assets, session or dependencies are bundled. The tests do not start a game. The initial raw GL trial preceded the final combined code and is recorded for comparison.

## Release gate

No signed-in client was available. Test a managed client with the same pack and settings against independently captured game frames before enabling anything. An acceptable scene must use native models and world lighting, no manual save creation, and a camera independent of the player. Verify atlas changes in the active game, animation replacements, structural reloads, cold start, resize, GPU reset and sustained 60 Hz presentation. If driver interop is unavailable, keep the feature disabled pending another verified native backend. The study does not authorize synthetic or screenshot fallback.
