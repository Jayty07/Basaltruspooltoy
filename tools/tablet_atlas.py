"""Textures/Basaultus_Tablet.png: the command tablet. Buttons in the order of TabletButtons in Editor/BasaultusTablet.cs: row by row, 8 cells a row, each
button's unlit look then its lit look. Laid out like Basaultus_Panel.png (panel_atlas.py), one row more."""
import os, numpy as np
from PIL import Image, ImageDraw, ImageFont
CMD,SET,TOG,ALL,SUIT=range(5)
B=[('Stand',CMD),('Kneel',CMD),('Follow',CMD),('Stay',CMD),('Quiet',CMD),('Speak',CMD),('Sleep',CMD),('Good drone',CMD),('Limbs free',SET),('Limbs half',SET),('Limbs stiff',SET),('Lock menu',TOG),
   ('Arm binder',TOG),('Ball mitts',TOG),('Bapper paws',TOG),('Collar',TOG),('Hobble',TOG),('Leash',TOG),('Blindfold',TOG),('No voice',TOG),
   ('Drone latex',SUIT),('Visor',SUIT),('Breathing gear',SUIT),('RELEASE ALL',ALL)]
S=2; W=2048; im=Image.new('RGBA',(W*S,W*S),(0,0,0,0)); d=ImageDraw.Draw(im)
def font(px): return ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',int(px*S))
def rr(x0,y0,x1,y1,r,**k): d.rounded_rectangle([x0*S,y0*S,x1*S,y1*S],r*S,**{a:(int(b*S) if a=='width' else b) for a,b in k.items()})
def text(cx,cy,t,px,fill):
    f=font(px)
    while d.textlength(t,font=f)/S>212 and px>18: px-=1; f=font(px)
    d.text((cx*S,cy*S),t,font=f,fill=fill,anchor='mm')
OR=(243,108,20,255); DK=(24,22,24,255)
LOOK={CMD:((94,46,20),(214,112,48)),SET:((44,50,60),(118,132,150)),TOG:((58,54,56),(120,112,114)),ALL:((38,150,72),(150,240,170)),SUIT:((18,18,20),(170,84,36))}
for i,(t,k) in enumerate(B):
    for lit in(0,1):
        c=i*2+lit; x,y=(c%8)*256,(c//8)*128; base,edge=LOOK[k]
        if lit: base,edge=((120,235,150),(220,255,230)) if k==ALL else ((243,108,20),(255,206,160))
        rr(x+5,y+5,x+251,y+123,22,fill=base+(255,),outline=edge+(255,),width=4); rr(x+14,y+11,x+242,y+40,14,fill=tuple(min(255,v+22) for v in base)+(255,))
        tc=(20,14,10,255) if lit else (255,255,255,255); sub={CMD:('say it','NOW'),SET:('set','SET'),TOG:('off','ON'),SUIT:('off','ON'),ALL:(None,None)}[k][lit]
        text(x+128,y+(58 if sub else 66),t,31 if sub else 34,tc)
        if sub: text(x+128,y+98,sub,20,tc if lit else (214,200,192,255))
x,y=0,768; rr(x+4,y+4,x+1148,y+1039,54,fill=(20,18,20,240),outline=OR,width=9); d.text(((x+576)*S,(y+66)*S),'COMMAND BASAULTUS',font=font(58),fill=OR,anchor='mm'); d.text(((x+576)*S,(y+118)*S),'touch a button with your index finger',font=font(26),fill=(205,198,200,255),anchor='mm')
# the badge: a valve cap with command chevrons
x,y=1280,830; d.ellipse([(x+6)*S,(y+6)*S,(x+506)*S,(y+506)*S],fill=OR,outline=DK,width=16*S); d.ellipse([(x+58)*S,(y+58)*S,(x+454)*S,(y+454)*S],fill=DK)
for k in(-70,0,70): d.line([((x+256+a)*S,(y+262+b+k)*S) for a,b in((-104,44),(0,-34),(104,44))],fill=(255,255,255,255) if k==0 else OR,width=34*S,joint='curve')
a=np.array(im.resize((W,W),Image.LANCZOS)); a[a[...,3]==0,:3]=(24,22,24); out=Image.fromarray(a)
o=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../Assets/Basaultus/Textures/Basaultus_Tablet.png'); out.save(o); print(os.path.getsize(o)//1024,'KB')
bg=Image.new('RGBA',(W,W),(90,120,150,255)); bg.alpha_composite(out); bg.convert('RGB').resize((1024,1024)).crop((0,0,1024,930)).save('/tmp/tablet.png')
