"""Bends the finished legs from the pose the avatar stands in: steps, sitting, kneeling -> /tmp/posed.npz"""
import numpy as np
from stand import *
Z=np.load('/home/claude/work/digi/body_full.npz',allow_pickle=True); BN=[str(b) for b in Z['BN']]; W=Z['W'].astype(float)
kids={}; [kids.setdefault(PAR.get(b),[]).append(b) for b in BP]
under=lambda b:[b]+[x for k in kids.get(b,[]) for x in under(k)]
def rx(a): c,s=np.cos(np.radians(a)),np.sin(np.radians(a)); return np.array([[1,0,0],[0,c,-s],[0,s,c]])
def bend(a):
    T={k:v.copy() for k,v in bones(True).items()}
    for s,(hip,knee,ankle) in a.items():
        for b,g in(('thigh.',hip),('shin.',knee),('foot.',ankle)):
            p=(T[b+s]@np.r_[BP[b+s],1])[:3]; X=np.eye(4); X[:3,:3]=rx(g); X[:3,3]=p-X[:3,:3]@p
            for k in under(b+s): T[k]=X@T[k]
    return T
P={'stand':{},'walk':{'L':(-30,20,5),'R':(20,15,-10)},'sit':{'L':(-85,85,0),'R':(-85,85,0)},'kneel':{'L':(-75,95,-20),'R':(5,70,30)}}; r={}
for n,a in P.items():
    T=bend(a)
    for k,q in(('v',''),('vi','_i')): r[n+q]=skin(Z[k].astype(float),W,BN,T)
np.savez('/tmp/posed.npz',F=Z['F'],**r)
