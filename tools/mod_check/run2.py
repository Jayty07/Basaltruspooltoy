import glob,subprocess
D='/usr/lib/dotnet'; CSC=D+'/sdk/8.0.134/Roslyn/bincore/csc.dll'; P=sorted(glob.glob(D+'/packs/Microsoft.NETCore.App.Ref/8*/ref/net8.0'))[-1]
R=['Elements.Core','Renderite.Shared']
refs=['-r:'+f for f in glob.glob(P+'/*.dll')]+[f'-r:/tmp/mod/ref/{r}.dll' for r in R]
r=subprocess.run(['dotnet',CSC,'-nologo','-langversion:12.0','-nullable:enable','-nowarn:CS1701,CS1702,CS0649,CS0169,CS0067','-main:GearTest','-out:mg.dll']+refs+['/home/claude/basaltruspooltoy/ResoniteMod/BasaultusSenses.cs','/home/claude/basaltruspooltoy/ResoniteMod/BasaultusGear.cs','/home/claude/basaltruspooltoy/ResoniteMod/BasaultusWeight.cs','Fake.cs','GearTest.cs','/tmp/mod/g.cs'],capture_output=True,text=True); print(r.stdout.replace('/home/claude/basaltruspooltoy/ResoniteMod/','')[:3500])
open('mg.runtimeconfig.json','w').write('{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}')
import shutil
for r in R: shutil.copy(f'/tmp/mod/ref/{r}.dll','.')
