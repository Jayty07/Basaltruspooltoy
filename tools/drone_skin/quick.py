"""quick look at a paint job without Blender: the texels themselves, seen straight on"""
from tools2 import *
VIEWS={'front':((1,0,0),(0,1,0),(0,0,1)),'left':((0,0,-1),(0,1,0),(1,0,0)),'right':((0,0,1),(0,1,0),(-1,0,0)),'back':((-1,0,0),(0,1,0),(0,0,-1)),'top':((-1,0,0),(0,0,-1),(0,1,0)),'below':((1,0,0),(0,0,-1),(0,-1,0))}
def look(col,view,box,k=4.,grid=0,tilt=None):
    """box = right0,right1,up0,up1 in cm; col = colours 0..1 per texel"""
    r,u,f=[np.array(v,np.float32) for v in VIEWS[view]]
    if tilt is not None:
        a=np.radians(tilt[0]); b=np.radians(tilt[1]); Y=np.array([[np.cos(a),0,np.sin(a)],[0,1,0],[-np.sin(a),0,np.cos(a)]],np.float32); X_=np.array([[1,0,0],[0,np.cos(b),-np.sin(b)],[0,np.sin(b),np.cos(b)]],np.float32); M_=np.stack([r,u,f]); M2=X_@Y@M_; r,u,f=M2
    x=P@r; y=P@u; z=P@f; m=np.flatnonzero((x>box[0])&(x<box[1])&(y>box[2])&(y<box[3])&(N@f>0)); W=int((box[1]-box[0])*k); H=int((box[3]-box[2])*k); X=((x[m]-box[0])*k).astype(int).clip(0,W-1); Y=((box[3]-y[m])*k).astype(int).clip(0,H-1); o=z[m].argsort(); m=m[o]; X=X[o]; Y=Y[o]; sh=(.55+.45*np.clip(N[m]@((f+.5*u+.3*r)/np.linalg.norm(f+.5*u+.3*r)),0,1))[:,None]; im=np.ones((H,W,3),np.float32)*.25; im[Y,X]=col[m]*sh; hole=(im==.25).all(-1).astype(np.uint8); im=cv2.inpaint((im*255).clip(0,255).astype(np.uint8),(hole&(cv2.dilate(1-hole,np.ones((5,5)))>0)).astype(np.uint8),2,cv2.INPAINT_TELEA)
    if grid:
        for g in range(int(np.ceil(box[0]/grid)*grid),int(box[1]),grid): c_=int((g-box[0])*k); cv2.line(im,(c_,0),(c_,H),(90,90,160),1); cv2.putText(im,str(g),(c_+2,12),0,.4,(255,255,0),1)
        for g in range(int(np.ceil(box[2]/grid)*grid),int(box[3]),grid): c_=int((box[3]-g)*k); cv2.line(im,(0,c_),(W,c_),(90,90,160),1); cv2.putText(im,str(g),(2,c_-2),0,.4,(255,255,0),1)
    return im
if __name__=='__main__':
    C=np.array([[112,100,97],[243,107,16],[205,190,186],[47,39,37]],np.float32)/255; col=C[cls]
    for i in range(95):
        if QN[i] in('mane','spines','claws'): continue
        d=near(*line(i),1.,sub=None)[0] if False else None
    a=look(col,'front',(-90,90,60,255),4,10); b=look(col,'left',(-60,160,60,255),4,10); cv2.imwrite('/tmp/drv/q1.jpg',np.hstack([a,b])[...,::-1])
