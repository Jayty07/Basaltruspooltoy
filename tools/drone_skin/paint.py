"""the latex drone skin: colour, shine, relief and light lines, painted by place on the body -> /tmp/df/paint.npz, decals.json"""
from tools3 import *; import json
g255=lambda *c:np.array(c,np.float32)/255
BLACK,GRAPH,GROOVE,TAPE,CELL,PRINT,CLAW=g255(13,13,15),g255(50,51,58),g255(20,20,23),g255(27,27,31),g255(44,45,51),g255(158,160,168),g255(62,63,70)
n_=len(P); col=np.tile(BLACK,(n_,1)); smo=np.full(n_,.965,np.float32); h=np.zeros(n_,np.float32); glow=np.full(n_,-9.,np.float32); x,y,z=P.T; ax=np.abs(x); rng=np.random.default_rng(7)
def put(w,c,s=None):
    """lay a colour (and its shine) over the paint, w = 0..1"""
    global col,smo
    col+=(c-col)*w[:,None]
    if s is not None: smo+=(s-smo)*w
def light(d):
    global glow; glow=np.maximum(glow,d)
isp=lambda *k:np.isin(panel,k); isf=lambda *k:np.isin(Lf,k); Cf=(Vk[Kf]).mean(1)
# ---- where the stickers go: number (redrawn by the setup window), emblem, print
STICK={}; free=np.full(n_,99.,np.float32); lights=[]; prints=[]
def sticker(nm,c,d,u,r,panels,f,kind,y0=0.):
    p,n=spot(c,d); STICK[nm]=dict(at=p.tolist(),n=n.tolist(),up=list(u),r=r,panels=panels,kind=kind,y0=y0); i,a,b=decal(p,n,u,r,panels); s=f(a,b-y0); (prints if kind=='print' else lights).append((nm,i,s)); free[i]=np.minimum(free[i],-s)
NUM='07'
sticker('emblem chest',(27,178,10),(0,0,1),(0,1,0),13,[5],lambda a,b:emblem(a,b,6.),'light',1.); sticker('name chest',(27,178,10),(0,0,1),(0,1,0),13,[5],lambda a,b:field('NULL DRONE',a,b,1.7),'print',-8.6)
sticker('number chest',(-27,178,10),(0,0,1),(0,1,0),13,[6],lambda a,b:field(NUM,a,b,9.5),'number',1.); sticker('unit chest',(-27,178,10),(0,0,1),(0,1,0),13,[6],lambda a,b:field('BASAULTUS',a,b,1.7),'print',-8.6)
sticker('number thigh L',(38,110,-9),(1,.05,-.25),(0,1,0),16,[14],lambda a,b:field(NUM,a,b,11.),'number'); sticker('number thigh R',(-38,110,-9),(-1,.05,-.25),(0,1,0),16,[24],lambda a,b:field(NUM,a,b,11.),'number')
sticker('emblem arm',(82,195,-2),(0,.55,1),(0,1,0),14,[12],lambda a,b:emblem(a,b,5.2),'light'); sticker('number arm',(-82,195,-2),(0,.55,1),(0,1,0),14,[22],lambda a,b:field(NUM,a,b,8.5),'number')
for s_ in(1,-1): sticker('name tail '+'RL'[s_>0],(0,120,-112.5),(s_,.50,0),(0,1,0),30,[10],lambda a,b:field('BASAULTUS',a,b,6.),'print')
# ---- flat glued seams: a tape over every join of the pattern
d=seams([0,1,10,11,12,16,17,18,19,20,24,25,26,27,28,29,30,31,32,14,15,22,23,13,21]+list(range(2,10))+[70,72,73,75,76],3.); w=1-smooth(.80,.95,d); put(w,TAPE,.90); h+=.085*w; say('seam tapes')
# ---- satin panels with a hexagon grid
grid,gid,gn=cells(3.0,list(range(1,32))); soft=np.full(n_,-9.,np.float32); label=(z<-88.5)&(z>-137)
def nospecks(m,least=6000):
    im=np.zeros((S,S),np.uint8); im[on]=m; k,l,st,_=cv2.connectedComponentsWithStats(im); return (st[:,4]>=least)[l[on]]&m
