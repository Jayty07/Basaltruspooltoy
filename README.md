# Basaultus Pooltoy (VRChat avatar)

A vinyl pooltoy version of Basaultus with:

- **Restrict Limbs toggle and Restriction Amount dial:** limit the arms, legs and head, both visually and functionally (see below).
- **Pump and valve inflation:** other players pump you up with a floor pump (hose to the belly valve). The only way to let the air out is opening the belly valve. Inflating also restricts you. Uses the `MuscleInflate` blend shape: muscles flatten against each other instead of clipping through, and the head stays visible.
- **Touch squish:** the body dents wherever it's touched (custom vinyl shader plus VRChat Material Contacts).
- **Goes flat:** leave the valve open and he empties until he hangs flat; pump him, blow into the valve or pop him with a pin (see *Air*).
- **Squashes** against walls, floors and other players, sways when full of air and bounces when he lands.
- **Command tablet** other players use on him, a **visor** that shows the commands, **posture collar**, **hobble** and a **leash** (see *Restraints* and *Command tablet*).
- **Digitigrade legs** with every muscle blown up as its own round balloon. Your tracking doesn't change: only the skin is reshaped, the leg bones stay where they were.
- **Nose squeak** when the nose is touched (a real squeaker recording, in three takes).
- **Vinyl limb creaks:** 5 real recorded pooltoy creaks and squeaks (cut from actual vinyl recordings) when the arms or legs move.
- **Vinyl Voice toggle:** mutes your voice for others and plays recorded vinyl chirps while you talk.
- **Pooltoy PhysBones** on the pecs and tail: buoyant, springy, squishy.
- **Separate balloon thighs.** Each thigh is its own rounded balloon with only a sliver of space between them at the fullest point (about 1.5 cm on the 2.5 m model), so they still look packed together. Each one follows its own leg, and fully inflated they press gently against each other.
- **Vinyl handles** on the upper arms, thighs, back and tail: molded loops on bevelled base plates (like pool-float handles). Each one sits on clean vinyl, its base plate is draped onto the measured surface, and it moves as one rigid piece. Where two bones share the vinyl under it, its mount follows a blend of both, so it never bends with the body's weight paint. It rides out with the inflation and stays flush. Other players can grab them; the grip gives slightly.
- **Real welded vinyl:** he's laid out in panels like a real pool toy: pressed weld strips where the sheets join (tail rings, shoulders, hips, legs, belly), the skin drawn in along them and taut in between. The folds sit next to the welds where these bend outward, and stay small, because he's a very big inflatable. **They follow his air:** pulled tight when he's full, deeper when he goes flat.
- **Solid PVC look:** reflects like real coloured vinyl film (4.4 % head on, much more at the edges), fully opaque. 4K textures with the printed face from the design sheet, and a modelled stomach valve.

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

| Control | Type | What it does |
|---|---|---|
| Restrict Limbs | Toggle | Turns the limb restriction on or off. |
| Restriction Amount | Radial | How strong the restriction is while it's on, from 0% to 100%. Defaults to 100% and is saved. |
| Air › Show Pump | Toggle | Shows or hides the pump and hose. Inflation isn't in the menu: others pump you up, and the valve lets the air out. |
| Air › Place Pump | Toggle | Off: the pump rides on your back. On: it's set down in front of your right foot and stays there in the world. Turn it off and on again to move it. |
| Air › Can Go Flat | Toggle | On (the default): the open valve empties you completely. Off: it stops at your normal shape. |
| Air › Pin | Toggle | Off by default. Hangs a pin on the pump; pricked with it, you pop. |
| Air › Refill Me | Button | Back to your normal shape at once. |
| Drone › Null Drone Latex | Toggle | Black latex spreads over the vinyl from your chest until you're a drone. See *Latex drone*. Saved. |
| Drone › Lights | Toggle | The drone's lines of light. On by default, saved. |
| Drone › Visor | Toggle | The dark band over your eyes. |
| Restraints › Posture Collar, Hobble | Toggles | See *Restraints*. |
| Restraints › Leash and Tablet | Submenu | Leash, *Others can tow me*, *Others can control me*. |
| Vinyl Voice | Toggle | Mutes your voice for others; talking plays vinyl squeaks instead. |
| Printed Eye View | Toggle | VR, off by default, only you see it. Each eye sees from the printed eye on that side of the snout, turned a little outward, with your head visible. See below. |
| Blindness | Toggle | Off by default, only you see it. You're blind except near your hands and where sound-wave rings pass. See below. |

### Latex drone

![Latex drone](Previews/latex_drone.jpg)

