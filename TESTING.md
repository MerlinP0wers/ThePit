# The Pit prototype 0.7.0 — character collision correction

## What was wrong

Blade colliders were assigned to PhysicObject. In the SDK collision matrix that layer ignores Ragdoll, Avatar, NPC and PlayerLocomotion. The collider shapes existed, but character bodies could pass through them. Raycasts did not expose this because they do not test object-to-object layer collision rules.

All support and floor blade colliders now use Default, the solid environment layer. The map layout, blade geometry, native piercing/cutting components and fallback kill zone remain as in 0.6.

## Verification

A new actual physics simulation uses the blade mesh and moving sphere proxies. The old PhysicObject/Ragdoll combination gives no collision response. Default blades collide with proxies on each of Ragdoll, Avatar, NPC and PlayerLocomotion. The editor test temporarily disables automatic simulation, runs 120 physics steps and restores the setting; temporary test bodies are removed.

The builder now checks every blade against those four layer pairs as well as testing its shape. Runtime logs report the actual in-game collision rules for each hazard group. These checks validate physical contact; native creature damage, penetration and body retention still need a headset test.

## Install and test

1. Close Blade & Sorcery. Extract the ZIP and replace the existing ThePitPrototype folder contents in `D:\SteamLibrary\steamapps\common\Blade & Sorcery\BladeAndSorcery_Data\StreamingAssets\Mods`, including **ThePit.Runtime.dll**. Keep one copy. Check manifest ModVersion is **0.7.0**.
2. Load **The Pit - Prototype** in Sandbox from the Eraden travel board, or use F8 command `loadlevel ThePitPrototype`.
3. Wait two seconds after spawning.
4. Try a slow body contact with a support blade. First check whether the body physically catches or deflects; then note damage and whether it remains attached. Test a floor impact separately.
5. Check wave completion and performance with a few bodies. Exit normally afterward so the local Player.log can be inspected. No screenshot is required.

TPLIGHT HAZARD_LAYER entries should report blade=Default and collides=True. HAZARD_CONTACT records bounded contact samples. If bodies now collide but do not stick, the remaining investigation is native damage/penetration behavior rather than the previous layer exclusion.

The official Windows build, dynamic collision regression, layer-pair checks, 2,241 blade raycasts, navigation, walking collision and fog regression pass. Actual headset behavior remains unconfirmed. The package has not been automatically installed. Unity remains open.