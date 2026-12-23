"""Textures/Basaultus_Visor.png: what the drone visor can show, 4 x 4 cells of 512 (row by row from the top): 0 standing by, 1-8 the tablet's commands in the
order of TabletButtons in Editor/BasaultusTablet.cs, 9 no air. Cells are drawn wide (650 x 512) and squeezed, because each screen is 15.1 x 11.9 cm."""
import os, numpy as np, cv2, math
from PIL import Image, ImageDraw, ImageFont
W,H=650,512; S=2; OR=(255,122,28); PALE=(255,214,170)
F='/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf'
for c in ('Orbitron','Oxanium','ChakraPetch','Rajdhani'):
    import glob; g=[f for f in glob.glob('/usr/share/fonts/truetype/google-fonts/*') if c.lower() in os.path.basename(f).lower() and ('bold' in f.lower() or 'wght' in f.lower())]
    if g: F=g[0]; break
def cell(word,icon,small=None):
    im=Image.new('RGB',(W*S,H*S),(0,0,0)); d=ImageDraw.Draw(im); s=lambda *a:[v*S for v in a]; cx=W/2
    def T(y,t,px,fill):
        f=ImageFont.truetype(F,px*S)
        try: f.set_variation_by_axes([800])
        except Exception: pass
        while d.textlength(t,font=f)>(W-110)*S: px-=3; f=ImageFont.truetype(F,px*S)
        d.text((cx*S,y*S),t,font=f,fill=fill,anchor='mm')
    # corner brackets
    for sx in(0,1):
        for sy in(0,1):
            x=34 if sx==0 else W-34; y=34 if sy==0 else H-34; ex=x+(70 if sx==0 else -70); ey=y+(52 if sy==0 else -52); d.line(s(ex,y,x,y,x,ey),fill=tuple(int(v*.55) for v in OR),width=7*S,joint='curve')
    icon(d,s,cx,178); T(372,word,104,PALE)
    if small: T(448,small,34,OR)
    a=np.array(im)[...,::-1]; a=cv2.resize(a,(W,H),interpolation=cv2.INTER_AREA).astype(np.float32); glow=cv2.GaussianBlur(a,(0,0),13)*.85+cv2.GaussianBlur(a,(0,0),4)*.35; a=a+glow; a*=np.minimum(1,255/np.maximum(a.max(2),1))[...,None]          # brighter, but still orange
    return cv2.resize(a,(512,512),interpolation=cv2.INTER_AREA)
P=lambda s,cx,cy,pts:[tuple(s(cx+x,cy+y)) for x,y in pts]; w=22*S
def chev(d,s,cx,cy,dx,dy,c=OR): d.line(sum((list(p) for p in P(s,cx,cy,[(-58*dy-30*dx,-58*dx+ -30*dy)if 0 else (dx*-34+dy*-62,dy*-34+dx*-62),(dx*34,dy*34),(dx*-34+dy*62,dy*-34+dx*62)])),[]),fill=c,width=w,joint='curve')
def stand(d,s,x,y): [chev(d,s,x,y+k,0,-1) for k in(-46,14,74)]
def kneel(d,s,x,y): [chev(d,s,x,y+k,0,1) for k in(-60,0,60)]
def follow(d,s,x,y): [chev(d,s,x+k,y+4,1,0) for k in(-78,0,78)]
def stay(d,s,x,y):
    q=[(92*math.cos(math.radians(22.5+45*i)),92*math.sin(math.radians(22.5+45*i))) for i in range(8)]; d.polygon(P(s,x,y,q),fill=OR); [d.rounded_rectangle(s(x+a-13,y-42,x+a+13,y+42),6*S,fill=(0,0,0)) for a in(-24,24)]
def horn(d,s,x,y): d.polygon(P(s,x-52,y,[(-46,-30),(-10,-30),(40,-74),(40,74),(-10,30),(-46,30)]),fill=OR)
def quiet(d,s,x,y): horn(d,s,x,y); d.line(s(x+34,y-38,x+110,y+38),fill=OR,width=w); d.line(s(x+110,y-38,x+34,y+38),fill=OR,width=w)
def speak(d,s,x,y): horn(d,s,x,y); [d.arc(s(x-24-r,y-r,x-24+r,y+r),-48,48,fill=OR,width=17*S) for r in(58,94,130)]
def sleep(d,s,x,y):
    f=lambda p:ImageFont.truetype(F,p*S)
    for t,p,dx,dy in(('Z',130,-62,30),('Z',92,34,-10),('Z',62,104,-50)): d.text(s(x+dx,y+dy),t,font=f(p),fill=OR,anchor='mm')
def good(d,s,x,y):
    q=[]; 
    for i in range(80): t=2*math.pi*i/80; q.append((5.6*16*math.sin(t)**3,-5.6*(13*math.cos(t)-5*math.cos(2*t)-2*math.cos(3*t)-math.cos(4*t))))
    d.polygon(P(s,x,y,q),fill=OR)
def idle(d,s,x,y):
    [d.arc(s(x-r*1.5,y-r,x+r*1.5,y+r),a,a+68,fill=OR,width=13*S) for r in(104,) for a in(146,-34)]; d.ellipse(s(x-54,y-54,x+54,y+54),outline=OR,width=15*S); d.ellipse(s(x-19,y-19,x+19,y+19),fill=PALE)
def noair(d,s,x,y): d.rounded_rectangle(s(x-120,y-52,x+100,y+52),18*S,outline=OR,width=13*S); d.rectangle(s(x+106,y-24,x+124,y+24),fill=OR); d.rounded_rectangle(s(x-100,y-32,x-74,y+32),6*S,fill=(255,60,30))
C=[('BASAULTUS',idle,'STANDING BY'),('STAND',stand),('KNEEL',kneel),('FOLLOW',follow),('STAY',stay,'WALKING LOCKED'),('QUIET',quiet,'VINYL VOICE'),('SPEAK',speak),('SLEEP',sleep,'SENSORS OFF'),('GOOD DRONE',good),('NO AIR',noair,'PLEASE PUMP')]
A=np.zeros((2048,2048,3),np.float32)
for i,c in enumerate(C): y,x=i//4*512,i%4*512; A[y:y+512,x:x+512]=cell(*c)
o=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../Assets/Basaultus/Textures/Basaultus_Visor.png'); a8=np.clip(A,0,255).astype(np.uint8); al=np.clip(a8.max(2).astype(np.int32)+205,0,255).astype(np.uint8)          # Resonite shows it as dark see-through glass
cv2.imwrite(o,np.dstack([a8,al])); print(F,os.path.getsize(o)//1024,'KB'); cv2.imwrite('/tmp/visor.png',cv2.resize(a8[:1536],(1300,768)))
