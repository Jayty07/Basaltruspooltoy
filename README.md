# Basaultus Pooltoy (VRChat avatar)

A vinyl pooltoy version of Basaultus with:

- **Restrict Limbs toggle and Restriction Amount dial:** limit the arms, legs and head, both visually and functionally (see below).
- **Pump and valve inflation:** other players pump you up with a floor pump (hose to the belly valve). The only way to let the air out is opening the belly valve. Inflating also restricts you. Uses the `MuscleInflate` blend shape: muscles flatten against each other instead of clipping through, and the head stays visible.
- **Touch squish:** the body dents wherever it's touched (custom vinyl shader plus VRChat Material Contacts). One contact receiver per body region, 8 touches each: up to 120 touches from other players (and world objects using VRChat's standard tags such as Weapon or Brush) plus 64 from your own hands, at once.
- **World squish:** anything else pressing in dents the vinyl too: floors, walls, props, other avatars' tails and props (camera-depth based, see below). Menu toggle, on by default.
- **Nose squeak** when the nose is touched (a real squeaker recording, in three takes).
- **Vinyl limb creaks:** real recorded pooltoy creaks and squeaks when the arms or legs move, audible up to 20 m away (*Creak range* in the setup window). *Creak sensitivity* sets how fast a hand or foot has to move (relative to your chest or hips); VRChat's Action Menu > Options > Debug shows the live values (`BasLimb_HandL_SenderVelocityMagnitude` and so on) if you want to tune it.
- **Vinyl Voice toggle:** mutes your voice for others and plays recorded vinyl chirps while you talk.
- **Pooltoy PhysBones** on the pecs and tail: buoyant, springy, squishy.
- **Vinyl handles** on the upper arms, thighs, back and tail: molded loops on bevelled base plates (like pool-float handles). Each one sits on clean vinyl, its base plate is draped onto the measured surface, and it moves as one rigid piece. Where two bones share the vinyl under it, its mount follows a blend of both, so it never bends with the body's weight paint. It rides out with the inflation and stays flush. Other players can grab them; the grip gives slightly.
- **4K hand-built textures:** printed face from the design sheet, welded seam normals with pinch puckers, stretch wrinkles, and a modelled stomach valve.

## Requirements

- Unity **2022.3** (the version VRChat uses)
- **VRChat Avatars SDK 3.10.6 or newer**, installed through the VRChat Creator Companion. Material Contacts and contact velocity parameters only exist from 3.10.6.

## Install (Git Bash)

Run this in **Git Bash** with your VRChat Unity project's folder in place of the path:

```bash
cd "/c/Users/YOU/Documents/MyVRChatProject" && git clone --depth 1 https://github.com/Jayty07/basaltruspooltoy.git /tmp/basaltruspooltoy && cp -r /tmp/basaltruspooltoy/Assets/Basaultus ./Assets/ && rm -rf /tmp/basaltruspooltoy
```

Run the same command again later to update the files.

You can also import `Basaultus_Pooltoy.unitypackage` from this repo instead (*Assets > Import Package > Custom Package*).

## Setup in Unity

1. Open **Tools > Basaultus Pooltoy > Setup Window**.
2. Click **Configure imports**. This sets up the humanoid rig and texture/audio settings. The rig's right-side bones are named `*.L.001`, so the bone mapping is set explicitly.
3. Click **Create avatar in scene**. This adds the avatar with a descriptor, view position and material.
4. Click **Build / Rebuild all systems**. You can re-run it at any time; **Remove systems** undoes it.
5. Upload with the VRChat SDK as usual.

The build works on copies of any FX controller, expression parameters and menu you already have; your originals are never edited.

## Expression menu: Basaultus

The menu has four submenus, **Pump**, **Drone**, **Vision** and **Restraints**, so it stays under VRChat's 8-controls-per-page limit.

