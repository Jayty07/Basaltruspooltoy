// Vinyl detail for every texture pixel. usage: weldbake in.bin out.bin
// in:  int size,nt,ns,nc,ng ; per triangle corner: uv(2, pixels, y down) pos(3) nrm(3) tan(3) bit(3) = 14 floats *3 ; seam points: p t n s k g len reach id(as float) = 15 floats ; stress centres: c(3) n(3) r0 reach amount count = 10 floats
// out: float per pixel: weld normal xy, wrinkle normal xy, weld mask, cavity (6 planes), then uint8 covered
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
#include <stdint.h>
typedef struct{float p[3],t[3],n[3],s,k,g,len,reach,id;}SP; typedef struct{float c[3],n[3],r0,reach,amt,cnt;}SC;
static inline float dot(const float*a,const float*b){return a[0]*b[0]+a[1]*b[1]+a[2]*b[2];}
static inline float clampf(float x,float a,float b){return x<a?a:x>b?b:x;}
static inline float ss(float a,float b,float x){float t=clampf((x-a)/(b-a),0,1);return t*t*(3-2*t);}
static inline uint32_t H(uint32_t a,uint32_t b,uint32_t c){uint32_t h=a*374761393u+b*668265263u+c*2246822519u;h=(h^(h>>13))*1274126177u;h^=h>>16;h*=2654435761u;return h^(h>>15);}
static inline float R(uint32_t a,uint32_t b,uint32_t c){return (H(a,b,c)&0xffffff)/16777216.f;}
static float vn(float x,uint32_t sd){int i=(int)floorf(x);float f=x-i;f=f*f*(3-2*f);return R(i,sd,77)*(1-f)+R(i+1,sd,77)*f;}
static float gn(const float*p){ // smooth 3D gradient noise, about -.7...7
 int i[3];float f[3],u[3];for(int a=0;a<3;a++){i[a]=(int)floorf(p[a]);f[a]=p[a]-i[a];u[a]=f[a]*f[a]*f[a]*(f[a]*(f[a]*6-15)+10);}float v[8];for(int c=0;c<8;c++){int d[3]={c&1,(c>>1)&1,c>>2};uint32_t h=H(i[0]+d[0]+1000,i[1]+d[1]+1000,(i[2]+d[2]+1000)*31+5);float a=(h&1023)/1023.f*6.2831853f,z=((h>>10)&1023)/511.5f-1,r=sqrtf(1-z*z);v[c]=(f[0]-d[0])*r*cosf(a)+(f[1]-d[1])*r*sinf(a)+(f[2]-d[2])*z;}
 float x0=v[0]+(v[1]-v[0])*u[0],x1=v[2]+(v[3]-v[2])*u[0],x2=v[4]+(v[5]-v[4])*u[0],x3=v[6]+(v[7]-v[6])*u[0];float y0=x0+(x1-x0)*u[1],y1=x2+(x3-x2)*u[1];return y0+(y1-y0)*u[2];}
// ---- one weld: across it (l) and along it (s)
static float weld(float l,float k){float a=fabsf(l),w=.62f;float e=fmaxf(a-w,0);float v=-(.60f*expf(-e/1.5f)+1.15f*expf(-(e/5.8f)*(e/5.8f)));          // the sheets curve down into the weld
 float strip=-.16f*(1-ss(w-.12f,w+.18f,a))+.07f*expf(-(a-w-.28f)*(a-w-.28f)/.02f);return (v+strip)*k;}          // pressed flat strip, a little bead along its edge
