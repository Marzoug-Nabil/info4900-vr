LOW POLY FISH PACK - 25 GAME-READY FISH
Documentation - version 1.2

Thank you for your purchase! If the pack helps your project, a short review on the
Asset Store helps a small studio a lot.

----------------------------------------------------------------------------
CONTENTS
----------------------------------------------------------------------------
Fish_01 ... Fish_25/     FBX model, material, 2048x2048 albedo PNG
Prefabs/                 25 ready-to-use prefabs (Animator + looping swim clip)
Scripts/                 FishSchool (drop-in schooling for these fish) + two small helpers
Demo/FishSchoolDemo      Schools of fish fleeing a predator (any render pipeline)
Demo/FishPackDemo        Original showcase scene (URP, uses a post-processing Volume)
RenderPipelines/         Material sets for Built-in and URP

----------------------------------------------------------------------------
RENDER PIPELINES
----------------------------------------------------------------------------
The materials ship set up for URP (Universal Render Pipeline).

Built-in Render Pipeline:
  1. Double-click  RenderPipelines/BuiltIn_Materials.unitypackage  and import it.
     The 25 fish materials are switched to the Standard shader in place;
     prefabs and scenes keep working, nothing else changes.
  2. Open  Demo/FishSchoolDemo.
  (Demo/FishPackDemo uses a URP post-processing Volume; in Built-in it opens
   with a missing-script warning on that Volume. You can delete the Volume.)

Back to URP:
  Import  RenderPipelines/URP_Materials.unitypackage.

HDRP:
  Not set up. Meshes, textures and animation are pipeline independent; use
  Edit > Rendering > Materials > Convert... or assign each Fish_XX_Albedo.png
  to an HDRP/Lit material.

----------------------------------------------------------------------------
FISH SCHOOL (Scripts/FishSchool.cs)
----------------------------------------------------------------------------
Add Component > KOFTE > Fish Pack > Fish School on an empty GameObject,
drag one or more prefabs into Fish Prefabs and press Play.

  Spawn         Count, Target Length (real size in metres, 0 = prefab size),
                Scale Range (random size variation), Seed.
                Count = 0 uses the fish already placed as children instead.
  Area          Box centred on the GameObject (world units). Fish turn back
                at the edges. Shown as a cyan gizmo when selected.
  Movement      Min / Max Speed in body lengths per second, steering, max pitch.
  Flocking      Neighbour / Separation radius (body lengths) and the classic
                alignment, cohesion, separation weights + gentle wandering.
  Goal          Optional transform the school is drawn to (feeding spot,
                moving target, bait ball).
  Obstacles     Optional sphere-cast avoidance against a LayerMask.
  Flee          Optional threat transform (player, predator, diver). Fish
                inside Flee Radius (metres) swim away and speed up.
  Animation     Animator speed follows swim speed; swim cycles are
                desynchronised automatically.

Distances and speeds are in body lengths, so the same settings work for small
and large fish. Neighbour search is O(n^2): it is comfortable up to ~200 fish
per school; use several schools for bigger crowds.

Helpers:
  SchoolCentroidTarget - follows the centre of a school. Used as the predator's
                         Goal in the demo so the predator chases the prey.
  DemoOrbitCamera      - slow orbit camera used by the demo scene.

Scripting:
  FishSchool.Spawn(), Clear(), Step(dt) (manual stepping / pre-warm),
  Fish (spawned transforms), AgentCount, BodyLength.

----------------------------------------------------------------------------
NOTES
----------------------------------------------------------------------------
- Every fish faces +Z and shares the same looping FishSwim clip.
- The prefabs are modelled at roughly 8 units long. FishSchool scales spawned
  fish to Target Length; when placing prefabs by hand, scale them to taste
  (e.g. 0.05 for a ~40 cm fish).
- Scripts use the namespace KOFTE.FishPack and their own assembly definition.

Support: koftework@gmail.com