*Drone › Null Drone Latex* doesn't just switch skins. Black latex grows over the vinyl from the middle of your chest, hexagon by hexagon, each one flaring up as it flips, to the sound of stretching rubber. After about nine seconds everything down to the tip of the tail is covered and the lights come up with a chime. Switched off, it draws back in four. Whoever comes by later sees the finished drone at once.

- **Skin:** wet black latex, flat glued seams, satin panels with a hexagon grid on chest, belly, inner thighs, palms, soles and tail, and single hexagons that thin out over the black. The face is blank: no eyes, no mouth.
- **Light:** the chevron, the seams of arms, legs, tail and neck, a ring round the valve, an emblem on the chest and left arm, and your **number** on the chest, right arm and thighs. The lines breathe, a pulse runs out from the chest every seven seconds, and they brighten as you talk. AFK, they go to standby.
- **Horns:** black, with five rings of light and a lit tip that climb with your voice.
- **Your number:** *Drone number* in the setup window, up to four characters (A-Z, 0-9, - and .), "07" to begin with. Build again after changing it.
- Other players can switch it with *Drone latex* on the command tablet.

### Restraints

*Restraints › Arm Binder*, *Ball Mitts*, *Bapper Paws*, *Posture Collar* and *Hobble*. Once on, only another player can take them off, by touching a padlock (rejoining also frees you).

