"""where the setup window writes the drone's number: for every place a formula from texture pixels to centimetres on the sticker -> C#"""
from tools3 import *; import json; from places2 import spot
ST=json.load(open('/tmp/df/stickers.json')); yx=np.argwhere(on).astype(np.float64); I_=np.full((S,S),-1,np.int64); I_[on]=np.arange(len(P)); pan=np.zeros((S,S),np.uint8); pan[on]=panel
out=[]; BOX={'number chest':(9.6,6.6),'number thigh L':(10.4,7.3),'number thigh R':(10.4,7.3),'number arm':(9.0,6.1)}; H_={'number chest':9.5,'number thigh L':11.,'number thigh R':11.,'number arm':8.5}
for nm,s in ST.items():
    if s['kind']!='number': continue
    i,a,b=decal(np.array(s['at']),np.array(s['n']),s['up'],s['r']+4,s['panels']); b=b-s['y0']; W,Hh=BOX[nm]; m=(np.abs(a)<W+.8)&(np.abs(b)<Hh+.8); i,a,b=i[m],a[m],b[m]; py,px=yx[i].T; cx,cy=px.mean(),py.mean(); sc=100.; X=(px-cx)/sc; Y=(py-cy)/sc
    T=[X**p*Y**q for p in range(5) for q in range(5-p)]; A=np.stack(T,1); ka,*_=np.linalg.lstsq(A,a,rcond=None); kb,*_=np.linalg.lstsq(A,b,rcond=None); ea=np.abs(A@ka-a); eb=np.abs(A@kb-b)
    x0,x1,y0,y1=int(px.min())-2,int(px.max())+3,int(py.min())-2,int(py.max())+3; gy,gx=np.mgrid[y0:y1,x0:x1]; X=(gx-cx)/sc; Y=(gy-cy)/sc; A=np.stack([X**p*Y**q for p in range(5) for q in range(5-p)],-1); fa=A@ka; fb=A@kb; ins=(np.abs(fa)<W)&(np.abs(fb)<Hh); good=np.isin(pan[y0:y1,x0:x1],s['panels'])
    print(nm,'texels',len(i),'box',x1-x0,y1-y0,'off by at most %.3f / %.3f cm, 99 %% %.3f'%(ea.max(),eb.max(),np.quantile(np.maximum(ea,eb),.99)),'| inside the box %d texels, on another piece or bare %d'%(ins.sum(),(ins&~good).sum()))
    out.append((nm,x0,y0,x1,y1,cx,cy,W,Hh,H_[nm],ka,kb))
f=lambda v:', '.join(f'{x:.6g}f' for x in v)
open('/tmp/df/stickers.cs.txt','w').write('\n'.join(f'            new NumberPlace {{ name = "{n}", x0 = {a}, y0 = {b}, x1 = {c}, y1 = {d}, cx = {cx:.3f}f, cy = {cy:.3f}f, halfWidth = {W}f, halfHeight = {Hh}f, letter = {h}f,\n                a = new[] {{ {f(ka)} }},\n                b = new[] {{ {f(kb)} }} }},' for n,a,b,c,d,cx,cy,W,Hh,h,ka,kb in out)); print(open('/tmp/df/stickers.cs.txt').read()[:600])
