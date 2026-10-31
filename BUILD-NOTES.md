# Prototype 0.1.0 build record

Built October 31, 2026 using Unity 2021.3.38f1 and BasSDK commit `6399bc9ab04a31b29faebef41aa88a611d40273c`.

Verified in the SDK editor:

- Generator compiled successfully against the installed SDK.
- One Level component and one player spawner.
- Three enemy spawn positions connected to the wave book.
- Complete navigation path between the two end platforms (153 navmesh vertices).
- No missing scripts or materials, and no cameras left in the saved scene.
- Overview and player-height preview images inspected.
- Official SDK Windows bundle build completed successfully.
- Package catalog references resolve to the shipped scene bundle and native game bundles; no machine-specific asset paths in the runtime bundle locations.
- Both PowerShell tools passed syntax checks; source synchronization ran successfully.
- Final ZIP layout checked, including the manifest directly inside ThePitPrototype.

Package content is approximately 7.2 MB before ZIP compression. Source snapshot and artwork are tracked separately from build output.

Not yet verified: actual game loading, item/wave UI behavior in game, enemy combat, player/NPC falls, VR performance and comfort. Game-folder write access was not granted, so installation is manual using TESTING.md.

Unity remains open with the generated scene. The normal SDK builder modifies Addressables settings and schemas inside the SDK checkout; these were not committed to Warpfrog's repository. Two pre-existing SDK modifications (a prototype FBX metadata file and Polybrush settings) were left intact.
