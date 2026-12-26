# The latex drone skin

Painted by place on the body, not on the flat texture, so lines run on across the seams of the texture. In this order (paths point at the workspace they were made in):

1. `fields.py`: for every texel of the 4096 texture its place on the body, which way it faces, its panel of the pattern, and its way over the skin from the chest. Needed again whenever the model changes. (`base.py` and `rast.c` lay the model's texture out.)
2. `paint.py`: colour, shine, relief and lines of light. Helpers in `lib.py`, `tools2.py` and `tools3.py` (smoothed seams, areas with ironed-out borders, whole hexagons, stickers); `glyph.py` has the lettering, `places2.py` finds flat spots for stickers. `quick.py` shows a paint job from any side in a second, without Blender.
3. `final.py <Textures folder>`: the kit's `Basaultus_Latex_*.png`, with `horns.py` for the horns.
4. `stickers.py`, `data_cs.py`: where the number goes, as formulas -> `Editor/BasaultusDroneData.cs`. The setup window writes the number itself (`BasaultusDrone.cs`); `tools/unity_check/run.sh 1.2 numbers` runs that code and saves what it painted.

The face stays blank on purpose.

The light map stores the distance to the nearest line's edge (0.5 = the edge, 1.6 cm either way), so the shader can draw it sharp at any size.
