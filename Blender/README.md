# Blender sources

`arm_binder.blend` and `ball_mitt.blend` are the modelled restraints, ready to look at (the binder on the posed body).
The scripts rebuild everything; model space is cm (x = character's left, y up, z forward). They expect their working files in
`/home/claude/bl` and `/home/claude/work`, so change those paths first.

| Step | Scripts |
|---|---|
| Separate balloon thighs | `cutter.py` (the gap between two balloons) -> `cut.py` (Blender boolean) -> `prep.py`, `flips.py` (clean the seam) -> `fair.py` (rest and inflated shapes, weights) -> `wallbake.py` (stripes onto the new walls) -> `legs_fbx.py` -> `portal_legs.py` (knee clamp outlines) |
| Arm binder | `posebody.py` (the pose: `UPD`, `AIM`) -> `sdfs.py` -> `glove.py` (the sleeve) -> `binder.py` (Blender: straps, lacing, hardware) -> `binder_finish.py` (skinning, inflated shape) |
| Ball mitts | `mitt.py` (Blender) -> `mitt_finish.py` |
| Unity data | `pack.py` -> `Assets/Basaultus/Model/Basaultus_Restraints.bytes` |

If the binder pose changes, change `BinderUpperDirL` / `BinderHandAimL` in `BasaultusRestraintData.cs` too.