- **Arm binder:** pulls both arms behind your back into one tapered latex sleeve, laced up the back through brass eyelets. It has a buckled cuff above each elbow, straps round each forearm, both wrists and both hands, a reinforced end cap with a D-ring, orange piping, and a padlock on the wrist strap. Arms and sleeve are one solid piece while it's on, so nothing stretches out of shape: the whole of it sways a little and gives a few centimetres when you tug at it with your hands.
- **Ball mitts:** big padded balls in six puffy panels with orange piping, over a cuff with two buckled straps, a D-ring underneath and a padlock on top. Your fingers tuck in.
- **Bapper paws:** big smooth rubber paws with flat pink pads, on long sleeves that end just before the elbow, with a strap and a padlock there. Your fingers tuck in. The rubber is thick: only about a fifth of your wrist's bend gets through (less with your limbs restricted), and the paws sway after your hands. VRChat's own menu pointer always follows the controllers; an avatar can't move it. In Resonite it does come out of the paws (see below).
- **Posture collar:** a tall padded collar from the throat to under the jaw. Your visible head stays almost straight ahead, and the view past that fades out like with the head restriction. The ring in front holds the leash.
- **Hobble:** a cuff on each foot with a short chain. You walk slowly and your visible steps get short.
- **Leash:** clips to the collar (switching it on puts the collar on too). Other players can grab it anywhere along the strap.
- They swell with the inflation. The binder's sleeve covers mitts and paws, the paws cover the mitts.
- **Your menu** locks only while the arm binder or the ball mitts are on. Paws, collar, hobble and leash leave it open. (One exception, for other players: the tablet's *Lock menu* button.)

They're modelled in Blender; the sources are in `Blender/`.

### Command tablet

A round badge at your belt opens a floating board of 24 buttons. **Only other players can press them**, with an index finger. The board shows what's on, for everyone.

| Button | What it does |
|---|---|
| Stand, Kneel, Follow, Good drone | Shows on your visor with a chime, for ten seconds. |
| Stay | Stops you walking until the next command. |
| Quiet, Speak | Vinyl Voice on, off. |
| Sleep | Blinds you and stops you walking until the next command. |
| Limbs free / half / stiff | Restrict Limbs off, at 50%, at 100%. |
| Arm binder, Ball mitts, Bapper paws, Collar, Hobble | Puts it on, or unlocks it like the padlock does. |
| Leash, Blindfold, No voice | On and off. |
| Drone latex, Visor, Breathing gear | What he wears as a drone, on and off. |
| Lock menu | Freezes your Basaultus menu without any other restraint. |
| RELEASE ALL | Every restraint and restriction above off. What he wears as a drone stays. |

**You stay in charge:** *Restraints › Leash and Tablet › Others can control me* takes the badge and board away, unlocks the menu and ends any command. That switch is never locked. Restraints that are already on stay on until a padlock is touched; rejoining clears those too.

### Being towed

Pulling the leash or one of the vinyl handles can walk you along. VRChat doesn't let an avatar move you, so this needs the free program [OSCLeash](https://github.com/ZenithVal/OSCLeash) running on your PC and OSC switched on in VRChat's action menu. The avatar tells it when you're being pulled, how hard and which way, under the names `Leash_IsGrabbed`, `Leash_Stretch` and `Leash_X+`, `Leash_X-`, `Leash_Y+` … `Leash_Z-`. If it doesn't react, compare those names with the ones in OSCLeash's own config file. *Others can tow me* switches it off.

### Haptic gear

While others touch you, your game sends how deep they press in (0 to 1) over OSC as `Touch_Head`, `Touch_Chest`, `Touch_Belly`, `Touch_Back`, `Touch_ArmL`, `Touch_ArmR`, `Touch_LegL`, `Touch_LegR` and `Touch_Tail`. Point your haptics program at those names. They're local and use none of your synced memory.

### Air: pump and valve

- **Carrying and placing:** the pump rides on the right side of your back at 70% size, with its hose running round your right side to the belly valve. It works there too: someone can push its T-handle down behind your shoulder. *Place Pump* sets it down at full size in front of your right foot and anchors it to the world (VRChat's Freeze To World constraint), so you can walk away from it. The hose only shows while you're within about 2.6 m of the placed pump (scaled with the avatar), and pumping only works while it shows. Turn *Place Pump* off to put the pump back on your back. Each player's game anchors the pump where your avatar was on their screen at that moment, so it can sit slightly differently for different people.
- **Pumping:** another player grabs the T-handle and pulls it down, or pushes it down with a hand. It slides into the barrel and springs back up when let go. Each stroke counts once the handle passes a bit over halfway down (55%) and adds 4% air (*Air per pump stroke* in the setup window) with a pump sound. You can't pump yourself unless *I can use the pump too* is ticked. Pumping does nothing while the valve is open.
- **Deflating:** touching the valve opens it with a pop. The hose unhooks, the valve hisses and puffs air, and you deflate steadily (empty in 12 seconds from full, *Full deflate time*). Touch it again to close it. There's no menu control for deflating.
- **Going flat:** left open, the valve goes on until there's no air in you at all, about seven seconds more. You hang flat, and so do the handles and everything you wear. With the valve shut again, ten strokes fill you back up, then you inflate as usual.
- **By mouth:** another player holding their head at the valve blows you up, a puff every 0.8 seconds. While they're there no air gets out.
- **Pin:** *Air › Pin* hangs a pin on a cord at the pump. Whoever takes it and pricks you pops you: a bang, a burst of air, and you're flat.
- **Squash:** short rays feel for walls, floors and players in front of you, behind you and under you, and that side flattens.
- **Restriction:** inflation restricts you too, combined with the menu amount (two 50% sources make 75%). At full inflation you reach the full lock. Lower *Inflation restricts* in the setup window to soften this.
- **Handles:** the handles ride out with the vinyl they're welded to as you inflate (the strap stretches a little with it) and stay flush the whole way.
- Inflation is saved, so you stay pumped up after reloading the avatar.

### What the restriction does

The amount comes from the menu (while **Restrict Limbs** is on) and from inflation. Turning the toggle off releases the menu part immediately.


- **Visual (everyone sees it):** your visible arms, legs and head follow a proxy skeleton. The amount dial pulls them toward a rest pose with the arms held out and raised from the body, 30° below the T-pose (change it with *Arms rest angle* in the setup window; negative values raise the arms above horizontal). At 50% a joint only moves about half as far.
- **Walking:** slows smoothly as the amount rises, from about 90% speed just above 8% down to about 10% just before 60%. At 60% and above, thumbstick walking and turning are disabled. VRChat doesn't let avatars set walk speed directly, so walking is switched on and off in quick pulses (50 ms by default), and the share of each pulse spent walking follows the restriction continuously instead of jumping between levels. If it still feels jittery, try a different *Slow-walk pulse* in the setup window: shorter is smoother but needs a steady frame rate. Turn the slowdown off with *Restriction slows walking*. Roomscale movement is never affected.
- **Full lock:** at 98% and above, VRChat tracking for the head, hands, hips and feet switches to animation. The lock re-applies every second, so emotes and jumps can't release it.
- **Touch:** hand and finger touch contacts and PhysBone hand colliders sit on the **visible, restricted hands**. Boops, pats, squish and pushing PhysBones come from where your hands appear to be.
- **Head and view:** when your real head turns past where the restricted head points, the view beyond that limit fades to dark. Only you see this; other players, mirrors and cameras don't.

### Things VRChat does not allow avatars to change

- **Camera rotation:** your VR camera always follows your headset. The vision limiter above is the closest an avatar can get.
- **Menus and world pickups:** these always attach to your real controllers. PhysBone grabbing may still use your real hand position, except at the full lock.
- **Voice mute:** it works by moving the head bone (where VRChat plays your voice) far below the world; the visible head is the proxy, so it stays put. Test it with a friend. If you use desktop mode, check that your camera isn't affected.

### Printed Eye View (VR)

Each of your eyes sees from the printed eye on its side of the snout, about 20 cm apart instead of the usual ~6.3 cm, turned 18° outward (*Eye view: outward angle* in the setup window). Your own snout, horn and jaw show from there too. **It's off by default.** Turn it on from the menu if you want it: wide-set eyes make the world look small and close, and it can be uncomfortable.

- **How it works:** VRChat never lets an avatar move the real camera, so a local-only full-screen shader rebuilds each eye's view. It takes the picture your real eye rendered, uses the scene's depth buffer to work out what the printed eye would see, and draws a copy of your head from the printed eye on top. VRChat normally shrinks your head in first person, so a Head Chop keeps it full size while the effect is on.
- **Depth light:** many worlds don't give shaders a depth buffer, so while the effect is on a tiny local-only directional light switches on. It's far too faint to light anything, but it makes Unity render depth. It counts as 1 light for performance rank; turn off *Depth light for eye view* in the setup window if you'd rather not have it (the effect then only works in worlds that already provide depth).
- **Limits:** the printed eyes can see things your real eyes can't (around close edges). Those spots are filled from the nearest visible pixel. Parts outside what your headset rendered come out dark at the edges. Very close objects can smear. Mirrors and VRChat's cameras show the normal view. If you resize your avatar in game, the eye spacing stays at the built size.
- **Testing on desktop:** desktop has no separate left and right eye, so *Printed Eye View* itself does nothing there. Use **Eye View (Desktop Test)** in the menu instead: it turns the effect on as seen from your left printed eye, about 10 cm to the left of your normal view, with your own snout drawn from the side of your face. In Unity, Play mode's Game view shows the scene camera, which is never inside your head, so click **Add first-person test camera** in the setup window (Testing), enter Play mode with Gesture Manager or Av3Emulator, and turn the effect on from the menu. *Eye view preview* (Off / Left eye / Right eye) in the same section picks the eye; *Build* resets it to off. The test camera works for Blindness too, and it's tagged EditorOnly so it never uploads.
- **Quest:** not supported (needs GrabPass, which Quest avatars can't use).

### Blindness

Everything goes black for you; nobody else sees a change. You can still perceive the world in two ways:

- **Touch:** the world within reach of your hands shows dimly, brighter right up against your hand (reach set by *Blind: hand reach* in the setup window).
- **Sound waves:** rings expand from other players' heads, bodies, hands and feet within 3 m (VRChat's contact range) and outline whatever they pass over. A body part only sends rings while it moves faster than *Blind: ring speed threshold* (0.5 by default). Talking sends echolocation rings out from your own head.

Limits:
- **Other players' voices:** VRChat doesn't let avatars detect other players' voices, so their talking can't make rings. Only their movement can, plus your own voice.
- **Speed measurement:** each speed gate is measured on the nearest head, body, hand or foot of any player, and relative to you. If two players are near, the closer one decides for that body part, and walking yourself also counts as movement.
- **Depth:** like Printed Eye View, it needs the scene's depth texture, so the same tiny local depth light turns on with it (*Depth light* in the setup window).
- **Touch squish:** unaffected. Blindness has its own contact receivers that only feed its overlay; the squish keeps its own on the body.

### Horns and muscle jiggle

- **Inflated horns** (*Inflated horns*): big orange dragon horns sweep back from the head. They're seamed vinyl tubes with round, blunt tips. Each one carries on into the head and is closed off there, so you never see an edge where it meets the skin. (The old elbow and knee spikes are gone.)
- **Each one has its own PhysBone.** The horns are very loose air-filled vinyl: almost no stiffness or damping, so a head turn or a step sets them wobbling, and the wobble rolls down the horn and takes a long time to settle. *Horn wobble* sets how floppy they are (higher = settles slower). Both can be grabbed.
- **Muscle jiggle** (*Muscle jiggle*, *Jiggle amount*): the deltoids, biceps, triceps, forearms, lats, traps, quads and calves bounce like inflated vinyl when you move. The build makes a copy of the body mesh (`Generated/BAS_BodyJiggle.asset`) where part of each muscle follows a jiggle bone that pivots just under it. Only skin that sits mostly on that limb, on the muscle side, takes part, so the joints and torso never get dragged along. *Remove systems* puts the original mesh back. The pecs and tail keep their own PhysBones.

## Resonite

There are two ways to bring Basaultus to Resonite.

**From Unity, with ResoniteLink (recommended).** This uses Resonite's official Unity SDK plus a Resonite section at the bottom of the Basaultus setup window.

1. Install the Resonite Unity SDK: *Window › Package Manager › + › Add package from git URL…* and paste `https://github.com/Yellow-Dog-Man/Resonite.UnitySDK.git?path=/Packages/ResoniteSDK#upm`. It needs Git (Git Bash is fine; restart Unity after installing Git). It works in this Unity 2022.3 project; to be safe, try it on a copy of the project first.
2. In Resonite, open *Session › Settings › Enable ResoniteLink*.
3. Click **Build, send and set up in Resonite**. In one click it:
   - stops the SDK's *Realtime Mode*, including copies of it that keep running after its button says it is off (SDK 855d822)
   - runs the build without the VRChat-only systems (no restriction proxy skeleton, contacts, shader effects or pump) and adds the SDK's avatar descriptor
   - asks before it deletes older copies of him from the world, never touching one you're wearing
   - opens a new link connection and sends only him, not the scene's camera and lights
   - checks that every part arrived, then adds the systems below. Equip him when it says it's done.

   Step by step instead: *Resonite 1 - Build for Resonite*; then in *Resonite SDK › Open Resonite SDK Manager* connect, untick *Convert Skybox*, *Send Current Scene*; then *Resonite 3*. Before sending a second time that way, close and reopen the SDK's connection: a reset converter reuses its IDs, and Resonite refuses them on the same connection. Leave *Realtime Mode* off.
4. **Resonite 3 - Add Basaultus systems in Resonite** (part of the one click) picks the most complete, newest copy and refuses one with parts missing. It adds:
   - Dynamic Bone Chains on the tail, horns (long slow wobble, set by *Horn wobble*) and all over his skin (real spring values, checked in a copy of Resonite's own simulation: `tools/jiggle_sim.py`)
   - **Squish anywhere:** 61 spots over his whole body give way where a hand, head or body presses, up to 13 cm on his 2.5 m, and spring back with a wobble. They work for everyone, without mods. The tail swings away instead, and the skin stays put round handles, valve and pump. *Jiggle › Squish* sets how deep
   - **Arm reach:** his arms are a third longer than yours, so your hands are stretched out from his shoulders to match, and his arms are straight when yours are. Enter *Your own height (cm)* in the setup window; *Arm reach* in the menu changes it live. His legs can straighten too (they keep the bend of digitigrade legs). His own hands press, and move other people's soft bones, where you see them
   - a **Basaultus** context menu with toggles for the horns, the breathing gear and the handles
   - **Air ›** Flat / Normal / 25–100%, with everything he wears following. The **pump** rides on his back: every push another player gives its handle adds air. The **valve** at his belly opens and closes at a touch; open, it lets the air out until he's flat. Another player's head at the valve blows him up, and the **pin** (*Air › Pin*) pops him
   - **Posture collar, hobble, leash, visor:** as in VRChat. A leash or handle that another player holds and pulls taut walks him along
   - **Command tablet** beside the control panel, opened by the same badge: the same 24 buttons as in VRChat, for other players only. Stay and Sleep hold him still (through Restrainite), Quiet turns Vinyl Voice on
   - **Bapper paws:** the paws turn towards where your hands point, but only by a third of the way, never more than about 19°, and slowly, like thick rubber. Rolling your forearm turns them along. **Your pointer and context menu come out of the paws**, so you aim with them; your dash's pointer too, with the BasaultusSenses mod
   - **The more is on you, the slower you walk:** every restraint, limb cap, restriction level and switch on the control panel takes its share (hobble 60 %, binder 25 %, paws 18 %, collar 15 %, mitts 12 %, leash 8 %, a panel switch 5 %), one on top of the other, down to an eighth of your speed. *Restraints › Restraints slow me down* turns it off. Teleporting isn't slowed. Needs the BasaultusSenses mod
   - **Basaultus: who may**, a menu item of its own that no restraint locks: *Others can control me* and *Others can tow me*
   - *Restraints › My controllers buzz when touched*
   - **Jiggle ›** Firm / Normal / Bouncy / Off, changes how he bounces live
   - **Shine ›** Soft vinyl / Vinyl / Latex / Mirror: how wet every vinyl part looks, live. He starts on **Vinyl**, which reflects like real PVC. The build gives them a glossy coat the SDK can send, and the welds and folds follow his air there too; metal parts reflect in their own colour. VRChat keeps the vinyl shader
   - **Control panel for other players:** a round padlock badge at his belt opens a floating board of 19 switches (Freeze, Slow walk, Mute, Deafen, No grabbing, No menu, Lock avatar...) and *Release all*. They work through [Restrainite](https://restrainite.github.io) on the wearer's PC, and only for what the wearer allows in its settings. Only other players can press them. *Basaultus › Restrainite › Others can control me* turns it all off, *Release all* there clears it, and Resonite's emergency respawn is never blocked
   - **Vision ›** Blindness (black, with echo rings from every sound other players make), My voice echoes too, and Printed eye view (each eye sees from its printed eye, turned 6° outward). The panel's *Blindfold* switch drives the same blindness. These need the small BasaultusSenses mod on the wearer's PC: see [ResoniteMod](ResoniteMod/README.md)
   - **Drone ›** **Null Drone latex** spreads over him from the chest, hexagon by hexagon behind an edge of light, as in VRChat (built from Resonite's own materials in three layers, so everybody sees and hears it without mods). You hear it stretch, then the lines hum to life and breathe; the rings on his horns follow his voice. *Lights* switches the lines. Mouth ring (with a dark opening, since Resonite has no stencil shaders), Drool (with physics), **Vinyl Voice** (others hear squeaks that follow how loud he speaks, instead of his voice)
   - **Limb creaks:** elbows and knees creak as they bend, louder the faster they move, for everyone to hear. *Air › Limbs creak* turns it off. Needs the BasaultusSenses mod on his PC
   - **Restraints ›** Put on arm binder / ball mitts / bapper paws. Only another player can take them off, by touching or clicking a padlock. Your Basaultus menu locks while the binder or the mitts are on; paws, collar, hobble and leash leave it open. The binder's arms have bones of their own in exactly the pose it was modelled on, so it can't stretch; your real hands are kept in a small box behind your back by avatar pose filters, and tugging there moves the whole binder a few centimetres. Mitts and paws shrink your fingers into them.
   - **Restrainite switches** (optional, for wearers with the [Restrainite](https://restrainite.github.io) mod; see *Restrainite* below): being locked in also blocks switching avatar
   - **Restriction ›** Free / 25–100%: keeps your hands in a shrinking box around a rest pose beside your hips and makes them heavier. You walk slower too, down to a third at 100%.
   - **Limb portals ›** a toggle per elbow, knee and shoulder (see *Limb portals* below)
   - **Nose squeak** when someone boops your snout
   - Re-equip the avatar afterwards so the pose filters install.

   It also resizes the avatar to *Height in Resonite (m)* (5 m by default; 0 leaves the size alone). *Resize the avatar in Resonite only* does just that. After a resize, take the avatar off and put it back on so Resonite re-measures it.

   Clicking it again replaces what it added. Every step is written to `Logs/BasaultusResonite.log`. Anything Resonite names differently from what the tool expects is skipped and logged, not guessed, so send that log along if something is missing.

**Restrainite.** Plain Resonite can't stop you switching avatar. The [Restrainite](https://restrainite.github.io) mod can, for whoever installs it themselves. With *Restrainite switches* ticked in the Basaultus window (the default), the restraints drive these restrictions on the wearer:

| While locked in | Blocked |
|---|---|
| Arm binder | Switching avatar, opening the dash |
| Ball mitts | Switching avatar, opening the dash, grabbing |
| Bapper paws | Switching avatar, grabbing |
| Collar | Switching avatar |
| Hobble | Switching avatar, running, jumping |
| Either, with *Restraints › Full lockout* on | The context menu as well |

- Install ResoniteModLoader (5.0.4 or newer) and Restrainite, then allow *Prevent Equipping Avatar*, *Prevent Opening Dash*, *Prevent Grabbing* and *Prevent Opening Context Menu* in Restrainite's settings. Only what the wearer allows there can be restricted; without the mod, nothing changes.
- The switches follow the padlocks: they turn on when a restraint locks and off when another player opens its padlock. Set *Full lockout* before locking, because your Basaultus menu locks with the restraint.
- If you set a password in Restrainite, enter the same one under *Restrainite password* and add the systems again. It's stored on the avatar where others can read it, so don't reuse a real one.
- By default Restrainite turns itself off in public worlds, and in contacts worlds that are listed.
- **Getting out without help:** Resonite's emergency respawn is never blocked (VR: hold both controllers near your head with both menu buttons and a grip held for about two seconds). Closing Resonite works too. Don't save the avatar while it's locked, or it loads locked.
- Re-equip the avatar after adding the systems, so the switches know who is wearing it.

**What needs the BasaultusSenses mod** (`ResoniteMod/`, on the wearer's PC only): the open valve letting air out, being blown up by mouth, the pin, towing, the controller buzz, limb creaks, and the *Vision* effects. An avatar alone can't add things up over time or move its wearer. Everything else works without it.

**By hand, from the port kit.** `Resonite/` holds an older snapshot (fused thighs, elbow and knee spikes; the Unity route above is the up-to-date one): `Basaultus_Pooltoy_Resonite.glb` (T-posed, Resonite-friendly bone names, inflation blend shape, horns, spikes and jiggle bones), previews and a setup guide (`Resonite/README.md`).

Custom shaders don't carry over either way, because Resonite has no custom shaders.

**Before uploading to VRChat again,** click the normal *Build / Rebuild all systems*. The Resonite descriptor that *Build for Resonite* adds isn't a VRChat component, so the VRChat SDK will warn about it or strip it; you can remove it from the avatar root.

### Limb portals

*Restraints › Portals* has a toggle for each elbow, knee and shoulder (six in all, plus the sword limbs below; on rejoin they're off). With one on:

- the limb past that spot is gone, and a smooth, polished steel cap closes the end: a rolled rim that hugs the vinyl, rounded over, with a lock printed in the middle (shackle up on the arms, forward on the legs)
- the cap never changes size. When he inflates, the vinyl next to it is held at the cap's size and balloons out from its rim; when he goes flat it stays held there too. With the cap off, the limb inflates like before.
- the handles, mitts and paws past the cut vanish with the limb, in VRChat binder sleeves too

**Robot Sword Legs** and **Robot Sword Arms** (also in *Portals*) put both knee or both elbow caps on and bolt a mechanical limb onto each:

- glossy black latex **thigh-high boots** and **upper-arm gloves** run from the cap up to just short of the hip or shoulder, with a rolled cuff and an orange trim stripe. They use the body's own skinning and inflation, so they hug the limb in every pose.
- a bolted mounting plate on the cap, a fork hinge with a cog and orange axle bolts at the real knee or elbow, and three hoses that bend across the joint
- an armoured frame with louvres, hydraulic rams along both edges and a collar, and out of the collar the sword: polished edges, saw teeth on the back, a dark groove with steel rungs and an orange line
- they follow his own silhouette: the **arms** are as thick as a forearm and end about where his fingertips were; the **legs** go back to the hock and down to a sharp point on the ground under your ankle, like his digitigrade legs
- everything below the joint rides the shin or forearm bone, so it swings exactly like the real limb. The metal never changes size.

They're separate toggles from the single-limb portals. In Resonite, they're *on* / *off* items that set the caps too.

How the cut works:

- **VRChat:** the build bakes each vertex's distance past every cut into the mesh, and the vinyl shader hides everything past an active cut, pixel by pixel. The cut is a clean plane that follows the limb, inflated or not.
- **Resonite:** *Build for Resonite* splits the body and handles at the caps, so each limb past a cut is its own piece, and the toggle hides that piece. After updating from a version that used slicing (it could cut away nearly the whole avatar), build for Resonite and send the avatar again.

The cuts are measured on the finished model in the pose he stands in (`Blender/cuts.py`): just above each joint, where the skin hardly moves with the lower limb, so nothing slides out of the cap when a knee or elbow bends.

## Performance notes

| Component | Count |
|---|---|
| Contacts | 16, plus 6 local-only ones that are active only while Blindness is on |
| Constraints | about 89 (proxy skeleton, hose, pump anchor; the 12 hose aim constraints are Unity ones that VRChat converts on load) |
| PhysBones | 12 (pecs, tail, pump handle + one per vinyl handle; untick *Handles can be grabbed* to drop 8), plus 2 for the horns and 10 for muscle jiggle |
| Audio sources | 7 |
| Skinned meshes | 3 (body, hose, handles), plus 1 for the horns |
| Particle systems | 1 (valve air) |
| Lights | 1 while Printed Eye View or Blindness is on (depth light; 2 with both on), otherwise 0 |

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
  Model/      Basaultus_Pooltoy_v3.fbx (valve mesh + MuscleInflate blend shape), Basaultus_Restraints.bytes (arm binder, ball mitts, bapper paws)
  Textures/   BaseColor, Normal (welds), Wrinkles (folds next to them, 2048), NormalResonite (both in one), Mask (R smooth, G seam, B AO), MetallicSmoothness (Standard/Poiyomi), all 4096
              Latex_*: BaseColor (alpha = how near the chest, per hexagon), Mask, Normal, Glow (distance to the lines of light), Horns; SpecularSmoothness (Resonite)
  Shaders/    Pooltoy Vinyl Squish, Vision Limit
  Sounds/     nose_squeak_1-3, limb_creak_1-5, voice_creak_1-6, voice_loop (Resonite's Vinyl Voice and the spreading latex, made from voice_creak by tools/voice_loop.py),
              drone_hum (Resonite: the drone's lights powering up, tools/drone_hum.py)
  Editor/     BasaultusSetup.cs (one-click setup), BasaultusPump.cs (pump, valve, handles), BasaultusHandleData.cs (measured
              handle surfaces), BasaultusJiggle.cs + BasaultusJiggleData.cs (horns, muscle jiggle),
              BasaultusGirdle.cs (what the arm binder hangs on), BasaultusResoniteBody.cs + BasaultusSquishBoneData.cs
              (Resonite: squish, arm reach, binder pose, vinyl voice; spots made by tools/squish_bones.py),
              BasaultusResonitePaws.cs (Resonite: stiff paws, the pointer in them, slower with every restraint),
              BasaultusDrone.cs + BasaultusDroneData.cs + BasaultusResoniteDrone.cs (latex drone skin, lights, number),
              BasaultusPumpTester.cs + BasaultusSquishTester.cs (editor-only testers)
Previews/     renders
Blender/      sources of the thighs, arm binder, ball mitts and bapper paws
tools/        the Python generators used to bake the textures, blend shape and sounds (for reference); drone_skin paints the latex drone
```

## Extra sounds

The setup adds every clip under `Assets/Basaultus/Sounds/` (subfolders included) whose name starts with `nose_squeak`, `limb_creak` or `voice_creak` to that sound's random pool. To add your own, drop them in with one of those prefixes, then click *Configure imports* and *Build / Rebuild*.

The optional ZapSplat squeak pack (`Basaultus_ZapSplat_Sounds.unitypackage`, imported into `Sounds/ZapSplat/`) isn't in this repository: ZapSplat's free license doesn't allow redistributing their sounds. If you use it, credit "Sound effects obtained from https://www.zapsplat.com" in your avatar's description.

## Troubleshooting

**The model is plain white, with no textures.** The textures were imported with *Texture Shape: Cube*, which can't go in the material's 2D slots. The shipped `.meta` files now set them to 2D, *Configure imports* forces 2D, and *Build* re-imports any texture that comes in with the wrong shape. If you still see white, select the four PNGs in `Assets/Basaultus/Textures`, set *Texture Shape* to **2D**, and click *Build / Rebuild* again.

**The avatar leans forward in game.** Unity builds humanoid animation on a reference T-pose. The model's bind pose isn't a T-pose: the hips tilt 14° forward, the neck 13°, the knees are bent 21° and the feet tip down. Unity copies every one of those bends into each animation. *Configure imports* now gives Unity a straightened T-pose as the reference (spine and neck vertical, legs straight, feet flat, arms level) without changing the model, and *Build* redoes that import step automatically if it's out of date. To check before uploading, enter Play mode with Gesture Manager or Av3Emulator: the avatar should stand upright.

**The tail points straight up after a build.** Fixed: standing the skeleton upright used the tail's rotation from the model's armature, but the build hangs the tail on the hips. Update and build again; that also straightens a tail an older build left up.

**The legs or feet get pulled back when standing still (in VRChat, not in Unity).** The model's own pose leans forward: hips tilted 14°, neck 13°, knees bent 21°. In game the avatar stands in the straightened humanoid pose instead. VRChat measures the offset from your head bone to the camera on the pose the avatar is *uploaded* in. With the leaning pose uploaded, the head IK kept pulling the head toward where it sat in that pose (forward and down), dragging the body forward over the planted feet. You see this on desktop too, because the head still follows the camera. The build now:

- measures everything on the model's own pose
- sets the view position on the eyes as they are in the standing pose (*Set view position*)
- leaves the scene skeleton standing upright, with the hips lifted so the feet are on the floor (*Stand upright in the scene*)

So in the scene the avatar now looks the way it stands in game. *Remove systems* puts the model's own pose back. Upload after building.

**Unity crashes when you click Build.** Rebuilding used to copy each newly generated mesh into the old mesh file in place. When the handle mesh changed shape between versions, Unity crashed while saving it, and every retry repeated it. The builder now replaces generated meshes with fresh files. If Unity ever closes or crashes mid-build, reopen it and open the setup window: it shows which step the build stopped at. `Logs/BasaultusBuild.log` in the project folder lists every step with timestamps (send it along if you report a problem). Crashed attempts can leave numbered `BAS_Parameters N` / `BAS_RootMenu N` files in `Assets/Basaultus/Generated`. After a successful build you can delete the numbered ones; the builder now reuses `BAS_Parameters` and `BAS_RootMenu`.

**"Unable to load the unmanaged library ... BurstCache ... error code 4551"** comes from Windows, not from this package. Windows Smart App Control (or another app-control policy) is blocking the DLLs that Unity's Burst compiler builds. Fix it either way:

- **In Unity (simplest):** *Jobs > Burst > Enable Compilation*, untick it. Everything still works; Burst code just runs as normal C# in the editor.
- **In Windows:** *Windows Security > App & browser control > Smart App Control settings > Off*. On older Windows 11 builds you can't turn it back on without resetting Windows.
