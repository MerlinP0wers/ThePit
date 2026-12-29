# The Pit

A moonlit Blade & Sorcery sandbox map inspired by Mortal Kombat's Pit, with a narrow bridge, working spike hazards and a lower fighting chamber.

## Compatibility and dependencies

- Windows PCVR, intended for Blade & Sorcery 1.3.x–1.4.x.
- Playtested on 1.3.2. Compatibility with 1.4.0 still needs verification.
- Uses the base game's assets. No additional mods are required.

Current release is 0.20.0.

## Install

Close the game. Extract the release ZIP into:

`<Blade & Sorcery>/BladeAndSorcery_Data/StreamingAssets/Mods/`

The result should be `Mods/ThePit/manifest.json`, with the other mod files alongside it. When upgrading, remove the previous `ThePit` or `ThePitPrototype` folder first so there is only one copy.

Start the game and select **The Pit** on the Sandbox map.

## Working on the map

Use Unity **2021.3.38f1** and a separate [BasSDK checkout](https://dev.azure.com/Warpfrog/BasSDK/_git/BasSDK). Git LFS is used for large assets. Regenerating the native torch and spike-panel meshes also needs Python with UnityPy **1.25.4**.

Copy `Tools/local.settings.example.json` to `Tools/local.settings.json` and enter your game, SDK and Unity paths. Run these from the repository root:

```powershell
$gamePath = (Get-Content Tools/local.settings.json -Raw | ConvertFrom-Json).gamePath
python Tools/Extract-NativeProps.py $gamePath work/native-props.json
.\Tools\Build-Prototype.ps1 -PrepareOnly
```

Open BasSDK in Unity, use **Assets > Refresh**, then **The Pit > Build Map**. The build goes to `Builds/ThePit`. Run `Tools/Package-Release.ps1` to create the release ZIP.

Edit the generators in `Source/Unity/Editor` and the game code in `Source/Runtime`. `Source/Unity/Generated` contains generated snapshots. Keep Unity `.meta` files with their assets. Local settings, `work` and `Builds` are ignored by Git.

The internal level ID is still `ThePitPrototype` for continuity. The F8 command `loadlevel ThePitPrototype` loads the map.
