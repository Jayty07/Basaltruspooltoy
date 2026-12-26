# Blender sources

`arm_binder.blend`, `ball_mitt.blend` and `bapper_paw.blend` are the modelled restraints, ready to look at (the binder on the posed body).
The scripts rebuild everything; model space is cm (x = character's left, y up, z forward). They expect their working files in
`/home/claude/bl` and `/home/claude/work`, so change those paths first.

| Step | Scripts |
|---|---|
| Separate balloon thighs | `cutter.py` (the gap between two balloons) -> `cut.py` (Blender boolean) -> `prep.py`, `flips.py` (clean the seam) -> `fair.py` (rest and inflated shapes, weights) -> `wallbake.py` (stripes onto the new walls) -> `legs_fbx.py` |
| Arm binder | `posebody.py` (the pose: `UPD`, `AIM`) -> `sdfs.py` -> `glove.py` (the sleeve) -> `binder.py` (Blender: straps, lacing, hardware) -> `binder_finish.py` (skinning, inflated shape) |
| Ball mitts | `mitt.py` (Blender) -> `mitt_finish.py` |
| Bapper paws | `paw_shape.py` (sleeve, paw and pads as one smooth solid) -> `paw.py` (Blender: strap, buckle, padlock) -> `paw_finish.py` (skinning, inflated shape, the right one mirrored); `paw_poke.py` looks for skin that pokes out in every wrist pose |
| Unity data | `pack.py` -> `Assets/Basaultus/Model/Basaultus_Restraints.bytes` |

If the binder pose changes, change `BinderUpperDirL` / `BinderHandAimL` in `BasaultusRestraintData.cs` too.

## Feet and slits (2026-12-22)

Run in this order from the `bl` working folder (paths in the scripts point at the workspace they were made in):

1. `foot_shape.py`: the target foot as a smooth shape (three plump toes, curved claws, rounded heel), resting and inflated.
2. `foot_wrap.py`: fits both feet of the model onto it. Vertices, UVs and weights stay; each claw is mapped from its painted edge, the black and
   orange cuffs become rings around it, everything else follows and settles onto the surface.
3. `feet_fbx.py`: writes the new feet into the FBX.
4. `slits.py`: lists every open edge loop on the model (real openings and hairline slits).
5. `repair.py`: fills the slits with new triangles between the points that were already there, and sinks the open spike bases into the body.
6. `ids.py` (Blender) and `twins.py`: finds triangles that show their back from outside in 34 views, resting and inflated, and gives each an outward twin.

## Digitigrade legs

The bones stay where they were (your tracking doesn't change); only the skin is reshaped, resting and inflated. Shape follows a dog's or wolf's hind leg.

1. `digi.py`: bends each leg from its old centre line onto the new one (`NEW`: knee forward, hock back, foot forward).
2. `leg_wrap.py`: the muscles as round balloons. Lower leg: two calf heads behind the knee that taper all the way into the hock, the shin muscle, the
   kneecap, the long foot (`SHIN`, `MUSC`, `FOOT`). Thigh: quad, hamstring and glute (`LOBES`). Toes, claws and the heel pad keep their shape.
3. `digi_relax.py`: opens the few triangles that got pinched. `digi_fbx.py`: writes the FBX. `digi_pose.py`: walking and kneeling test poses.
4. `knee_stand.py` (uses `stand.py` and `knee_blend.py`): the knee as one round joint. It is shaped in the pose the avatar stands in in game, not in the model file's bent pose, and the bend is spread over the whole knee (new thigh/shin weights).
5. `ao_bake.py` (needs `ao.c` compiled) and `texclean.py`: new crease shadows; the old weld line, bumps and shading come off the legs, and all plain leg skin points to one clean patch of the texture, so no small texture pieces bleed into each other at a distance. Run `digi_fbx.py` after this one.
6. `digi_refit.py`: moves the jiggle, squish zones and thigh handles onto the new skin (start it from the Data files of before the bend: `git show bcb087e:...`).

7. `knee_all.sh`: the knees as one smooth balloon (2026-12-25). `knee_ball.py` turns the leg into a solid shape, melts the front between thigh and shin into a dome (the fold stays behind the knee) and lays the
   skin back onto it at the size it has in the texture; `knee_install.py` carries the weld lines along; then shadows, welds, folds, caps, jiggle points and squish spots are redone, and `thigh_mark.py` gives the
   orange thigh marks a clean lower edge (part of them used to be folded away in the crease).

## Limb caps and sword limbs

1. `cuts.py` (uses `stand.py`, `edge.py`): where knees, elbows and shoulders come off and the limb's outline there -> `Editor/BasaultusPortalData.cs`, `cuts.npz`. Run it again after any change to the body.
2. `mech.py` (Blender): models the six caps and the mechanical arms and legs -> `mech.npz`. `mechlook.py` shows them on the body (`POSE=elbow,knee,hip` bends them).
3. `pack_limbs.py`: -> `Model/Basaultus_Limbs.bytes`, which the build loads. `lock_decal.py` draws the lock print (`Textures/Basaultus_PlateLock.png`).

The caps never change size. `cinch.py` is the maths for how the inflated vinyl is held at them; the build uses the same in `Editor/BasaultusPortals.cs` (`CinchHold`).

## The vinyl skin: panels, welds and folds

What it follows, from real pool toys and papers on inflated sheets: the sheets are welded flat, and where a weld bends outward they have too much material, so they fold there, at right angles to the weld and
deepest next to it. Straight welds and the middle of a panel stay taut. The film is 0.2-0.6 mm whatever the size of the toy, so on a very big one the folds are small. Refractive index of PVC: 1.53, so 4.4 % reflection head on.

1. `pattern.py` (uses `pat0.py`): where the sheets are welded together -> `pattern.npz` (kept here as `vinyl_pattern.npz`). `pinch.py`: the skin draws in along the welds, a little at rest, more when full. Run `pattern.py` again afterwards.
2. `panels.py`, `unwrap.py` (Blender), `pack_uv.py` (uses `stretch.py`, `overlap.py`): lays the panels flat -> the texture layout (kept here as `vinyl_layout.npz`). `overlap.py` and `quadcheck.py` check it: no two spots on the skin may share pixels, and a four-sided face has to stay whole.
3. `ao_bake.py`, then `bakeall.sh`: `tailz.py` and `resample.py` (`remap.c`) find each new pixel in the old textures (those of commit 16bb2e1), `skirt.py` and `colours.py` carry the colours over (every plain colour gets its one value back, claw bands and face stay), `vinyl.py` (`weldbake.c`) works out welds and folds, `maps.py` writes the maps.
   How big the folds are: the numbers in `gather()` in `weldbake.c`, and `RE` (size) and `GA` (strength) per kind of seam in `vinyl.py`.
4. `digi_fbx.py`: writes skin and layout into the FBX. Then `cuts.py`, `mech.py`, `pack_limbs.py` and `wear_data.py`. `vlook.py` renders the result.

## Collar, hobble cuffs, visor

`wear_data.py` measures the neck (four rings up from the throat), both feet and the head on the finished model, resting and inflated, and writes
`Editor/BasaultusWearData.cs`. The parts themselves are built in `Editor/BasaultusWear.cs`. Run it again after any change to the body.
