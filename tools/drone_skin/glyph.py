"""the drone lettering: strokes on a 4 x 6 grid with cut corners. text -> distance field"""
import numpy as np
G={'0':'10 30 41 45 36 16 05 01 10;1.35,1.9 2.65,4.1','O':'10 30 41 45 36 16 05 01 10','1':'0.9,4.9 2,6 2,0;0.9,0 3.1,0','2':'05 16 36 45 44 33 13 02 00 40','3':'05 16 36 45 44 33 13;33 42 41 30 10 01','4':'06 0,3.7 0.7,3 43;46 40','5':'46 06 0,3.4 3,3.4 4,2.4 41 30 10 01','6':'45 36 16 05 01 10 30 41 4,2.4 3,3.4 0,3.4','7':'06 46 45 1.7,0','8':'1,3.1 0,4.1 05 16 36 45 4,4.1 3,3.1 1,3.1 0,2.1 01 10 30 41 4,2.1 3,3.1','9':'01 10 30 41 45 36 16 05 0,3.6 1,2.6 4,2.6',
'A':'00 05 16 36 45 40;0,2.6 4,2.6','B':'00 06 36 45 4,4.1 3,3.1 0,3.1;3,3.1 4,2.1 41 30 00','C':'45 36 16 05 01 10 30 41','D':'00 06 36 45 41 30 00','E':'46 06 00 40;0,3.1 3,3.1','F':'46 06 00;0,3.1 3,3.1','G':'45 36 16 05 01 10 30 41 4,2.8 2.2,2.8','H':'00 06;40 46;0,3.1 4,3.1','I':'20 26;1,0 3,0;1,6 3,6','J':'46 41 30 10 01','K':'00 06;46 0.9,3.1 40;0,3.1 0.9,3.1','L':'06 00 40','M':'00 06 2,3.4 46 40','N':'00 06 40 46','P':'00 06 36 45 4,3.8 3,2.8 0,2.8','Q':'10 30 41 45 36 16 05 01 10;2.5,1.5 4,0','R':'00 06 36 45 4,3.8 3,2.8 0,2.8;1.9,2.8 40','S':'45 36 16 05 0,4.1 1,3.1 3,3.1 4,2.1 41 30 10 01','T':'06 46;26 20','U':'06 01 10 30 41 46','V':'06 0,3 20 4,3 46','W':'06 00 2,2.6 40 46','X':'06 40;00 46','Y':'06 05 23 45 46;23 20','Z':'06 46 45 01 00 40','-':'0.8,3 3.2,3','.':'2,0 2,0.05',' ':''}
def pt(s): return tuple(float(x) for x in (s.split(',') if ',' in s else s))
def segs(ch):
    o=[]
    for l in G.get(ch.upper(),'').split(';'):
        q=[pt(x) for x in l.split()]; o+=[(*a,*b) for a,b in zip(q[:-1],q[1:])]
    return o
HW=.56; ADV=4+2*HW+.75
def width(t,h): return (len(t)*ADV-.75)*h/(6+2*HW)
def field(t,x,y,h,hw=HW):
    """distance inside the letters (cm, + = inside) at places x (right), y (up) from the middle of the word; h = letter height in cm"""
    k=(6+2*HW)/h; X=x*k+(len(t)*ADV-.75)/2-HW; Y=y*k+3; d=np.full(np.shape(x),1e9,np.float32)
    for i,c in enumerate(t):
        for ax,ay,bx,by in segs(c):
            ax,bx=ax+i*ADV,bx+i*ADV; vx,vy=bx-ax,by-ay; l=max(vx*vx+vy*vy,1e-9); u=np.clip(((X-ax)*vx+(Y-ay)*vy)/l,0,1); q=np.hypot(X-ax-u*vx,Y-ay-u*vy); d=np.minimum(d,q)
    return (hw-d)/k
if __name__=='__main__':
    import cv2; y,x=np.mgrid[0:260,0:1500]; im=np.zeros((780,1500),np.uint8)
    for r,t in enumerate(('0123456789-07','ABCDEFGHIJKLM','NOPQRSTUVWXYZ')): f=field(t,(x-750.)/10,(130-y)/10.,18.); im[r*260:r*260+260]=np.clip(f*10+.5,0,1)*255
    cv2.imwrite('/tmp/v.jpg',im)
