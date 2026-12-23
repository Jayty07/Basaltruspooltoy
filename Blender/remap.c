// for every pixel of the new layout: where that bit of skin was in the old one, which face it is, and the shadow there. usage: remap in out
// in: int S,nt; per corner: new uv px(2) old uv px(2) ao(1) ; out: float ox,oy,ao ; int face (-1 none)
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
int main(int c,char**v){FILE*f=fopen(v[1],"rb");int h[2];if(fread(h,4,2,f)!=2)return 1;int S=h[0],nt=h[1];float*T=malloc(nt*60L);if(fread(T,60,nt,f)!=nt)return 2;fclose(f);long N=(long)S*S;float*O=calloc(N*3,4),*Q=malloc(N*4);int*I=malloc(N*4);for(long i=0;i<N;i++){I[i]=-1;Q[i]=-1e9;}
 for(int t=0;t<nt;t++){float*A=T+t*15,*B=A+5,*D=A+10;float x0=fminf(A[0],fminf(B[0],D[0])),x1=fmaxf(A[0],fmaxf(B[0],D[0])),y0=fminf(A[1],fminf(B[1],D[1])),y1=fmaxf(A[1],fmaxf(B[1],D[1])),det=(B[0]-A[0])*(D[1]-A[1])-(B[1]-A[1])*(D[0]-A[0]);if(fabsf(det)<1e-9f)continue;float R=sqrtf(fabsf(det));
  for(int y=(int)fmaxf(floorf(y0-1),0);y<=y1+1&&y<S;y++)for(int x=(int)fmaxf(floorf(x0-1),0);x<=x1+1&&x<S;x++){float px=x+.5f-A[0],py=y+.5f-A[1],b=(px*(D[1]-A[1])-py*(D[0]-A[0]))/det,d=((B[0]-A[0])*py-(B[1]-A[1])*px)/det,a=1-b-d,m=fminf(a,fminf(b,d));if(m<0&&m*R*.5f<-.75f)continue;long k=(long)y*S+x;float q=m>=0?1:m*R;if(q<=Q[k])continue;Q[k]=q;if(m<0){a=fmaxf(a,0);b=fmaxf(b,0);d=fmaxf(d,0);float s=a+b+d;a/=s;b/=s;d/=s;}I[k]=t;O[k*3]=a*A[2]+b*B[2]+d*D[2];O[k*3+1]=a*A[3]+b*B[3]+d*D[3];O[k*3+2]=a*A[4]+b*B[4]+d*D[4];}}
 f=fopen(v[2],"wb");fwrite(O,4,N*3,f);fwrite(I,4,N,f);fclose(f);return 0;}
