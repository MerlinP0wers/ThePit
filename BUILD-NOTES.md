# Prototype 0.7.0 build record

Built November 1, 2026 with Unity 2021.3.38f1 and BasSDK revision 6399bc9ab04a31b29faebef41aa88a611d40273c.

## Root cause and correction

The 0.6 playtest still had NPC/player pass-through. Its preserved work/v0.6-player.log reports active initialized hazard handlers but no HAZARD_CONTACT records. Inspection of ProjectSettings/DynamicsManager.asset shows the PhysicObject layer excludes all relevant character layers. The generator incorrectly used that layer for blade colliders. Shape raycasts had passed while bypassing object-to-object collision filtering.

All 2,241 hazard mesh colliders now use Default. No global collision matrix changes were made. The runtime module logs actual in-game layer-pair settings per hazard group. Existing native piercing/cutting setup, 28m bridge, equal spans, half walls, katana geometry and fallback zone are retained.

## Dynamic regression

Source/Unity/Editor/PitHazardCollisionRegression.cs simulates the actual katana collision mesh against moving sphere proxies. Old PhysicObject versus Ragdoll produces zero velocity change. Default versus each of Ragdoll, Avatar, NPC and PlayerLocomotion produces a collision response (approximately 1.94m/s velocity change from the initial 2m/s fall). The test checks the old failure and four corrected cases, rather than relying on raycasts.

The editor scene must contain no pre-existing dynamic bodies. All map bodies are kinematic. The test uses temporary bodies far above the map, runs 120 steps at 1/120s, deletes them and restores Physics.autoSimulation. Results are in work/hazard-collision-regression.json. It does not test native game damage, joints or high-speed ragdoll behavior.

The builder also rejects any hazard layer that ignores a character category. Runtime HAZARD_LAYER logs verify the actual game settings after initialization, without altering global rules.

## Verification and limits

Official SDK Windows build, runtime compilation, dynamic collision regression, all blade shape/layer checks, navigation, floor samples, walking capsule and desktop fog regression pass. Temporary regression objects are absent from the packaged scene. The packaged DLL matches the current runtime source build and has no editor assembly references.

Damage, native penetration, corpse retention and performance still require a headset test. Physical contact is the first behavior to confirm. No game-directory installation or Git commit was performed. Unity remains open.