orange=area(nospecks((cls==1)&~isp(8,9,32,33)&~((y>205)&isp(1,2,3,4))),list(range(1,31)),.9)
soft=np.maximum(soft,np.where(isp(5,6,10,11,12,13,22,23)&~label,orange,-9.))                      # chevron, tail and arm bands (one tail section stays black for the name)
soft=np.maximum(soft,np.where(isp(5,6),-9.,zone(isf(7)&(Cf[:,1]>120))-.4))                        # belly
soft=np.maximum(soft,np.where(isp(11),19-ax,-9.).clip(-9,6))                                       # strip under the tail
soft=np.maximum(soft,zone(isf(17,27),10)-.5); soft=np.maximum(soft,zone(isf(20,30),16)-.6); say('satin panels')      # palms and soles
sw=smooth(-.10,.10,soft); put(sw,GRAPH,.60); gr=(1-smooth(.09,.20,grid))*sw; put(gr,GROOVE,.5); h+=.03*sw-.05*gr; put((1-smooth(.12,.28,np.abs(soft)))*(soft>-1)*.8,GROOVE)
# the insides of the thighs: a field of the same hexagons that breaks up towards its edges
want=np.where(isp(15,25),smooth(52,76,y)*(1-smooth(98,124,y))*smooth(-24,2,z)*1.15,0.); pc,_=percell(gid,gn,want); w=np.where((gid>=0)&(pc>rng.random(gn))[gid]&(want>0),1.,0.)*smooth(.12,.24,grid)*(1-sw); put(w,GRAPH,.60); h+=.045*w
# ---- single hexagons that thin out over the black
big,bid,bn=cells(5.2,[1,2,3,4,5,6,10,12,13,14,22,23,24]); pr=np.zeros(n_,np.float32)
pr=np.where(isp(14,24),.62*np.exp(-np.maximum(np.abs(y-88)-6,0)/13.)*(ax>38),pr); pr=np.where(isp(12,13,22,23),.55*np.exp(-np.abs(ax-97)/9.),pr); pr=np.where(isp(5,6),.5*smooth(34,52,ax)*(y<197),pr)
pr=np.where(isp(2,4),.45*np.exp(-np.maximum(np.abs(y-165)-6,0)/12.)*(ax>14),pr); pr=np.where(isp(10),.30*(ax>16)*np.exp(-((z+60)/60.)**2),pr)
q,c=percell(bid,bn,pr); bad,_=percell(bid,bn,((soft>-.5)|(d<1.2)|(free<2.2)).astype(np.float32)); w=np.where((bid>=0)&((q>rng.random(bn))&(bad<.01)&(c>.80*np.median(c[c>0])))[bid],smooth(.22,.40,big),0.); put(w*.95,CELL,.66); h+=.045*w; say('hexagons')
# ---- claws
cz=np.maximum(np.maximum(zone(isf(21),6),zone(isf(31),6)),np.where(isp(18,19,28,29,20,30),area((cls==2),[18,19,28,29],.5),-9.)); put(smooth(-.12,.12,cz),CLAW,.93)
# ---- light lines
light(.50-seams([0,1],2.)); light(.46-seams(list(range(3,10)),2.)); light(np.minimum(.50-seams([16,24],2.),-.7-cz)); light(.46-seams([15,23],2.)); light(.50-seams([13,21],2.)); light(.46-seams([77,78],2.,1.2)); light(.46-seams([27],2.)); light(.42-seams([72,75],2.)); light(np.where(isp(5,6),.42-np.abs(orange),-9.))
va=np.array((7.,143.,37.6),np.float32); vd=np.linalg.norm(P-va,axis=1); vm=(vd<9)&isp(5,6,7); put(np.where(vm,1-smooth(5.6,5.75,vd),0).astype(np.float32),BLACK,.965); light(np.where(vm,.30-np.abs(vd-4.9),-9.)); say('light lines')
for nm,i,s in prints: w=np.zeros(n_,np.float32); w[i]=smooth(-.04,.04,s); put(w,PRINT,.75)
base=None
# ---- the face: a grin of light
_yx=np.argwhere(on)
def spline(p,k=12):
    p=np.array(p,float); q=np.concatenate([2*p[:1]-p[1:2],p,2*p[-1:]-p[-2:-1]]); o=[]
    for i in range(1,len(q)-2):
        for t in np.arange(k)/k: a,b,c,e=q[i-1],q[i],q[i+1],q[i+2]; o.append(.5*(2*b+(c-a)*t+(2*a-5*b+4*c-e)*t*t+(3*b-a-3*c+e)*t**3))
    return [tuple(v) for v in o]+[tuple(p[-1])]
exec(open('/home/claude/drone/face.py').read())          # FACE: the drawn eyes and teeth, traced in texture pixels
head=np.flatnonzero((y>205)&isp(8,9)&(z>8)); ty,tx=_yx[head].T.astype(np.float32); half={'A':(tx>1200)&(tx<1660)&(ty>1500)&(ty<2040),'B':(tx>2250)&(tx<2860)&(ty>1190)&(ty<1720)}
for k,f in FACE.items():
    s=head[half[k]]; X,Y=tx[half[k]],ty[half[k]]; dist=lambda p:poly(X,Y,p)/11.
    g=np.maximum(.24-dist(f['teeth']),.30-np.minimum(dist(spline(f['top'])),dist(spline(f['low'])))); e=spline(f['eye'])+[f['eye'][0]]
    inside=cv2.fillPoly(np.zeros((S,S),np.uint8),[np.round(np.array(e)*8).astype(np.int32)],1,shift=3)[Y.astype(int),X.astype(int)]>0; de=np.where(inside,1,-1)*dist(e)
    cx,cy,ra,rb,an=f['pupil']; c_,s_=np.cos(an),np.sin(an); u_=(X-cx)*c_+(Y-cy)*s_; v_=-(X-cx)*s_+(Y-cy)*c_; g=np.maximum(g,np.minimum(de-.05,(np.hypot(u_/ra,v_/rb)-1)*rb/11.)); glow[s]=np.maximum(glow[s],g)
for nm,i,s in lights:
    if STICK[nm]['kind']=='light': glow[i]=np.maximum(glow[i],s)
plain=glow.copy()                                        # without the number: the setup window writes that
for nm,i,s in lights:
    if STICK[nm]['kind']=='number': glow[i]=np.maximum(glow[i],s)
say('face and stickers')
np.savez('/tmp/df/paint.npz',col=col,smo=smo.clip(0,1),h=h,glow=glow,plain=plain); json.dump(STICK,open('/tmp/df/stickers.json','w'),indent=1); say('done')
