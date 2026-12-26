"""paint -> the textures of the kit. python3 final.py folder"""
from tools3 import *; import subprocess; T=sys.argv[1].rstrip('/')+'/'; Z=np.load('/tmp/df/paint.npz'); wr=lambda n,a:cv2.imwrite(T+n,a,[cv2.IMWRITE_PNG_COMPRESSION,9]); u8=lambda a:np.clip(a*255+.5,0,255).astype(np.uint8); half=lambda a:cv2.resize(a,(S//2,S//2),interpolation=cv2.INTER_AREA)
smo=to_img(Z['smo']); ao=cv2.imread(R+'Textures/Basaultus_Mask.png')[...,0].astype(np.float32)/255          # BGR: blue = crease shading
wr('Basaultus_Latex_Mask.png',u8(half(np.stack([ao,np.zeros_like(ao),smo],-1)))); wr('Basaultus_Latex_Normal.png',u8(normalmap(Z['h'])*.5+.5)[...,::-1]); say('surface')
wr('Basaultus_Latex_Glow.png',u8(to_img(np.clip(.5+Z['plain']/3.2,0,1))))                                   # 0.5 = the edge of a line, 1.6 cm either way; the number is written in by the setup window
# colour, and in its alpha how near the chest: one value per hexagon, a little uneven. The latex spreads along it
b,i,n=cells(4.2,[p for p in range(1,90)]); far=float(np.quantile(geo,.9999)); way=(np.clip(geo,0,far)/far)**.6; c,_=percell(i,n,way); c=np.clip(c+np.random.default_rng(3).normal(0,.012,n),0,1); w=np.where(i>=0,c[i],way); w=(.03+.97*w/w.max()).astype(np.float32); np.save('/tmp/df/way.npy',w)
col=to_img(Z['col']); wr('Basaultus_Latex_BaseColor.png',u8(np.concatenate([col[...,::-1],1-to_img(w)[...,None]],-1))); say('colour')
# Resonite: what the coat reflects, and in the alpha how sharply; and the same for plain Standard / Poiyomi
gl=smooth(.6,.93,smo); g=.21+.12*gl; a=half(np.clip(smo*.985,0,1)); sg=half(g.astype(np.float32)); wr('Basaultus_Latex_SpecularSmoothness.png',u8(np.stack([sg,sg,sg,a],-1))); z=np.zeros_like(a); wr('Basaultus_Latex_MetallicSmoothness.png',u8(np.stack([z,z,z,a],-1)))
subprocess.check_call([sys.executable,'/home/claude/drone/horns.py',T+'Basaultus_Latex_']); say('done')
