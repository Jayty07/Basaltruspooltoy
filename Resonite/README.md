# Basaultus Pooltoy for Resonite

This port kit brings the Basaultus model, its inflation, the inflated horns and spikes, and the physics bones over to Resonite. Resonite doesn't import Unity packages, and its avatars are put together in-game. So the kit gives you one model file built for Resonite's importer, plus these steps for the parts you set up inside Resonite.

## What's in the kit

| File | What it is |
|---|---|
| `Basaultus_Pooltoy_Resonite.glb` | The avatar: body, horns and spikes, skeleton, `MuscleInflate` blend shape, vinyl and orange materials with textures built in |
| `Textures/` | The same textures as loose files (plus the Null Drone latex set), named the way Resonite's importer recognises |
| `Sounds/` | Nose squeaks, limb creaks, voice creaks, pump and valve sounds |
| `Previews/` | How the model should look after import, normal and fully inflated |

What the model file already has done for you:

- **It stands in a T-pose.** The spine and neck are upright, the legs straight, the feet flat and on the floor, and the arms level. Resonite's IK wants a T or A pose. The model's own leaning pose is what pulled the legs back in VRChat.
- **Bone names match Resonite's rig detector:** Hips, Spine, Chest, UpperChest, Neck, Head, Shoulder/UpperArm/LowerArm/Hand `.L`/`.R`, Thigh/Shin/Foot/Toe, and fingers Thumb1–3 to Pinky1–3. Every other bone (tail, pecs, horns, spikes, jiggle bones) is tagged `<NoIK>` so the IK ignores it.
- **The scale is real metres** and the model faces +Z, which is what Resonite expects. The avatar is 2.7 m tall.
- **The spikes ride out with the inflation.** When `MuscleInflate` goes up, the elbow spikes move out with the swelling arms, and the knee spikes swing outward and grow so the swollen thighs don't swallow them.

## 1. Import

1. Drag `Basaultus_Pooltoy_Resonite.glb` onto the Resonite window.
2. Choose **3D Model**, then **Avatar**.
3. **Auto Humanoid Height:** leave it off to keep Basaultus at his full 2.7 m. Turn it on if you'd rather be shrunk to normal human height.
4. When it loads, check it looks like `Previews/resonite_review.png`.

## 2. Make it an avatar

Use the **Avatar Creator** (Create New › Editors › Avatar Creator, or see the [Avatar Creation](https://wiki.resonite.com/Avatar_Creation) page). Line up the headset and hand guides with the head and hands, then press **Create**. Equip it, then save it to your inventory.

If the hands come out twisted, the [Common Avatar Issues](https://wiki.resonite.com/Common_Avatar_Issues) page covers the usual fixes.

## 3. Materials

The importer should turn both materials into Resonite PBS materials with their textures. If the vinyl looks flat or wrong, open the body's material in the Inspector and set the textures from `Textures/`:

| Slot | File |
|---|---|
| Albedo | `Basaultus_albedo.png` |
| Normal map | `Basaultus_normal.png` |
| Metallic map | `Basaultus_metallic.png` (R = metallic, alpha = smoothness) |
| Occlusion | `Basaultus_ao.png` |

**Null Drone latex skin:** swap Albedo to `BasaultusLatex_albedo.png`, Metallic to `BasaultusLatex_metallic.png` and Occlusion to `BasaultusLatex_ao.png`. To make it a menu toggle, see step 5.

The horns use the second material, glossy orange. They stay orange on the latex skin too.

## 4. Physics (Dynamic Bone Chains)

Every chain below is already in the skeleton. For each one: select the first bone, attach a **DynamicBoneChain** component, then press **Setup From Children**.

| Chain (first bone) | Feel | Suggested settings |
|---|---|---|
| `<NoIK>Horn.L`, `<NoIK>Horn.R` | Loose air-filled vinyl: wobbles on every head turn and takes a long time to settle | Inertia 0.2, InertiaForce 1, Damping 0.03, Elasticity 0.04, Stiffness 0.05, Gravity 0, IsGrabbable on |
| `<NoIK>Spur_E.L/R` (elbows), `<NoIK>Spur_K.L/R` (knees) | Firmer bounce | Inertia 0.3, Damping 0.15, Elasticity 0.15, Stiffness 0.3, IsGrabbable on |
| `<NoIK>Tail.00` | Inflated tube: holds its shape, light sag | Inertia 0.4, Damping 0.2, Elasticity 0.2, Stiffness 0.5, small Gravity, IsGrabbable on |
| `<NoIK>Pec.L`, `<NoIK>Pec.R` | Buoyant, springy | Inertia 0.4, Damping 0.15, Elasticity 0.2, Stiffness 0.3, Gravity 0 |
| Each `<NoIK>Jiggle …` bone (Delt, Bis, Tris, Brach, Lat, Trap, Quad, Gastro, both sides) | Muscle jiggle | Inertia 0.5, Damping 0.2, Elasticity 0.25, Stiffness 0.25, Gravity 0, IsGrabbable off, small radius |

Lower Damping means a longer wobble; 0 never settles. Higher Stiffness means less swing. The [Dynamic bone chain parameters](https://wiki.resonite.com/Dynamic_bone_chain_parameters) page explains each one. The 16 muscle chains are the heaviest part; leave them off if you want a lighter avatar.

## 5. Inflation and toggles

**Inflation** is the `MuscleInflate` blend shape on the body's SkinnedMeshRenderer (0 = deflated, 1 = fully inflated). To try it, change the value in the Inspector.

To put it on your context menu, follow the [Context Menu tutorial](https://wiki.resonite.com/Tutorial:Context_Menu):

1. On a slot under your avatar, add a **RootContextMenuItem** and a **ContextMenuItemSource** (label it "Inflate").
2. Make the button step a value field through a few levels (0, 0.25, 0.5, 0.75, 1), or open a slider.
3. Drive the `MuscleInflate` weight from that field with a value driver or ProtoFlux. The [ground-detection tutorial](https://wiki.resonite.com/Tutorial:GroundCollisionDetection) shows driving a blend shape from ProtoFlux.

The same pattern works for a **latex skin toggle** (drive the material's texture fields between the two sets) and a **horns on/off toggle** (drive the horn mesh's enabled state).

## 6. Sounds

Drop the files from `Sounds/` into the world, then attach them to your avatar with AudioClip + AudioOutput components on the head or limbs. For a nose squeak, trigger one when a hand touches the snout using a ProtoFlux touch or collider event.

The ZapSplat squeak pack from the Unity project isn't in this kit, because its licence doesn't allow passing it on. You can drag those files in from your own Unity project; they're only for your avatar.

## What didn't come across, and why

Resonite doesn't allow custom shaders, so everything that came from Basaultus's own shaders can't be ported as it is:

- the squish dents, from hands and from World Squish
- the mouth ring's see-through hole
- the inside blackout
- the blindness view, the printed eye view and the vision cone

The VRChat-only systems would have to be rebuilt in Resonite with ProtoFlux:

- the contact-based nose squeak and limb creaks
- the limb restriction and the walking slowdown
- the pump, valve and grabbable handles
- the arm binder and ball mitts with their padlock lock
- the breathing gear, the mouth ring and the drool

Their meshes can be exported into a later version of this kit if you want to rebuild any of them.

## Rebuilding this kit

`tools/resonite_export.py` in the repository writes the model file from the Unity project's FBX, textures and measured data (`tools/jiggle_data.py`). `tools/glb_check.py` reads it back, checks the skeleton and renders the previews.
