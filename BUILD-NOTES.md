# Prototype 0.17.0 native prop setup

The character-selection wall torch and the Arena metal spike panel are scene objects in the PC game. To regenerate the map from source, install UnityPy 1.25.4 in a Python 3.14 environment, then extract the two mesh slices and the Arena collision layout from your installed game:

```powershell
$gamePath = (Get-Content Tools/local.settings.json -Raw | ConvertFrom-Json).gamePath
python Tools/Extract-NativeProps.py $gamePath work/native-props.json
.\Tools\Build-Prototype.ps1 -PrepareOnly
```

Use **The Pit > Build Prototype** from the open BasSDK editor. The source game files are read locally. The torch atlas and Arena panel material load from the installed game at runtime. The mod uses its own lightweight flame and mixed light on the imported torch. The panels preserve the original five-by-five strike positions and collision layout with a fixed mount and stationary-hazard settings for this room.

# Prototype 0.12.0 build record

Built with Unity 2021.3.38f1 and BasSDK revision 6399bc9ab04a31b29faebef41aa88a611d40273c.

## Reported seam corrections

Viewing-room floor meshes retain full corner closures but omit the exterior side faces buried in the continuous buttress walls. This removes coplanar floor/wall faces without leaving openings at the portal corners. Mountain passage floors end at x=±24.5, matching the enlarged stair landing; landing walking collision uses the same outer edge. Threshold guards return into the passage walls while leaving 1.5 m clear and avoiding the stair walking line.

Each flared column and its arch reveal now form one closed mesh. The exterior opening and inner reveal use identical boundary samples, replacing independent nonlinear clipping and a separately approximated inner arch. Edge incidence is checked after Unity mesh import: every geometric edge belongs to two triangles. Bottom faces are buried 5 cm below the pit floor; upper faces meet the established capital.

The dungeon descent has a solid 40 cm-deep underside. Its retaining cheeks follow the 32-degree ramp down to x=29.75, then remain level beneath the threshold. Each cheek extends 50 cm below the walking surface. This closes the wedge-shaped gap left by the earlier gentler retaining-wall slope.

## Verification

The checks include both directions of all stair flights and galleries (114 navigation routes), four moving CharacterController journeys without jumping or step assistance, 992 stair standing-clearance samples and 245 lower-passage samples. Targeted seam checks cover 36 outside floor-band points including corners, 24 threshold floor points, 88,218 closed column mesh edges and 14 retaining-wall foot points. The 2.4 m dungeon-underpass clearance, native shader fog and dynamic blade-layer regressions remain enabled, along with all 2,776 physical blade raycasts.

Rendered previews cover floor bands, threshold guards, column reveals and retaining-wall feet. Runtime compilation and official Windows bundle export pass. The low-resolution prototype lighting bake still reports UV overlap on some masonry faces. Moving-headset shimmer, native NPC crowding and performance remain playtest checks.

Bridge, atmosphere, spike field and working native impalement settings retain the previous layout. No game installation, Git commit or push is performed. Unity remains open.