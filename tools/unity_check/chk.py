"""Compiles Assets/Basaultus/Editor against his real Unity 2022.3.22f1 + VRChat SDK libraries (nothing is run)."""
import glob,subprocess,re,sys
D='/usr/lib/dotnet'; CSC=D+'/sdk/8.0.134/Roslyn/bincore/csc.dll'
refs=[f for f in glob.glob(D+'/shared/Microsoft.NETCore.App/8*/*.dll') if ('System.' in f or 'mscorlib' in f or 'netstandard' in f) and 'Native' not in f]
U=[f for f in glob.glob('/mnt/user-data/uploads/**/*.dll',recursive=True) if re.search(r'/(Unity(Engine|Editor)\.[\w.]*|VRC[\w.]*)\.dll$',f) and '/Resonite' not in f]
seen={}; [seen.setdefault(f.split('/')[-1],f) for f in U]
src=sorted(glob.glob('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/*.cs'))+sys.argv[1:]
r=subprocess.run(['dotnet',CSC,'-nologo','-langversion:9.0','-nostdlib','-target:library','-define:UNITY_EDITOR;UNITY_2022_3_OR_NEWER;UNITY_2019_4_OR_NEWER','-nowarn:CS1701,CS1702','-out:ed.dll']+['-r:'+f for f in refs+list(seen.values())]+src,capture_output=True,text=True).stdout
L=[l.replace('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/','') for l in r.splitlines()]; E=[l for l in L if ' error ' in l]; print(len(seen),'libs',len(E),'errors',len(L)-len(E),'warnings')
print('\n'.join(l[:260] for l in E[:60])); print('\n'.join(l[:200] for l in L if 'warning' in l and 'CS1685' not in l)[:1500])
