import glob,subprocess
D='/usr/lib/dotnet'; CSC=D+'/sdk/8.0.134/Roslyn/bincore/csc.dll'; P=sorted(glob.glob(D+'/packs/Microsoft.NETCore.App.Ref/8*/ref/net8.0'))[-1]
refs=['-r:'+f for f in glob.glob(P+'/*.dll')]+['-r:'+f for f in glob.glob('/tmp/mod/ref/*.dll')]
r=subprocess.run(['dotnet',CSC,'-nologo','-langversion:12.0','-nullable:enable','-optimize+','-deterministic','-debug-','-target:library','-out:/tmp/mod/BasaultusSenses.dll','-nowarn:CS1701,CS1702']+refs+['/home/claude/basaltruspooltoy/ResoniteMod/BasaultusSenses.cs','/home/claude/basaltruspooltoy/ResoniteMod/BasaultusGear.cs','/home/claude/basaltruspooltoy/ResoniteMod/BasaultusWeight.cs','/tmp/mod/g.cs'],capture_output=True,text=True); print(r.stdout.replace('/home/claude/basaltruspooltoy/ResoniteMod/','')[:5000],r.stderr[:500])
