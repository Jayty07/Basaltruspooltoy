"""inside Blender: parts -> triangles with split normals (sharp edges kept), windings pointing outward"""
import sys; sys.path.insert(0,'/home/claude/bl'); from kit import *
import pickle
def export(parts,S,out,extra):
    VV=[];NN=[];TT=[];MM=[];PP=[];kinds=[];anch=[];off=0
    for i,(V,F,m,kind,a) in enumerate(parts):
        V=np.asarray(V,float); bm=bmesh.new(); vs=[bm.verts.new(p) for p in V]
        for f in F:
            f=[int(x) for x in f]
            if len(set(f))<3: continue
            try: bm.faces.new([vs[k] for k in f])
            except ValueError: pass
        bmesh.ops.remove_doubles(bm,verts=bm.verts[:],dist=1e-4); bmesh.ops.triangulate(bm,faces=bm.faces[:]); bmesh.ops.recalc_face_normals(bm,faces=bm.faces[:]); me=bpy.data.meshes.new('x'); bm.to_mesh(me); bm.free()
        n=len(me.vertices); v=np.empty(n*3); me.vertices.foreach_get('co',v); v=v.reshape(-1,3); t=np.empty(len(me.polygons)*3,int); me.polygons.foreach_get('vertices',t); t=t.reshape(-1,3)
        fn=np.cross(v[t[:,1]]-v[t[:,0]],v[t[:,2]]-v[t[:,0]]); c=v[t].mean(1); closed=not any(k==1 for k in np.unique(np.sort(np.vstack([t[:,[0,1]],t[:,[1,2]],t[:,[2,0]]]),1),axis=0,return_counts=True)[1])
        if closed: sg=np.einsum('ij,ij->',v[t[:,0]],np.cross(v[t[:,1]],v[t[:,2]]))
        else:
            q=[S.near(p) for p in c]; h=np.array([(p-a_)@b_ for p,(a_,b_) in zip(c,q)]); sg=(np.array([f@b_ for f,(a_,b_) in zip(fn,q)])*(h>np.percentile(h,60))).sum()
        if sg<0: me.flip_normals(); t=t[:,::-1]; me.update(); me.polygons.foreach_get('vertices',(tt:=np.empty(len(me.polygons)*3,int))); t=tt.reshape(-1,3)
        me.polygons.foreach_set('use_smooth',[True]*len(me.polygons)); me.use_auto_smooth=True; me.auto_smooth_angle=math.radians(180 if m==LATEX and i==0 else 48); me.calc_normals_split(); ln=np.empty(len(me.loops)*3); me.loops.foreach_get('normal',ln); ln=ln.reshape(-1,3); li=np.empty(len(me.loops),int); me.loops.foreach_get('vertex_index',li)
        key=np.c_[li,np.round(ln*200).astype(int)]; u,ix,inv=np.unique(key,axis=0,return_index=True,return_inverse=True); inv=inv.ravel()
        VV.append(v[li[ix]]);NN.append(ln[ix]);TT.append(inv.reshape(-1,3)+off);MM.append(np.full(len(t),m));PP.append(np.full(len(ix),i)); kinds.append(kind); anch.append(a if a is not None else [0,0,0]); off+=len(ix)
    np.savez(out,v=np.vstack(VV),n=np.vstack(NN),t=np.vstack(TT),m=np.concatenate(MM),p=np.concatenate(PP),kind=np.array(kinds),anchor=np.array(anch,float),**extra); print('export',out,'verts',off,'tris',sum(map(len,TT)))