| Control | Type | What it does |
|---|---|---|
| Restrict Limbs | Toggle | Turns the limb restriction on or off. |
| Restriction Amount | Radial | How strong the restriction is while it's on, from 0% to 100%. Defaults to 100% and is saved. |
| Pump ▸ Show Pump | Toggle | Shows or hides the pump and hose. Inflation isn't in the menu: others pump you up, and the valve lets the air out. |
| Pump ▸ Place Pump | Toggle | Off: the pump rides on your back. On: it's set down in front of your right foot and stays there in the world. Turn it off and on again to move it. |
| World Squish | Toggle | Anything without a contact (world, other avatars' meshes) dents the vinyl. On by default, synced and saved. |
| Vinyl Voice | Toggle | Mutes your voice for others; talking plays vinyl squeaks instead. |
| Drone ▸ Null Drone Latex | Toggle | Glossy black latex instead of the grey vinyl. The printed face is gone; the orange markings, orange horn and light underbelly stay, and so do the seams and wrinkles. Synced and saved. |
| Drone ▸ Mouth Ring | Toggle | A rubber hole where the mouth is, with a thick rubber ring round the rim. You can see into it. Synced and saved. |
| Drone ▸ Drool | Toggle | A little drool seeping over the bottom of the mouth ring and hanging in a strand. Shows while Mouth Ring is on. On by default, synced and saved. |
| Drone ▸ Breathing Gear | Toggle | Thick ribbed hoses from the sides of the snout, over the shoulders, to big twin tanks on the back. Synced and saved. See below. |
| Vision ▸ Printed Eye View | Toggle | VR, off by default, only you see it. Each eye sees from the printed eye on that side of the snout, looking straight ahead, with your head visible. See below. |
| Restraints ▸ Arm Binder | Toggle | Pulls your arms behind your back into a laced latex binder. Only another player can take it off, by touching its padlock. See below. |
| Restraints ▸ Ball Mitts | Toggle | Latex balls over your hands, padlocked at the wrists. Only another player can take them off. See below. |
| Vision ▸ Eye View (Desktop Test) | Toggle | Shows the Printed Eye View on desktop, for checking it. |
| Vision ▸ Blindness | Toggle | Off by default, only you see it. You're blind except near your hands and where sound-wave rings pass. See below. |

### Null drone gear
- **Latex skin:** swaps every body material slot to `Basaultus_Latex` (same shader and squish, latex textures, a bit glossier). The head copy used by Printed Eye View swaps too.
- **Mouth ring:** the hole has real depth without cutting the mesh. A stencil marker on the snout lets a dark rubber throat (about 5 cm deep, its rim tucked under the ring) show through the vinyl. The ring rides on the head, so in first person it's hidden like the rest of your head.
- **Drool:** one clear, glossy strand starts as a little puddle deep in the throat, runs up its lower wall, wraps over the bottom of the ring, then hangs from its lip as a thin strand with a drop at the end. The strand is a PhysBone (one extra): it hangs with gravity, swings and stretches a little when you move your head, and others can grab it.
- **Breathing gear:** each hose plugs into a rubber port on the side of the snout, and its first 9 cm move only with your head. The rest is skinned to the body bones under them, so they follow head turns and shrugs. The tanks stand off the upper back on brackets, behind the spine spikes and between the back handles, clear of the stowed pump. Hoses, tanks and brackets all ride out with the inflation. Very large head turns can still push a hose into the shoulder.

### Restraints
- **Arm Binder:** your arms are pulled behind your back: elbows back, forearms angled in over the base of the tail, hands meeting. A form-fitting glossy latex sleeve covers each forearm and hand, crisscross lacing joins them, and a brass padlock hangs where they meet. It uses the arm restriction (needs *Restrict arms*), and holds your visible arms in that pose whatever the restriction amount. Your real hands in VR still move, but nobody sees them.
- **Ball Mitts:** a glossy latex ball over each hand with an orange wrist cuff and a padlock on top; your fingers are tucked away inside.
- **Locked on:** once you put one on from the menu, turning it off from your menu does nothing (it switches straight back on). The only way out is **another player touching its padlock with a finger** (either mitt's padlock frees both mitts); it clicks open. Your own fingers can't open it.
- **Menu lockout:** while either is on, every other Basaultus menu control is frozen at its current setting; changes snap straight back. You can still add the other restraint.
- **Not saved:** rejoining a world, switching avatars or VRChat's own *Reset Avatar* frees you.
- **What an avatar can't do:** VRChat never lets an avatar block its own menus (quick menu, action menu, settings, avatar switching) or stop you picking up world objects. Those always work, so you can always leave.

### Black inside the body
When your camera goes inside your own body (say your real head leans into a shoulder while the head restriction holds the visible head back), your view goes black instead of seeing through the vinyl. The shader draws the body's inside faces in solid black: from outside they're always hidden behind the outer surface, so nobody notices them, but from inside they're the nearest thing you see. It's on only for your own first-person view, never in mirrors or the VRChat camera. Your head doesn't count: VRChat already hides it in first person, and the effect switches off while Printed Eye View shows your head. Turn it off with *Black inside the body* in the setup window.

### Touch and world squish
- **More touches at once:** VRChat's Material Contacts give each receiver only its 8 nearest touches. So the body has a receiver per region: head, chest, belly, hips, each upper arm, forearm and hand, thigh and lower leg, and three on the tail. That's 15 for other players, plus 8 for your own hands, split so your right hand dents your left arm and the other way round. Each receiver rides the bone of its region, and the shader only runs a region's touches near that region, so the cost stays low.
- **World squish:** contacts only exist on avatar hands, fingers, feet, heads and torsos (and on world objects whose creators added them), never on plain meshes. For everything else the shader uses the camera depth texture: where another surface sits just in front of the vinyl (within 5 cm), the vinyl there is pushed in. Each viewer's own view decides this, so it shows where the touching surface is between them and you. It doesn't show from directly side-on, and nobody sees it in mirrors. Both eyes in VR are checked together so they agree. Folds and crevices are left out so your own spikes and creases don't dent you. A tiny invisible shadow-casting light makes sure every world renders the depth texture; it costs a little GPU time for people near you, so the toggle turns both off.
- **Tuning:** on the material, *Touch Range*, *Depth Squish Strength* and *Ignore Crevices Below AO*.

### Pump and valve

- **Carrying and placing:** the pump rides on the right side of your back at 70% size, with its hose running round your right side to the belly valve. It works there too: someone can push its T-handle down behind your shoulder. *Place Pump* sets it down at full size in front of your right foot and anchors it to the world (VRChat's Freeze To World constraint), so you can walk away from it. The hose only shows while you're within about 2.6 m of the placed pump (scaled with the avatar), and pumping only works while it shows. Turn *Place Pump* off to put the pump back on your back. Each player's game anchors the pump where your avatar was on their screen at that moment, so it can sit slightly differently for different people.
- **Pumping:** another player grabs the T-handle and pulls it down, or pushes it down with a hand. It slides into the barrel and springs back up when let go. Each stroke counts once the handle passes a bit over halfway down (55%) and adds 4% air (*Air per pump stroke* in the setup window) with a pump sound. You can't pump yourself unless *I can use the pump too* is ticked. Pumping does nothing while the valve is open.
- **Deflating:** touching the valve opens it with a pop. The hose unhooks, the valve hisses and puffs air, and you deflate steadily (empty in 12 seconds from full, *Full deflate time*). Touch it again to close it. There's no menu control for deflating.
- **Restriction:** inflation restricts you too, combined with the menu amount (two 50% sources make 75%). At full inflation you reach the full lock. Lower *Inflation restricts* in the setup window to soften this.
- **Handles:** the handles ride out with the vinyl they're welded to as you inflate (the strap stretches a little with it) and stay flush the whole way.
- Inflation is saved, so you stay pumped up after reloading the avatar.

### What the restriction does

The amount comes from the menu (while **Restrict Limbs** is on) and from inflation. Turning the toggle off releases the menu part immediately.


- **Visual (everyone sees it):** your visible arms, legs and head follow a proxy skeleton. The amount dial pulls them toward a rest pose with the arms held out and raised from the body, 30° below the T-pose (change it with *Arms rest angle* in the setup window; negative values raise the arms above horizontal). At 50% a joint only moves about half as far.
- **Walking:** slows smoothly as the amount rises, from about 90% speed just above 8% down to about 10% just before 60%. At 60% and above, thumbstick walking and turning are disabled. VRChat doesn't let avatars set walk speed directly, so walking is switched on and off in quick pulses (50 ms by default), and the share of each pulse spent walking follows the restriction continuously instead of jumping between levels. The legs don't follow those pulses: with *Smooth walk animation* (on by default) the avatar uses a copy of its Base (locomotion) controller (`Generated/BAS_Locomotion.controller`, made from your own Base controller or VRChat's default) whose walk and run blend trees read a smoothed speed, so the pulses average out into a steady, slower walk. The smoothing only runs while the restriction is actually pulsing your walking (a synced flag from the FX layer), so normal walking starts and stops instantly. Everyone sees it, since remote copies run the same smoothing. *Walk smoothing* sets how quickly the legs follow your real speed while slowed (0.12 s by default); higher is smoother but starts and stops a little later. Turning the option off puts your own Base controller back, so if the walk animation ever misbehaves, untick *Smooth walk animation* and rebuild. Your view still moves in tiny steps while slowed, because the movement itself is pulsed; a shorter *Slow-walk pulse* makes that finer but needs a steady frame rate. Turn the slowdown off with *Restriction slows walking*. Roomscale movement is never affected.
- **Full lock:** at 98% and above, VRChat tracking for the head, hands, hips and feet switches to animation. The lock re-applies every second, so emotes and jumps can't release it.
- **Touch:** hand and finger touch contacts and PhysBone hand colliders sit on the **visible, restricted hands**. Boops, pats, squish and pushing PhysBones come from where your hands appear to be.
- **Head and view:** when your real head turns past where the restricted head points, the view beyond that limit fades to dark. Only you see this; other players, mirrors and cameras don't.

### Things VRChat does not allow avatars to change

- **Camera rotation:** your VR camera always follows your headset. The vision limiter above is the closest an avatar can get.
- **Menus and world pickups:** these always attach to your real controllers. PhysBone grabbing may still use your real hand position, except at the full lock.
- **Voice mute:** it works by moving the head bone (where VRChat plays your voice) far below the world; the visible head is the proxy, so it stays put. Test it with a friend. If you use desktop mode, check that your camera isn't affected.

### Printed Eye View (VR)

Each of your eyes sees from the printed eye on its side of the snout, about 22 cm apart instead of the usual ~6.3 cm. The eye positions are the printed eyes' measured centres on your visible head, so they stay on the eyes whatever your view point or the head restriction does. Each eye is also turned slightly outward, the way the printed eyes sit on the round sides of the snout (*Eye view: outward angle*, 18° by default; their surface faces about 71° out, and 0 looks straight ahead). Your own snout, horn and jaw show from there too. **It's off by default.** Turn it on from the menu if you want it: wide-set eyes make the world look small and close, and it can be uncomfortable.

- **How it works:** VRChat never lets an avatar move the real camera, so a local-only full-screen shader rebuilds each eye's view. It takes the picture your real eye rendered, uses the scene's depth buffer to work out what the printed eye would see, and draws a copy of your head from the printed eye on top. VRChat normally shrinks your head in first person, so a Head Chop keeps it full size while the effect is on.
- **Depth light:** many worlds don't give shaders a depth buffer, so while the effect is on a tiny local-only directional light switches on. It's far too faint to light anything, but it makes Unity render depth. It counts as 1 light for performance rank; turn off *Depth light for eye view* in the setup window if you'd rather not have it (the effect then only works in worlds that already provide depth).
- **Limits:** the printed eyes can see things your real eyes can't (around close edges). Those spots are filled from the nearest visible pixel. Parts outside what your headset rendered come out dark at the edges. Very close objects can smear. Mirrors and VRChat's cameras show the normal view. If you resize your avatar in game, the eye spacing stays at the built size.
- **Testing on desktop:** desktop has no separate left and right eye, so *Printed Eye View* itself does nothing there. Use **Eye View (Desktop Test)** in the menu instead: it turns the effect on as seen from your left printed eye, about 10 cm to the left of your normal view, with your own snout drawn from the side of your face. In Unity, Play mode's Game view shows the scene camera, which is never inside your head, so click **Add first-person test camera** in the setup window (Testing), enter Play mode with Gesture Manager or Av3Emulator, and turn the effect on from the menu. *Eye view preview* (Off / Left eye / Right eye) in the same section picks the eye; *Build* resets it to off. The test camera works for Blindness too, and it's tagged EditorOnly so it never uploads.
- **Quest:** not supported (needs GrabPass, which Quest avatars can't use).

### Blindness

Everything goes black for you; nobody else sees a change. You can still perceive the world in two ways:

- **Feeling around (body):** anything within a short range of any part of your body shows, as if it were touching you, without using your hands: walls you lean on, the floor under your feet, someone standing against you (*Blind: body reach*, 15 cm by default). Spheres laid along your head, torso, arms, legs and tail reveal the scene inside them, slightly dimmer than the hands.
- **Reaching out (hands):** your hands reach further, 60 cm by default, clear close to the hand and fading out at the edge (*Blind: hand reach*). A sphere rides on each visible hand, so it always knows exactly where your hands are.
- **Sound waves:** rings expand from other players' heads, bodies, hands and feet within 3 m (VRChat's contact range) and outline whatever they pass over. A body part only sends rings while it moves faster than *Blind: ring speed threshold* (0.5 by default). Talking sends echolocation rings out from your own head.

Limits:
- **Other players' voices:** VRChat doesn't let avatars detect other players' voices, so their talking can't make rings. Only their movement can, plus your own voice.
- **Speed measurement:** each speed gate is measured on the nearest head, body, hand or foot of any player, and relative to you. If two players are near, the closer one decides for that body part, and walking yourself also counts as movement.
- **Depth:** like Printed Eye View, it needs the scene's depth texture, so the same tiny local depth light turns on with it (*Depth light* in the setup window).
- **Touch squish:** unaffected. Blindness has its own contact receivers (for other players' rings) that only feed its overlay; the squish keeps its own on the body.

## Performance notes

| Component | Count |
|---|---|
| Contacts | 37 (23 touch-squish regions + 14 others), plus 5 local-only ones that are active only while Blindness is on. Above 32 counts as Very Poor for contacts; the lights already put the avatar there |
| Constraints | about 89 (proxy skeleton, hose, pump anchor; the 12 hose aim constraints are Unity ones that VRChat converts on load) |
| PhysBones | 13 (pecs, tail, pump handle, drool + one per vinyl handle; untick *Handles can be grabbed* to drop 8) |
| Audio sources | 7 |
| Skinned meshes | 5 (body, hose, handles, breathing gear, arm binder) |
| Mesh renderers | 1 for the mouth ring (3 materials), plus the Printed Eye View / Blindness spheres |
| Particle systems | 1 (valve air) |
| Lights | 1 for World Squish (tiny invisible depth light, off with the toggle), +1 each while Printed Eye View or Blindness is on |

Textures are 4K. To save VRAM, set the texture Max Size to 2048 in the import settings.

## Testing in Unity (squish, pump, valve)

Pushing the avatar's own hand into its body in Unity Play mode does nothing. VRChat's client creates the hand and finger contacts and runs the parameter drivers, and none of that exists in the editor. Instead:

- **Test hand:** in the setup window click *Add test hand*, then drag the sphere around in the Scene view. Press it into the body and the vinyl dents (the shader gets the same data VRChat would send). Push it down onto the pump's T-handle to pump, and touch it to the belly valve to open or close it. In Play mode with Gesture Manager or Av3Emulator, the hand is a real Hand/Finger contact sender, so it drives the avatar's own FX layers. *Remove test hands* cleans up. Test hands are tagged EditorOnly and never upload.
- **Pump Tester** (*Open Pump Tester*, or *Tools > Basaultus Pooltoy > Pump Tester*): runs the pump, valve and deflation rules in Edit mode and previews them on the avatar. You'll see the handle push, the body and handles inflate, the hose unhook and the limbs restrict. Use the push slider, *Pump once / x5 / to full*, *Open valve*, or the test hand. It reads air per stroke and deflate time from your build, plays the pump and valve sounds, and shows the combined restriction and walking speed. The preview uses Unity's animation preview mode, so nothing is saved. It switches off when you close the window, save the scene, press Play or rebuild; untick it before uploading.
- **In VRChat:** *Build & Test* from the VRChat SDK control panel, then touch yourself in a mirror or ask a friend.

## Tuning

- **Squish:** on the material (`Basaultus_Vinyl`), adjust *Dent Size Multiplier*, *Max Dent Depth* and *Soft Falloff*. *Debug View > Sender Spheres* shows how big the shader thinks each touching hand or finger is.
- **PhysBones:** edit the `BAS_PB_*` objects. The pecs are next to the chest bone; the tail is next to the tail root under the hips.
- **Creak sensitivity:** in the FX copy, open the layers named `BAS Creak *` and edit the velocity thresholds.

## Files

```
Assets/Basaultus/
  Model/      Basaultus_Pooltoy_v3.fbx (valve mesh + MuscleInflate blend shape)
  Textures/   BaseColor, Normal (seams + wrinkles), Mask (R smooth, G seam, B AO), MetallicSmoothness (Standard/Poiyomi), all 4096;
              Latex_BaseColor / Latex_Mask / Latex_MetallicSmoothness for the null drone skin
  Shaders/    Pooltoy Vinyl Squish, Vision Limit, Printed Eye View, Blindness, Rubber Hole (portal + inside), Drool
  Sounds/     nose_squeak_1-3, limb_creak_1-5, voice_creak_1-6
  Editor/     BasaultusSetup.cs (one-click setup), BasaultusPump.cs (pump, valve, handles), BasaultusHandleData.cs (measured
              handle surfaces), BasaultusGear.cs + BasaultusGearData.cs (mouth ring, hoses, tanks), BasaultusLocomotion.cs (smooth walk animation), BasaultusRestraints.cs + BasaultusRestraintData.cs (arm binder, ball mitts), BasaultusEyeView.cs,
              BasaultusBlindness.cs, BasaultusPumpTester.cs + BasaultusSquishTester.cs (editor-only testers)
Previews/     renders
tools/        the Python generators used to bake the textures, blend shape and sounds (for reference)
```

## Extra sounds

The setup adds every clip under `Assets/Basaultus/Sounds/` (subfolders included) whose name starts with `nose_squeak`, `limb_creak` or `voice_creak` to that sound's random pool. To add your own, drop them in with one of those prefixes, then click *Configure imports* and *Build / Rebuild*.

The ZapSplat squeaks (`Sounds/ZapSplat/`: 5 limb creaks, 4 voice creaks, 1 nose squeak) are included now that this repository is private, and the builder adds them to the random pools automatically. Credit "Sound effects obtained from https://www.zapsplat.com" in your avatar's description. ZapSplat's free license doesn't allow redistributing their sounds, so **don't make this repository public again with them in it**: remove `Sounds/ZapSplat/` and purge it from the history first. The main `Basaultus_Pooltoy.unitypackage` still leaves them out, so that file can be shared.

## Troubleshooting

**The model is plain white, with no textures.** The textures were imported with *Texture Shape: Cube*, which can't go in the material's 2D slots. The shipped `.meta` files now set them to 2D, *Configure imports* forces 2D, and *Build* re-imports any texture that comes in with the wrong shape. If you still see white, select the four PNGs in `Assets/Basaultus/Textures`, set *Texture Shape* to **2D**, and click *Build / Rebuild* again.

**The avatar leans forward in game.** Unity builds humanoid animation on a reference T-pose. The model's bind pose isn't a T-pose: the hips tilt 14° forward, the neck 13°, the knees are bent 21° and the feet tip down. Unity copies every one of those bends into each animation. *Configure imports* now gives Unity a straightened T-pose as the reference (spine and neck vertical, legs straight, feet flat, arms level) without changing the model, and *Build* redoes that import step automatically if it's out of date. To check before uploading, enter Play mode with Gesture Manager or Av3Emulator: the avatar should stand upright.

**Unity crashes when you click Build.** Rebuilding used to copy each newly generated mesh into the old mesh file in place. When the handle mesh changed shape between versions, Unity crashed while saving it, and every retry repeated it. The builder now replaces generated meshes with fresh files. If Unity ever closes or crashes mid-build, reopen it and open the setup window: it shows which step the build stopped at. `Logs/BasaultusBuild.log` in the project folder lists every step with timestamps (send it along if you report a problem). Crashed attempts can leave numbered `BAS_Parameters N` / `BAS_RootMenu N` files in `Assets/Basaultus/Generated`. After a successful build you can delete the numbered ones; the builder now reuses `BAS_Parameters` and `BAS_RootMenu`.

**"Unable to load the unmanaged library ... BurstCache ... error code 4551"** comes from Windows, not from this package. Windows Smart App Control (or another app-control policy) is blocking the DLLs that Unity's Burst compiler builds. Fix it either way:

- **In Unity (simplest):** *Jobs > Burst > Enable Compilation*, untick it. Everything still works; Burst code just runs as normal C# in the editor.
- **In Windows:** *Windows Security > App & browser control > Smart App Control settings > Off*. On older Windows 11 builds you can't turn it back on without resetting Windows.
