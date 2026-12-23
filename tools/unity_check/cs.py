import glob,subprocess,sys
D='/usr/lib/dotnet'; CSC=D+'/sdk/8.0.134/Roslyn/bincore/csc.dll'
FW=[f for f in glob.glob(D+'/shared/Microsoft.NETCore.App/8*/*.dll') if ('System.' in f or 'mscorlib' in f or 'netstandard' in f or 'Microsoft.Win32' in f) and 'Native' not in f]
def cs(out,src,refs=[],target='exe',extra=[]):
    r=subprocess.run(['dotnet',CSC,'-nologo','-langversion:11.0','-nostdlib','-unsafe','-nullable:disable','-nowarn:CS1701,CS1702,CS0649,CS0169,CS0414,CS0660,CS0661,CS0067,CS8632,CS0108,CS0114,CS0109,CS8981','-target:'+target,'-out:'+out]+extra+['-r:'+f for f in FW+refs]+src,capture_output=True,text=True).stdout
    if target=='exe': open(out[:-4]+'.runtimeconfig.json','w').write('{"runtimeOptions":{"tfm":"net8.0","framework":{"name":"Microsoft.NETCore.App","version":"8.0.0"}}}')
    return r