// What real pool toys show (welded PVC sheets, 0.2-0.6 mm): the sheets have to get shorter where a weld bends outward, so the vinyl folds there: sharp valleys that start in the weld,
// deepest right at it, running straight into the panel and fading to nothing after about a fifth of it, with a soft pillow between two of them. Straight welds and the middle of a panel stay taut.
static float crease(float a,float s,float len,float sp0,float L0,float L1,float w0,float am0,float pil,uint32_t sd){
 int n=(int)fmaxf(roundf(len/sp0),1);float sp=len/n,u=s/sp,h=0;int i0=(int)floorf(u);
 for(int i=i0-2;i<=i0+3;i++){int m=((i%n)+n)%n;float r1=R(m,sd,1),r2=R(m,sd,2),r3=R(m,sd,3),r4=R(m,sd,4),r5=R(m,sd,5);if(r5<.13f) continue;float L=fminf(L0+L1*(.35f*r1+.9f*r2*r2),29.f);if(a>=L) continue;float x=a/L;
  float c=(i+.5f+.62f*(r3-.5f))*sp+(r4-.5f)*.55f*a;float w=w0*(.72f+.5f*r4+.3f*r2)*(.8f+1.1f*x),q=fabsf(s-c)/w;if(q>6) continue;
  float am=am0*(.55f+.55f*r1+.45f*r2)*powf(1-x,1.5f);h-=am*expf(-powf(q*q+.05f,.72f));h+=pil*am*expf(-(q-2.1f)*(q-2.1f)/2.2f);}return h;}
static float gather(float l,float s,float g,float len,float reach,uint32_t id){
 float a=fabsf(l);if(g<=.01f) return 0;uint32_t sd=id*4+(l>0);float q=sqrtf(reach);float cl=.6f+.6f*vn(s/19.f+id*3.1f,id+9);
 float h=crease(a,s,len,5.2f*q,2.6f*reach,5.8f*reach,.62f*q,.25f*q,.34f,sd)*cl;          // the folds
 h+=crease(a,s,len,3.1f*q,1.3f*reach,2.4f*reach,.42f*q,.09f*q,.25f,sd+2)*ss(.5f,.95f,vn(s/14.f+id*1.7f,id+31));return h*g*ss(.35f,1.9f,a);}          // short ones between them here and there
static float stress(const float*P,const SC*c,int j){ // creases fanning out from where something is welded on
 float d[3]={P[0]-c->c[0],P[1]-c->c[1],P[2]-c->c[2]},z=dot(d,c->n);if(fabsf(z)>c->reach) return 0;for(int a=0;a<3;a++) d[a]-=z*c->n[a];float r=sqrtf(dot(d,d)),e=r-c->r0;if(e<-.5f||e>c->reach) return 0;
 float x[3]={c->n[1],-c->n[0],0};if(fabsf(c->n[2])>.9f){x[0]=0;x[1]=c->n[2];x[2]=-c->n[1];}float q=1/sqrtf(dot(x,x)+1e-9f);for(int a=0;a<3;a++) x[a]*=q;float y[3]={c->n[1]*x[2]-c->n[2]*x[1],c->n[2]*x[0]-c->n[0]*x[2],c->n[0]*x[1]-c->n[1]*x[0]};float th=atan2f(dot(d,y),dot(d,x))/6.2831853f+.5f;
 int n=(int)c->cnt;float u=th*n,h=0;int i0=(int)floorf(u);for(int i=i0-1;i<=i0+1;i++){int m=((i%n)+n)%n;float r1=R(m,j+500,1),r2=R(m,j+500,2),r3=R(m,j+500,3);float L=c->reach*(.35f+.65f*r1);if(e>L) continue;float X=fmaxf(e,0)/L,off=(u-(i+.5f+.7f*(r2-.5f)))/n*6.2831853f*r+(r3-.5f)*.6f*e;float w=.5f+.7f*X+.3f*r3;float s=off/w;h+=c->amt*(.10f+.12f*r1)*powf(1-X,1.2f)*ss(-.4f,1.2f,e)*(-expf(-s*s)+.4f*expf(-s*s/6));}return h;}
