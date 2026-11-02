# The Pit

A Blade & Sorcery PCVR sandbox arena inspired by The Pit from the original Mortal Kombat.

## Development setup

- Unity Editor 2021.3.38f1, matching the BasSDK project.
- Official BasSDK checkout: https://dev.azure.com/Warpfrog/BasSDK/_git/BasSDK
- Blender 5.2.3.
- Git with Git LFS enabled.

This repository contains our source and artwork. BasSDK remains a separate Unity project. Planned deployment destination: `Assets/Personal/ThePit` inside that project. Preserve Unity `.meta` files alongside any Unity assets created here.

## Folders

- `Source/Unity/`: Unity-ready assets, scripts and their metadata.
- `Source/Catalogs/`: mod catalog definitions.
- `Art/`: editable Blender files and source textures.
- `Tools/`: asset generation and build automation.
- `Previews/`: selected visual review images.
- `Builds/`: generated mod packages (ignored).
- `work/`: disposable intermediate files (ignored).

Copy `Tools/local.settings.example.json` to `Tools/local.settings.json` and set local installation paths. The local file is ignored by Git.

Prototype 0.12.0 removes remaining floor-band and threshold overlaps, adds guards between gallery thresholds and the walls, joins each column and arch into one closed mesh, and seals the ramp retaining-wall feet. The current layout replaces the mountain stair cores with guarded open wells, wall-bearing stone flights and corbelled landings. A steeper approach leads under an arched support into the lowered dungeon. Buttress corner overlaps and inward cliff folds are corrected, upper portals are sealed, the planet is directly overhead, and local mist thickens down the valleys. The bridge remains 28 × 3 m, 14 m above the pit floor; the dungeon floor is 16.5 m below the bridge. See LOWER-LEVEL.md and TESTING.md for the current layout and headset checks.

## Build and test

With the SDK open, run `Tools/Build-Prototype.ps1 -PrepareOnly`, then in Unity use **Assets > Refresh** and **The Pit > Build Prototype**. With Unity closed, run `Tools/Build-Prototype.ps1` for a background build. Unity licensing must be available to the launching process.

The generator writes the scene and assets to the SDK Assets/Personal/ThePit/Generated directory and packages the mod using the official SDK builder. PitPrototypeBuilder.cs builds the established arena; its partial extension PitLowerExpansion.cs adds the procedural lower architecture and terrain. Validation checks separate upper/lower wave links, each stair flight, all spawn paths, lower routes and physical standing clearance. Lower corridor paths must remain below the bridge rather than detour upstairs. Fog rendering and dynamic blade-collision regressions remain enabled. Generated snapshots preserve Unity asset GUIDs; edit the generators rather than those snapshots. Runtime compilation uses installed game assemblies, which are not redistributed.

Build output is `Builds/ThePitPrototype`. Close the game and run `Tools/Install-Prototype.ps1` to copy it into the configured game's Mods folder. See `TESTING.md` for manual installation and headset checks. A successful SDK build does not establish in-game compatibility or VR performance; these remain playtest checks.

## Version control

Large artwork is tracked with Git LFS through `.gitattributes`. Keep generated exports, caches, local configuration and game files out of commits. Commit Unity metadata together with its corresponding assets. Record the exact SDK revision in the local settings before the first build.

Codex commits use an explicit author identity for each commit; the repository owner's Git identity should remain unchanged. No pushes are performed without an instruction to publish.
