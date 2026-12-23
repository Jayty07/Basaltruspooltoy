"""Textures/Basaultus_Panel.png: the Restrainite control panel other players use on the avatar in Resonite. Cells match PanelButtons in
Editor/BasaultusResonitePanel.cs (same order): row by row, 8 cells a row, each button's unlit look then its lit look."""
import sys, os
from PIL import Image, ImageDraw, ImageFont
B=["Freeze","Slow walk","No running","No jumping","No crouching","No turning","Mute","Quiet voice","Deafen","Muffle","No grabbing","No tools","No lasers","No touching","No menu","No dash","Lock avatar","Lock world","Blindfold","RELEASE ALL"]
S=2; W=2048; im=Image.new('RGBA',(W*S,W*S),(0,0,0,0)); d=ImageDraw.Draw(im)
def font(px): return ImageFont.truetype('/usr/share/fonts/truetype/dejavu/DejaVuSans-Bold.ttf',int(px*S))
def rr(x0,y0,x1,y1,r,**k): d.rounded_rectangle([x0*S,y0*S,x1*S,y1*S],r*S,**{a:(int(b*S) if a=='width' else b) for a,b in k.items()})
def text(cx,cy,t,px,fill):
    f=font(px); w=d.textlength(t,font=f)/S
    while w>212 and px>18: px-=1; f=font(px); w=d.textlength(t,font=f)/S
    d.text((cx*S,cy*S),t,font=f,fill=fill,anchor='mm')
OR=(243,108,20,255); DK=(24,22,24,255)
for i,t in enumerate(B):
    for lit in(0,1):
        k=i*2+lit; x,y=(k%8)*256,(k//8)*128; rel=t=='RELEASE ALL'
        base=(38,150,72,255) if rel else OR if lit else (58,54,56,255); edge=(150,240,170,255) if rel else (255,206,160,255) if lit else (120,112,114,255)
        if rel and lit: base=(120,235,150,255)
        rr(x+5,y+5,x+251,y+123,22,fill=base,outline=edge,width=4); rr(x+14,y+11,x+242,y+40,14,fill=tuple(min(255,c+22) for c in base[:3])+(255,))     # a soft vinyl highlight along the top
        tc=(255,255,255,255) if not lit else (20,14,10,255); text(x+128,y+(66 if rel else 58),t,34 if rel else 31,tc)
        if not rel:
            text(x+128,y+98,'ON' if lit else 'off',20,tc if lit else (190,182,184,255))
# the board
x,y=0,640; rr(x+4,y+4,x+1148,y+904,54,fill=(20,18,20,238),outline=OR,width=9); d.text(((x+576)*S,(y+66)*S),'CONTROL BASAULTUS',font=font(58),fill=OR,anchor='mm'); d.text(((x+576)*S,(y+118)*S),'click a switch to use it on him',font=font(26),fill=(205,198,200,255),anchor='mm')
# the badge: a valve cap with a padlock
x,y=1280,700; d.ellipse([(x+6)*S,(y+6)*S,(x+506)*S,(y+506)*S],fill=OR,outline=DK,width=16*S); d.ellipse([(x+58)*S,(y+58)*S,(x+454)*S,(y+454)*S],fill=DK)
d.arc([(x+176)*S,(y+110)*S,(x+336)*S,(y+290)*S],180,360,fill=(255,255,255,255),width=30*S); [d.rectangle([(x+a)*S,(y+198)*S,(x+a+30)*S,(y+250)*S],fill=(255,255,255,255)) for a in(176,306)]; rr(x+146,y+236,x+366,y+392,24,fill=(255,255,255,255)); d.ellipse([(x+232)*S,(y+280)*S,(x+280)*S,(y+328)*S],fill=DK); d.rectangle([(x+247)*S,(y+312)*S,(x+265)*S,(y+362)*S],fill=DK)
out=im.resize((W,W),Image.LANCZOS)
# transparent texels keep a dark colour, so edges don't fringe
import numpy as np; a=np.array(out); a[a[...,3]==0,:3]=(24,22,24); out=Image.fromarray(a)
o=os.path.join(os.path.dirname(os.path.abspath(__file__)),'../Assets/Basaultus/Textures/Basaultus_Panel.png'); out.save(o); print(os.path.getsize(o)//1024,'KB')
bg=Image.new('RGBA',(W,W),(90,120,150,255)); bg.alpha_composite(out); bg.convert('RGB').resize((1024,1024)).crop((0,0,1024,790)).save('/tmp/panel/look.png')
