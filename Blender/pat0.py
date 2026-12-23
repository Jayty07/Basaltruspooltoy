"""basics for the panel pattern: welded points, faces, colour of every face corner area, parts"""
import numpy as np, cv2, sys; sys.path.insert(0,'/home/claude/bl')
from scipy.sparse import coo_matrix; from scipy.sparse.csgraph import connected_components
from stand import *
T='/home/claude/basaltruspooltoy/Assets/Basaultus/Textures/Basaultus_'; Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; V,VI,F,UV,W=Z['v'].astype(float),Z['vi'].astype(float),Z['F'],Z['uv'],Z['W'].astype(float)
ST=bones(True); X=skin(V,W,BN,ST); _,key=np.unique(np.round(V,3),axis=0,return_inverse=True); key=key.ravel()
base=cv2.imread(T+'BaseColor.png'); S=base.shape[0]
def sample(img,uv): return img[((1-uv[...,1])*S).astype(int).clip(0,S-1),(uv[...,0]*S).astype(int).clip(0,S-1)]
COL={'grey':(97,100,112),'orange':(16,108,246),'cream':(186,190,206),'black':(36,38,46),'white':(225,228,232)}; CK=list(COL); CV=np.array([COL[k] for k in CK],float)
def label(c): return np.argmin(np.linalg.norm(c[...,None,:].astype(float)-CV,axis=-1),-1)
