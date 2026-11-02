# Lower-level layout — prototype 0.12.0

The bridge remains 28 × 3 m at y=0, with its original columns at x=-7, 0, +7. Pit floor elevation is y=-14. Buttresses remain 8 × 9 m centred at x=±18. Their roofs are now single full slabs; no staircase or entrance gallery stands above either roof.

## Mountain stairs and buttress rooms

The two square spiral stairs are centred at x=±28, inside the mountains. They retain a 1.5 m walking width around open central wells with metre-high stone parapets, with four circuits over a 14 m descent. Visible risers are no higher than 9 cm. Ramp and landing collision is one connected mesh per staircase, welded by Unity's collider cooking, rather than individual tread or landing colliders. Closed, 45 cm-deep stepped stone meshes provide continuous sloping soffits. Outer edges are embedded in the masonry walls; stacked corbels support the landings. The clear well is approximately 3.3 × 4.3 m between guards, allowing gravity travel. Landing and floor surfaces are adjacent rather than drawn over each other.

Mountain-facing doors at the upper platforms connect to enclosed passages. At elevations 0, -3.5, -7, -10.5 and -14 m, short passages connect the mountain stairs to the buttresses. Intermediate buttress floors form viewing rooms with solid slab ceilings. The upper room has a small rectangular slit from y=-2.65 to -1.60, wholly below the bridge slab. Lower rooms have arched windows. There are no separate overlaid sill meshes. The lower buttress arch crown is y=-11.25, below the lowest viewing-room slab underside at -10.8.

Lower books remain in the left buttress. The right mountain stair's lower chamber descends 2.5 m over a four-metre ramp (32 degrees), then passes under an arched masonry support and through a level four-metre hallway to the dungeon at y=-16.5. The underpass has 2.4 m verified standing clearance. Retaining cheeks close the exposed sides of the descent. The dungeon is now centred at x=40.5, leaving room for the mountain stair. Its far wall extends below the floor, sealing the previously reported gap. Both native book/spawner links and the upper spawn coordinates are retained; the lower spawn coordinates move with the dungeon.

## Pit, supports and terrain

The spike field extends to z=±15.333 m, approximately 30.7 m across compared with 20 m previously. Front/rear wall centres move from z=±12 to ±17. The bridge remains centred. There are 2,442 floor blades, 288 support blades and 46 dungeon wall blades, all using the working native hazard setup.

The lower corridor and its two flanking floor strips are separate adjacent meshes at the same elevation. No broad floor lies beneath the rendered corridor. Only the corridor contributes to navigation. Floors beside the buttresses meet these surfaces at shared boundaries.

Each support is a continuous circular mesh from its flared foot to the shaft, with a 1.65 m-wide, 2.55 m-high arched tunnel. Radius gradually reduces from 1.8 m at the floor to 0.8 m above the base. There is no rectangular plinth or square cap. Upper capitals, collars and blade rings remain.

A single perimeter heightfield joins both asymmetric mountain shoulders to the steep central valleys. Its inner boundary meets cliff foundations extending to y=-32, below the walls and pit floor. Rock faces around the mountain entrances leave room only for the enclosed stone portals. The cliff faces include outward irregular folds, keeping them outside the pit enclosure; their upper vertices meet the terrain surface exactly. Buried rock caps seal the space over the top entrance portals. Remote containment remains outside intended routes.

## Architectural reference and atmosphere

This is a Gothic-inspired adaptation, not a reconstruction of a typical medieval castle stair. Open-centre stone stairs became prominent later. The construction reference describes stone treads working together, wall restraint and consoles supporting landings: [Russell Taylor, Stone Cantilevered Stairs](https://www.buildingconservation.com/articles/stonecantstairs/stonecantstairs.htm). Here, substantial wall-bearing flights, corbelled landings and an arch over the dungeon entrance make the load paths visible.

The native planet is at the zenith, aligned with the main moonlight. A separate angled fill preserves readable combat lighting. Ten transparent, depth-tested mist layers sit outside the front/rear walls, becoming denser lower in the valley. They soften the unfinished distant terrain; they do not repair or replace that terrain. The established native LitMoss distant linear fog correction remains unchanged.

## Verification and limits

The moving-controller regression traverses both stairs in both directions with zero jump input and stepOffset=0. It caught a seam that path and standing-clearance tests did not catch; combining ramp/landing collision corrected it. Separate navigation checks cover every flight in both directions, viewing-room connections, upper/lower routes and all spawn paths. Standing capsules and single-surface ray tests remain independent checks.

Procedural mesh updates refill native Mesh buffers explicitly while preserving Unity asset GUIDs. This corrects stale editor rendering after substantial geometry changes. The generator rejects invalid geometry and retains the established distant linear fog correction, sky textures, moonlight and native impalement setup.

Editor verification does not establish native game controller behavior, NPC crowding, moving-headset shimmer or performance. TESTING.md gives the next headset checks. Edit Source/Unity/Editor generators rather than the generated snapshot.

## 0.12 seam corrections

Viewing-room slabs retain their corner closures but omit the side faces buried in the continuous buttress walls. Gallery floors end at the outer edge of the enlarged landing, with matching walking collision and guard returns tied into the walls. These remove the two reported coplanar surface overlaps. Each column base and its arch reveal share matching boundary samples in a single closed mesh. The dungeon ramp has a solid underside; retaining cheeks follow its slope through the toe before becoming level, extending beneath the walking surface.
