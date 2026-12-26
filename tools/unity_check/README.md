# Checking the build without Unity

- `chk.py` compiles `Assets/Basaultus/Editor` against the real Unity 2022.3.22f1 and VRChat SDK libraries (copied from a machine that has them; they aren't in this repository).
- `refs.cs` lists every Unity and VRChat member the code uses, `gen.cs` writes stand-ins with the same signatures, `Hand.cs` has the parts that do real work in memory. `scene.py` exports the model as Unity imports it.
- `run.sh` then runs the whole *Build / Rebuild* on it. With `sim`, `Sim.cs` and `AirSim.cs` play the FX controller frame by frame, for the wearer and for another player at once, and press every button. `dumplook.py` renders the result in Blender.

- With `resonite resotest`, `ResoSim.cs` builds for Resonite, answers as ResoniteLink with the component definitions of the real `FrooxEngine.dll`, checks every member and reference, then plays the drivers and presses every button. `BodySim.cs` follows it with real positions: the binder tugged at, arm reach for a 1.80 m wearer, and every squish spot pressed (skin unchanged in any pose, no open seams). `PawSim.cs` turns the wrists every which way in the bapper paws, follows the pointer, and adds up what slows him down.

It can't show what only the game does: PhysBones, contacts' exact reach, shaders, OSC.
