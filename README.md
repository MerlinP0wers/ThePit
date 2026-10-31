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

No scene generator, deployment command or mod build exists yet. The next milestone is a basic bridge and pit that loads in the game, followed by combat, falls and lighting checks before detailed artwork.

## Version control

Large artwork is tracked with Git LFS through `.gitattributes`. Keep generated exports, caches, local configuration and game files out of commits. Commit Unity metadata together with its corresponding assets. Record the exact SDK revision in the local settings before the first build.

Codex commits use an explicit author identity for each commit; the repository owner's Git identity should remain unchanged. No pushes are performed without an instruction to publish.
