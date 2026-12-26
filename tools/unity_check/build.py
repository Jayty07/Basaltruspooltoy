from cs import cs; import glob,sys
r=cs('eds.dll',['Gen.cs','Hand.cs','Pics.cs']+sys.argv[1:]+sorted(glob.glob('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/*.cs')),target='exe' if len(sys.argv)>1 else 'library',extra=['-define:UNITY_EDITOR;UNITY_2022_3_OR_NEWER']+(['-main:Basaultus.Pooltoy.BasaultusBuilder'] if 0 else []))
L=[l for l in r.splitlines() if ' error ' in l]; print(len(L),'errors'); print('\n'.join(l.replace('/home/claude/basaltruspooltoy/Assets/Basaultus/Editor/','')[:230] for l in L[:40])); sys.exit(len(L)>0)