static float buckle(const float*P){float a[3]={P[0]/15.f,P[1]/15.f,P[2]/15.f},b[3]={P[0]/6.5f+9,P[1]/8.f+3,P[2]/6.5f+5},m[3]={P[0]/34.f+2,P[1]/34.f,P[2]/34.f+7};float w=ss(-.25f,.35f,gn(m));return .30f*gn(a)+.03f*w*gn(b);}
int main(int c,char**v){FILE*f=fopen(v[1],"rb");int h[5];if(fread(h,4,5,f)!=5)return 1;int S=h[0],nt=h[1],ns=h[2],nc=h[3];float*T=malloc(nt*42L*4);SP*Q=malloc(ns*sizeof(SP)+4);SC*C=malloc(nc*sizeof(SC)+4);if(fread(T,168,nt,f)!=nt||fread(Q,sizeof(SP),ns,f)!=ns||fread(C,sizeof(SC),nc,f)!=nc)return 2;fclose(f);
 // grid over the seam points
 float lo[3]={1e9,1e9,1e9},hi[3]={-1e9,-1e9,-1e9};for(int i=0;i<ns;i++)for(int a=0;a<3;a++){if(Q[i].p[a]<lo[a])lo[a]=Q[i].p[a];if(Q[i].p[a]>hi[a])hi[a]=Q[i].p[a];}const float G=6;int g[3];for(int a=0;a<3;a++)g[a]=(int)((hi[a]-lo[a])/G)+1;long ng=(long)g[0]*g[1]*g[2];int*st=calloc(ng+1,4),*it=malloc(ns*4L);
 #define CELL(p) (((int)((p[0]-lo[0])/G))+g[0]*(((int)((p[1]-lo[1])/G))+(long)g[1]*((int)((p[2]-lo[2])/G))))
 for(int i=0;i<ns;i++)st[CELL(Q[i].p)+1]++;for(long i=0;i<ng;i++)st[i+1]+=st[i];int*o=malloc(ng*4);memcpy(o,st,ng*4);for(int i=0;i<ns;i++)it[o[CELL(Q[i].p)]++]=i;
 long N=(long)S*S;float*O=calloc(N*6,4);uint8_t*M=calloc(N,1);const float MAXR=30.f;
 #pragma omp parallel for schedule(dynamic,64)
 for(int ti=0;ti<nt;ti++){float*q=T+ti*42;float*A=q,*B=q+14,*D=q+28;float x0=fminf(A[0],fminf(B[0],D[0])),x1=fmaxf(A[0],fmaxf(B[0],D[0])),y0=fminf(A[1],fminf(B[1],D[1])),y1=fmaxf(A[1],fmaxf(B[1],D[1]));float det=(B[0]-A[0])*(D[1]-A[1])-(B[1]-A[1])*(D[0]-A[0]);if(fabsf(det)<1e-9f)continue;
  for(int y=(int)fmaxf(floorf(y0-1),0);y<=y1+1&&y<S;y++)for(int x=(int)fmaxf(floorf(x0-1),0);x<=x1+1&&x<S;x++){float px=x+.5f-A[0],py=y+.5f-A[1];float b=(px*(D[1]-A[1])-py*(D[0]-A[0]))/det,d=((B[0]-A[0])*py-(B[1]-A[1])*px)/det,a=1-b-d;float mn=fminf(a,fminf(b,d));long k=(long)y*S+x;int in=mn>=-1e-4f;if(!in){float lim=-.75f/(sqrtf(fabsf(det))*.5f+1e-6f);if(mn<fmaxf(lim,-.6f)||M[k])continue;}else if(M[k]==2)continue;
   float P[3],n[3],t[3],bt[3];for(int e=0;e<3;e++){P[e]=a*A[2+e]+b*B[2+e]+d*D[2+e];n[e]=a*A[5+e]+b*B[5+e]+d*D[5+e];t[e]=a*A[8+e]+b*B[8+e]+d*D[8+e];bt[e]=a*A[11+e]+b*B[11+e]+d*D[11+e];}float l=1/sqrtf(dot(n,n)+1e-12f);for(int e=0;e<3;e++)n[e]*=l;l=dot(t,n);for(int e=0;e<3;e++)t[e]-=l*n[e];l=1/sqrtf(dot(t,t)+1e-12f);for(int e=0;e<3;e++)t[e]*=l;float cr[3]={n[1]*t[2]-n[2]*t[1],n[2]*t[0]-n[0]*t[2],n[0]*t[1]-n[1]*t[0]};float sg=dot(cr,bt)<0?-1:1;for(int e=0;e<3;e++)bt[e]=cr[e]*sg;
   // nearest point of every seam around here
   int id[12],bi[12];float bd[12];int m=0;int c0[3],c1[3];for(int e=0;e<3;e++){c0[e]=(int)floorf((P[e]-MAXR-lo[e])/G);c1[e]=(int)floorf((P[e]+MAXR-lo[e])/G);if(c0[e]<0)c0[e]=0;if(c1[e]>g[e]-1)c1[e]=g[e]-1;}
   for(int Z=c0[2];Z<=c1[2];Z++)for(int Y=c0[1];Y<=c1[1];Y++){long row=g[0]*(Y+(long)g[1]*Z);if(c0[0]>c1[0])continue;for(int j=st[row+c0[0]];j<st[row+c1[0]+1];j++){SP*s=Q+it[j];float w[3]={P[0]-s->p[0],P[1]-s->p[1],P[2]-s->p[2]},r=dot(w,w);if(r>MAXR*MAXR)continue;if(dot(n,s->n)<.15f)continue;int u;for(u=0;u<m;u++)if(id[u]==(int)s->id)break;if(u==m){if(m==12)continue;id[m]=(int)s->id;bd[m]=1e9;m++;}if(r<bd[u]){bd[u]=r;bi[u]=it[j];}}}
   const float E=.09f;float hw[3]={0,0,0},hg[3]={0,0,0},mask=0,cav=0;
   for(int e=0;e<3;e++){float X[3];for(int j=0;j<3;j++)X[j]=P[j]+(e==1?E*t[j]:e==2?E*bt[j]:0);float wv=0,wrk=0,sum=0;
    for(int u=0;u<m;u++){SP*s=Q+bi[u];float w[3]={X[0]-s->p[0],X[1]-s->p[1],X[2]-s->p[2]};float bn[3]={s->t[1]*s->n[2]-s->t[2]*s->n[1],s->t[2]*s->n[0]-s->t[0]*s->n[2],s->t[0]*s->n[1]-s->t[1]*s->n[0]};float l_=dot(w,bn),along=dot(w,s->t),up=dot(w,s->n);up=fmaxf(fabsf(up)-.35f,0);float dist=sqrtf(l_*l_+up*up);float ld=l_<0?-dist:dist;float endf=1-ss(.6f,2.2f,fabsf(along));          // past the end of an open seam it stops
      float vv=weld(ld,s->k)*endf;wv=-powf(powf(-fminf(wv,0)+1e-6f,2.f)+powf(-fminf(vv,0)+1e-6f,2.f),.5f)+fmaxf(vv,0)*.8f+(wv>0?wv:0);          // where two welds meet the deeper one wins, softly
      {float cw=s->g>.01f?expf(-fabsf(ld)/7.f)*endf:0;wrk+=gather(ld,s->s+along,s->g,s->len,s->reach,(uint32_t)s->id)*endf;sum+=cw;}if(e==0){float a_=fabsf(ld);mask=fmaxf(mask,(1-ss(.42f,.72f,a_))*fminf(s->k*1.3f,1)*endf);cav=fmaxf(cav,.55f*s->k*expf(-(a_/1.1f)*(a_/1.1f))*endf);}}
    wrk/=fmaxf(1,.35f+.8f*sum);          // where many seams meet the creases share the slack
    for(int j=0;j<nc;j++){float q_[3]={X[0]-C[j].c[0],X[1]-C[j].c[1],X[2]-C[j].c[2]};if(dot(q_,q_)<(C[j].reach+C[j].r0)*(C[j].reach+C[j].r0)&&dot(n,C[j].n)>.1f)wrk+=stress(X,C+j,j);}
    hw[e]=wv;hg[e]=wrk+buckle(X);if(e==0)cav=fminf(1,cav+clampf(-wrk*1.1f,0,.4f));}
   float*w=O+k*6;w[0]=-(hw[1]-hw[0])/E;w[1]=-(hw[2]-hw[0])/E;w[2]=-(hg[1]-hg[0])/E;w[3]=-(hg[2]-hg[0])/E;w[4]=mask;w[5]=cav;M[k]=in?2:1;}}
 f=fopen(v[2],"wb");fwrite(O,4,N*6,f);fwrite(M,1,N,f);fclose(f);return 0;}
