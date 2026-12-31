# Development roadmap

[Overview](README.md) · [CurseForge review](docs/CURSEFORGE.md) · [Build guide](docs/BUILD.md)

Milestones are ordered by priority. Future items are proposals without promised release dates.

## Available in development

- [x] Windows launcher with guest mode, Microsoft sign-in, account selection, version selection and launch settings.
- [x] Modrinth discovery across five content types with grid and list views, filters and pagination.
- [x] Fabric install review and per-instance enable or disable controls.
- [x] Pack Studio painting, layers, revisions, animation tools and ZIP export.
- [x] Project editing, Git integration and detachable panels.
- [x] Optional version-specific native preview and GPU sharing.
- [x] CurseForge provider selector, website search and offline request tests.

## Next · Validate CurseForge discovery

- [ ] Obtain authorization and confirm the deployment model for the API key.
- [ ] Verify each class ID and search filter against live responses. Test empty searches, missing images, rate limits and rejected credentials.
- [ ] Confirm attribution, provider labels, accessible navigation and creator project links across all five sections.
- [ ] Cache class metadata, add rate-limit backoff and test switching providers during slow requests.

**Ready when** a reviewer can reproduce a search on every tab, distinguish the source, reach the correct project and recover from an unavailable API without losing the query.

## Then · Make installations easier to manage

- [ ] Show update availability and dependency conflicts before changes.
- [ ] Add an explicit world picker and backup step for data packs.
- [ ] Preview modpack contents and required game components before importing into a new instance.
- [ ] Improve version switching with clear warnings when an installed file has no compatible release.

**Ready when** installation, cancellation and rollback tests leave existing worlds and unrelated instances intact.

## Rendering and release quality

- [ ] Investigate enchantment glint, potion tint and held-item alignment with matched gameplay references.
- [ ] Extend version-specific adapters beyond the current limited 1.21.1 inventory and 1.21.6–1.21.8 preview coverage.
- [ ] Add longer editing tests across GPU vendors and document recovery after renderer failure.
- [ ] Test packaging on clean Windows machines and publish versioned builds with checksums and release notes.

The development machine recorded 59.93 FPS over 7,200 painting intervals. That measures submission timing on one system. The [timing log](docs/validation/block-results.txt) and [foreground comparisons](docs/validation/measurements.csv) measure different properties. The comparisons exclude background and selected HUD regions and cannot detect every missing silhouette.
