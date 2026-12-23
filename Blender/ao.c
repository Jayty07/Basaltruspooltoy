// ao <in> <out>: in = int nt,int np; float tri[nt][9]; float p[np][3], n[np][3]; out = float open[np]. Share of the sky each point sees (cosine weighted, 40 cm).
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
#include <string.h>
typedef struct{float lo[3],hi[3];int l,r,s,n;}N; static float*T;static int*I;static N*B;static int nb;static float*C;
static int build(int s,int n){int k=nb++;N*b=B+k;for(int a=0;a<3;a++){b->lo[a]=1e9;b->hi[a]=-1e9;}float cl[3]={1e9,1e9,1e9},ch[3]={-1e9,-1e9,-1e9};
 for(int i=s;i<s+n;i++)for(int a=0;a<3;a++){for(int v=0;v<3;v++){float x=T[I[i]*9+v*3+a];if(x<b->lo[a])b->lo[a]=x;if(x>b->hi[a])b->hi[a]=x;}float c=C[I[i]*3+a];if(c<cl[a])cl[a]=c;if(c>ch[a])ch[a]=c;}
 b->s=s;b->n=n;b->l=-1;if(n<=4)return k;int ax=0;for(int a=1;a<3;a++)if(ch[a]-cl[a]>ch[ax]-cl[ax])ax=a;float m=.5f*(cl[ax]+ch[ax]);int j=s;for(int i=s;i<s+n;i++)if(C[I[i]*3+ax]<m){int t=I[i];I[i]=I[j];I[j]=t;j++;}if(j==s||j==s+n)j=s+n/2;
 int l=build(s,j-s),r=build(j,s+n-j);B[k].l=l;B[k].r=r;return k;}
static int hit(const float*o,const float*d,float tm){float iv[3];for(int a=0;a<3;a++)iv[a]=1.f/(fabsf(d[a])<1e-9f?1e-9f:d[a]);int st[96],sp=0;st[sp++]=0;while(sp){N*b=B+st[--sp];float t0=0,t1=tm;for(int a=0;a<3;a++){float x=(b->lo[a]-o[a])*iv[a],y=(b->hi[a]-o[a])*iv[a];if(x>y){float t=x;x=y;y=t;}if(x>t0)t0=x;if(y<t1)t1=y;}if(t0>t1)continue;if(b->l>=0){st[sp++]=b->l;st[sp++]=b->r;continue;}
 for(int i=b->s;i<b->s+b->n;i++){float*q=T+I[i]*9,e[3],f[3],h[3],s[3],c[3];for(int a=0;a<3;a++){e[a]=q[3+a]-q[a];f[a]=q[6+a]-q[a];s[a]=o[a]-q[a];}h[0]=d[1]*f[2]-d[2]*f[1];h[1]=d[2]*f[0]-d[0]*f[2];h[2]=d[0]*f[1]-d[1]*f[0];float D=e[0]*h[0]+e[1]*h[1]+e[2]*h[2];if(fabsf(D)<1e-10f)continue;D=1/D;float u=D*(s[0]*h[0]+s[1]*h[1]+s[2]*h[2]);if(u<0||u>1)continue;c[0]=s[1]*e[2]-s[2]*e[1];c[1]=s[2]*e[0]-s[0]*e[2];c[2]=s[0]*e[1]-s[1]*e[0];float v=D*(d[0]*c[0]+d[1]*c[1]+d[2]*c[2]);if(v<0||u+v>1)continue;float t=D*(f[0]*c[0]+f[1]*c[1]+f[2]*c[2]);if(t>1e-4f&&t<tm)return 1;}}return 0;}
int main(int c,char**v){FILE*f=fopen(v[1],"rb");int h[2];if(fread(h,4,2,f)!=2)return 1;int nt=h[0],np=h[1];T=malloc(nt*36L);float*P=malloc(np*24L);if(fread(T,36,nt,f)!=nt||fread(P,24,np,f)!=np)return 1;fclose(f);C=malloc(nt*12L);I=malloc(nt*4L);B=malloc(sizeof(N)*2L*nt);for(int i=0;i<nt;i++){I[i]=i;for(int a=0;a<3;a++)C[i*3+a]=(T[i*9+a]+T[i*9+3+a]+T[i*9+6+a])/3;}build(0,nt);
 float*O=malloc(np*4L);const int R=256;float*Q=P+np*3L;
 #pragma omp parallel for schedule(dynamic,64)
 for(int i=0;i<np;i++){float*n=Q+i*3,o[3],a[3]={fabsf(n[0])<.8f,fabsf(n[0])>=.8f,0},t[3],b[3];for(int k=0;k<3;k++)o[k]=P[i*3+k]+.35f*n[k];t[0]=a[1]*n[2]-a[2]*n[1];t[1]=a[2]*n[0]-a[0]*n[2];t[2]=a[0]*n[1]-a[1]*n[0];float l=1/sqrtf(t[0]*t[0]+t[1]*t[1]+t[2]*t[2]+1e-12f);for(int k=0;k<3;k++)t[k]*=l;b[0]=n[1]*t[2]-n[2]*t[1];b[1]=n[2]*t[0]-n[0]*t[2];b[2]=n[0]*t[1]-n[1]*t[0];int g=0;
  for(int r=0;r<R;r++){float u=(r+.5f)/R,s=sqrtf(u)*.985f,z=sqrtf(1-s*s),w=r*2.39996323f,x=s*cosf(w),y=s*sinf(w),d[3];for(int k=0;k<3;k++)d[k]=x*t[k]+y*b[k]+z*n[k];g+=!hit(o,d,40);}O[i]=(float)g/R;}
 f=fopen(v[2],"wb");fwrite(O,4,np,f);fclose(f);return 0;}
