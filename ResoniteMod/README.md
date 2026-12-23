# BasaultusSenses (Resonite mod)

Two first-person effects for whoever wears Basaultus in Resonite. They need a mod because a Resonite avatar can't hear other players' voices or show each eye its own camera.

- **Blindness:** everything goes black, except rings that spread from every sound another player makes (their voice, or a sound from their avatar). Walls, floors and people light up where a ring passes over them. Louder sounds carry further: about 8 m for a whisper, 12 m for talking and 17 m for a shout. Other players' rings are blue, your own voice's are orange.
- **Printed eye view:** each of your eyes sees from the printed eye on that side of the snout. On desktop you see from the left one.

It runs only on your PC. Everything it draws is local, so nobody else sees it, and it does nothing unless you're wearing the avatar.

## Install

1. You need [ResoniteModLoader](https://github.com/resonite-modding-group/ResoniteModLoader) (the same one Restrainite uses).
2. Close Resonite and copy `BasaultusSenses.dll` into the `rml_mods` folder inside Resonite's folder.
3. Start Resonite. The avatar must have been sent with a kit version that has the *Vision* menu.

To remove it, delete the file from `rml_mods`.

## Use

*Basaultus › Vision*: **Blindness**, **My voice echoes too**, **Printed eye view**. Blindness wins if both are on. The **Blindfold** switch on the control panel lets other players turn blindness on; *Restrainite › Others can control me* and *Release all* undo that. Your own menu and the dash stay visible while you're blind.

If the effects ever hit an error they switch themselves off and show the world again; the reason is in Resonite's log (search for `BasaultusSenses`).

Settings (`rml_config/BasaultusSenses.json`, or in game with ResoniteModSettings):

| Setting | Default | What it does |
|---|---|---|
| `enabled` | true | the effects may run |
| `sound_threshold` | 0.008 | how loud a sound must be to send out a ring |
| `ring_speed` | 9 | metres per second |
| `ring_reach` | 22 | higher = sounds carry further |
| `eye_resolution` | 2048 | pixels per eye; lower it if the eye view costs too many frames |
| `eye_fov` | 110 | eye view in VR, degrees |
| `eye_fov_desktop` | 90 | eye view on desktop, top to bottom |

## Build

`BasaultusSenses.cs` is the whole mod: C# 12, compiled against Resonite's own `FrooxEngine.dll`, `Elements.Core.dll`, `Renderite.Shared.dll`, and `ResoniteModLoader.dll` and `0Harmony.dll` from the mod loader.
