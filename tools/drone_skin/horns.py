"""the horns: rings of light along them, for the light map (distance), the spread (way from the chest) and Resonite (plain light)"""
import numpy as np,cv2,sys
L=97.; H=512; v=(H-.5-np.arange(H))/H; s=v*L; d=np.full(H,-9.)
for c in(.30,.42,.54,.66,.78): d=np.maximum(d,.62-np.abs(s-c*L))
d=np.maximum(d,s-.945*L); glow=np.clip(.5+d/3.2,0,1); way=((110+np.floor(v*14)/14*97)/567.)**.6; light=np.clip(d/.25+.5,0,1); light=np.maximum(light,np.exp(-np.maximum(-d,0)/.8)*.09)
out=sys.argv[1]; save=lambda n,a:cv2.imwrite(f'{out}{n}.png',np.repeat((a*255+.5).astype(np.uint8)[:,None],4,1))
save('HornGlow',glow); save('HornLight',light**(1/2.2))                                     # light: stored like a colour
k=np.array((15,13,13),np.float32)/255; save('Horns',np.concatenate([np.tile(k,(H,1)),1-way[:,None]],-1))
