# new knees, start to finish (from before.npz and the committed files)
set -e; R=/home/claude/basaltruspooltoy; E=Assets/Basaultus/Editor; T=$R/Assets/Basaultus/Textures/Basaultus_
cd /home/claude/knee; python3 knee_ball.py before.npz after.npz | grep -v offset; python3 knee_install.py
cd /home/claude/bl; (python3 ao_bake.py && python3 tailz.py && python3 resample.py && python3 vinyl.py 4096 && python3 maps.py) > /tmp/bake.log 2>&1; python3 digi_fbx.py | tail -1; cp /home/claude/work/digi/Basaultus_Pooltoy_v3.fbx $R/Assets/Basaultus/Model/
cp /tmp/new_Normal.png ${T}Normal.png; cp /tmp/new_NormalFull.png ${T}NormalResonite.png; for n in Wrinkles Mask MetallicSmoothness Occlusion; do cp /tmp/new_$n.png ${T}$n.png; done
cp /home/claude/knee/BaseColor_before.png ${T}BaseColor.png; python3 /home/claude/bl/thigh_mark.py
python3 cuts.py | grep Leg | grep centre; blender -b -P mech.py > /tmp/mech.log 2>&1; python3 pack_limbs.py | tail -1; cd $R; git show HEAD:$E/BasaultusJiggleData.cs > $E/BasaultusJiggleData.cs; python3 /home/claude/bl/knee_jiggle.py; python3 tools/squish_bones.py | head -1; cd /home/claude/chk/run && python3 scene.py | tail -1
