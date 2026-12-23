// FrooxEngine.DynamicBoneChain.Simulate (2026.12.17), one unbranched chain, world space, no collisions
#include <math.h>
#include <string.h>
typedef struct{double x,y,z;}V; typedef struct{double x,y,z,w;}Q;
static V a(V p,V q){return (V){p.x+q.x,p.y+q.y,p.z+q.z};} static V s(V p,V q){return (V){p.x-q.x,p.y-q.y,p.z-q.z};} static V m(V p,double k){return (V){p.x*k,p.y*k,p.z*k};} static double L(V p){return sqrt(p.x*p.x+p.y*p.y+p.z*p.z);}
static V cl(V p,double mx){double l=L(p); return l>mx&&l>0?m(p,mx/l):p;}
static V rotY(V p,double t){double c=cos(t),n=sin(t); return (V){c*p.x+n*p.z,p.y,-n*p.x+c*p.z};}
static V rotX(V p,double t){double c=cos(t),n=sin(t); return (V){p.x,c*p.y-n*p.z,n*p.y+c*p.z};}
// root path: pos(t), yaw(t), pitch(t) sampled per frame. seg[n]: rest vectors. out: angle of each segment to rest (deg), frames*n
void run(int frames,double dt,const V*root,const double*yaw,const double*pitch,int n,const V*seg,double In,double IF,double D,double k,double S,double g,double*out,double*tip){
  V p[32],v[32]; memset(v,0,sizeof v); double st=1-S; p[0]=root[0]; for(int i=0;i<n;i++) p[i+1]=a(p[i],rotY(rotX(seg[i],pitch[0]),yaw[0]));
  for(int f=0;f<frames;f++){ V prev0=p[0]; p[0]=root[f]; V d=s(p[0],prev0),c=m(d,In),pr[32]; for(int i=1;i<=n;i++){ p[i]=a(p[i],c); pr[i]=p[i]; }
    for(int i=1;i<=n;i++){ V rest=rotY(rotX(seg[i-1],pitch[f]),yaw[f]); double len=L(seg[i-1]); V tg=a(p[i-1],rest);
      V F=m(s(tg,p[i]),k); V dm=cl(m(v[i],-D),L(v[i])/dt); F=a(F,dm); F=a(F,m(m(d,1/dt),IF)); F.y-=g;
      v[i]=a(v[i],m(F,dt)); p[i]=a(p[i],m(v[i],dt));
      if(st<1){ V e=s(tg,p[i]); double l=L(e),mx=len*st*2; if(l>mx) p[i]=a(p[i],m(e,(l-mx)/l)); }
      V e=s(p[i-1],p[i]); double l=L(e); if(l>0) p[i]=a(p[i],m(e,(l-len)/l));
      double sp=L(s(p[i],pr[i]))/dt; v[i]=cl(v[i],sp*2);
      V now=s(p[i],p[i-1]); double co=(now.x*rest.x+now.y*rest.y+now.z*rest.z)/(L(now)*len); out[f*n+i-1]=acos(co>1?1:co<-1?-1:co)*57.29578; }
    V r=p[0]; for(int i=0;i<n;i++) r=a(r,rotY(rotX(seg[i],pitch[f]),yaw[f])); V e=s(p[n],r); tip[f*3]=e.x; tip[f*3+1]=e.y; tip[f*3+2]=e.z; } }
