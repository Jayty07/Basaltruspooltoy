# BasaultusSenses (Resonite mod)

What Basaultus needs a program for in Resonite, for whoever wears him: an avatar alone can't add things up over time, move its wearer, hear other players' voices or show each eye its own camera.

**Seen and heard by everybody**

- **Valve:** while it's open the air goes out, 12 seconds from full to normal and 7 more until he's flat, with a hiss.
- **By mouth:** another player's head at the valve blows him up, a puff every 0.8 seconds.
- **Pin:** pops him when somebody holds it and pricks him.
- **Towing:** another player holding the leash or a vinyl handle pulls him along once it's taut. Walls still stop him; falling and jumping stay his own.
- **Limb creaks:** elbows and knees creak like stretched vinyl as they bend, louder and higher the faster he moves. Walking about with still limbs is silent.
- **Slower:** the more restraints and restrictions are on him, the slower he walks. Each leaves him a share of his speed (the avatar carries the numbers), multiplied, down to an eighth. *Restraints › Restraints slow me down* turns it off.

**Only for the wearer**

- **Touch:** in VR, the controller on that side buzzes when another player's hand presses into him.
- **Pointer in the paws:** with the bapper paws on, the dash's pointer comes out of the stiff paw like the one in the world does.

- **Blindness:** everything goes black, except rings that spread from every sound another player makes (their voice, or a sound from their avatar). Walls, floors and people light up where a ring passes over them. Louder sounds carry further: about 8 m for a whisper, 12 m for talking and 17 m for a shout. Other players' rings are blue, your own voice's are orange.
- **Printed eye view:** each of your eyes sees from the printed eye on that side of the snout, turned a little outward. On desktop you see from the left one.

It runs only on your PC and does nothing unless you're wearing the avatar. What the two effects draw is local, so nobody else sees it.

## Install

1. You need [ResoniteModLoader](https://github.com/resonite-modding-group/ResoniteModLoader) (the same one Restrainite uses).
2. Close Resonite and copy `BasaultusSenses.dll` into the `rml_mods` folder inside Resonite's folder.
3. Start Resonite. The avatar must have been sent with a kit version that has the *Vision* menu.

To remove it, delete the file from `rml_mods`.

## Use

*Basaultus › Vision*: **Blindness**, **My voice echoes too**, **Printed eye view**. Blindness wins if both are on. The **Blindfold** switch on the control panel lets other players turn blindness on; *Basaultus: who may › Others can control me* and *Release all* undo that. Your own menu and the dash stay visible while you're blind.

If the effects ever hit an error they switch themselves off and show the world again; the reason is in Resonite's log (search for `BasaultusSenses`).

Settings (`rml_config/BasaultusSenses.json`, or in game with ResoniteModSettings):

| Setting | Default | What it does |
|---|---|---|
| `enabled` | true | the effects may run |
| `gear` | true | valve, mouth, pin, towing, touch and limb creaks may run |
| `slower` | true | restraints slow him down |
| `slowest` | 0.12 | how slow they can make him all together (0.12 = an eighth of his speed) |
| `sound_threshold` | 0.008 | how loud a sound must be to send out a ring |
| `ring_speed` | 9 | metres per second |
| `ring_reach` | 22 | higher = sounds carry further |
| `eye_resolution` | 2048 | pixels per eye; lower it if the eye view costs too many frames |
| `eye_fov` | 110 | eye view in VR, degrees |
| `eye_outward` | 6 | eye view in VR: degrees each eye is turned outward (0 = straight ahead, up to 25). More shows more to the sides but is harder on your own eyes |
| `eye_fov_desktop` | 90 | eye view on desktop, top to bottom |

## Build

`BasaultusSenses.cs` (the mod and its two effects), `BasaultusGear.cs` (air, towing, touch, creaks) and `BasaultusWeight.cs` (slower, pointer in the paws): C# 12, compiled against Resonite's own `FrooxEngine.dll`, `Elements.Core.dll`, `Renderite.Shared.dll`, and `ResoniteModLoader.dll` and `0Harmony.dll` from the mod loader.

`tools/mod_check/` runs them in a small stand-in for the engine.
