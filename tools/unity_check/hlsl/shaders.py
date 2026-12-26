"""compiles every CGPROGRAM block of the avatar's shaders with an HLSL front end against small stand-ins for Unity's includes.
finds undeclared names, wrong types and missing braces; it isn't Unity's own compiler. python3 shaders.py [folder]"""
import re,sys,os,subprocess,glob
D=sys.argv[1] if len(sys.argv)>1 else '/home/claude/basaltruspooltoy/Assets/Basaultus/Shaders'; H=os.path.dirname(os.path.abspath(__file__)); bad=0; n=0; os.makedirs('/tmp/hl',exist_ok=True)
def inc(src,seen):
    def r(m):
        f=m.group(1)
        for d in(D,H):
            if os.path.exists(f'{d}/{f}'):
                if f in seen: return ''
                seen.add(f); return '\n'+inc(open(f'{d}/{f}').read(),seen)+'\n'
        return ''
    return re.sub(r'^[ \t]*#include\s+"([^"]+)"[^\n]*$',r,src,flags=re.M)
def dx11(s):
    # the front end knows no sampler2D: split into texture and sampler, like Unity itself does on this platform
    def decl(m):
        o=''
        for x in m.group(3).split(','): x=x.strip(); o+=f'Texture2D<float4> {x}; SamplerState sampler{x}; '
        return o
    s=re.sub(r'\b(uniform\s+)?(sampler2D(?:_float|_half)?)\s+([\w\s,]+);',decl,s)
    return '''#define tex2D(n,uv) n.Sample(sampler##n,(uv).xy)
#define tex2Dlod(n,uv) n.SampleLevel(sampler##n,(uv).xy,(uv).w)
#define tex2Dproj(n,uv) n.Sample(sampler##n,(uv).xy/(uv).w)
#define tex2Dgrad(n,uv,a,b) n.SampleGrad(sampler##n,(uv).xy,a,b)
#define tex2Dbias(n,uv) n.SampleBias(sampler##n,(uv).xy,(uv).w)
'''+s
for f in sorted(glob.glob(D+'/*.shader')):
    t=open(f).read(); common=''.join(re.findall(r'CGINCLUDE(.*?)ENDCG',t,re.S))
    for m in re.finditer(r'CGPROGRAM(.*?)ENDCG',t,re.S):
        b=m.group(1); line=t[:m.start()].count('\n')+1; keys=[[]]
        for k in re.findall(r'#pragma\s+(?:shader_feature_local|shader_feature|multi_compile_local)\s+([^\n]+)',b):
            w=[x for x in k.split() if x!='_' and set(x)!={'_'}]; keys=keys+[a+[x] for a in keys for x in w]
        for stage,ty in(('vertex','vert'),('fragment','frag')):
            e=re.search(r'#pragma\s+'+stage+r'\s+(\w+)',b)
            if not e: continue
            for ks in keys:
                src='\n'.join('#define '+k+' 1' for k in ks)+'\n'+inc('#include "UnityCG.cginc"\n'+common+b,set()); src=dx11(re.sub(r'#pragma[^\n]*','',src))
                o=f'/tmp/hl/{os.path.basename(f)[:-7]}_{line}_{ty}_{"_".join(ks)}.hlsl'; open(o,'w').write(src); r=subprocess.run(['glslangValidator','-D','-V','--target-env','vulkan1.1','-S',ty,'-e',e.group(1),'--auto-map-bindings','--auto-map-locations','-o','/tmp/hl/o.spv',o],capture_output=True,text=True); n+=1
                er=[l for l in r.stdout.splitlines() if 'ERROR' in l]
                if r.returncode: bad+=1; print(f'{os.path.basename(f)} pass at line {line} {ty} {ks}:'); L=src.splitlines(); print('   '+'\n   '.join(l.split('ERROR: ')[1][-150:]+'\n        > '+(L[int(q.group(1))-1].strip()[:150] if (q:=re.search(r':(\d+):',l)) else '') for l in er[:5]))
print(f'{n} programs, {bad} with errors')
