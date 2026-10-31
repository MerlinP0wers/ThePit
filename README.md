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

Prototype 0.1.0 includes a 20m bridge, 4.4m fighting surface, 14m pit, three columns, starting-platform item and wave books, three enemy spawn points, moonlight and lethal fall zones. Spikes are visual placeholders; physical impalement, guardian sculptures, detailed masonry, clouds and final lighting are future work.

## Build and test

With the SDK open, run `Tools/Build-Prototype.ps1 -PrepareOnly`, then in Unity use **Assets > Refresh** and **The Pit > Build Prototype**. With Unity closed, run `Tools/Build-Prototype.ps1` for a background build. Unity licensing must be available to the launching process.

The generator writes the scene and assets to the SDK's `Assets/Personal/ThePit/Generated` directory and packages the mod using the official SDK builder. It validates missing scripts/materials and an end-to-end AI path before packaging. A generated snapshot lives in `Source/Unity/Generated`; edit the generator rather than manually editing that snapshot. No custom runtime DLL is required.

Build output is `Builds/ThePitPrototype`. Close the game and run `Tools/Install-Prototype.ps1` to copy it into the configured game's Mods folder. See `TESTING.md` for manual installation and headset checks. A successful SDK build does not establish in-game compatibility or VR performance; these remain playtest checks.

## Version control

Large artwork is tracked with Git LFS through `.gitattributes`. Keep generated exports, caches, local configuration and game files out of commits. Commit Unity metadata together with its corresponding assets. Record the exact SDK revision in the local settings before the first build.

Codex commits use an explicit author identity for each commit; the repository owner's Git identity should remain unchanged. No pushes are performed without an instruction to publish.
