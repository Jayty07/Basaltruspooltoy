// face + barycentrics per texel. in: int S,n; float px[n*3*2]. out: int face[S*S]; float b[S*S*2]
#include <stdio.h>
#include <stdlib.h>
#include <math.h>
int main(int c,char**v){ FILE*f=fopen(v[1],"rb"); int S,n; fread(&S,4,1,f); fread(&n,4,1,f); float*p=malloc(n*24L); fread(p,4,n*6L,f); fclose(f);
 int*I=malloc(4L*S*S); float*B=calloc(2L*S*S,4); float*D=malloc(4L*S*S); for(long i=0;i<(long)S*S;i++){ I[i]=-1; D[i]=1e9; }
 for(int t=0;t<n;t++){ float*q=p+t*6; double ax=q[0],ay=q[1],bx=q[2],by=q[3],cx=q[4],cy=q[5]; double d=(bx-ax)*(cy-ay)-(cx-ax)*(by-ay); if(fabs(d)<1e-9) continue;
  int x0=floor(fmin(ax,fmin(bx,cx))-1.5),x1=ceil(fmax(ax,fmax(bx,cx))+1.5),y0=floor(fmin(ay,fmin(by,cy))-1.5),y1=ceil(fmax(ay,fmax(by,cy))+1.5); if(x0<0)x0=0; if(y0<0)y0=0; if(x1>=S)x1=S-1; if(y1>=S)y1=S-1;
  double la=hypot(cx-bx,cy-by),lb=hypot(cx-ax,cy-ay),lc=hypot(bx-ax,by-ay),ad=fabs(d);
  for(int y=y0;y<=y1;y++) for(int x=x0;x<=x1;x++){ double px=x+.5-ax,py=y+.5-ay; double w1=(px*(cy-ay)-(cx-ax)*py)/d,w2=((bx-ax)*py-px*(by-ay))/d,w0=1-w1-w2;
   // how far outside the triangle, in px: up to .75 still counts (edges without holes)
   double o=0; double e0=-w0*ad/la,e1=-w1*ad/lb,e2=-w2*ad/lc; o=fmax(0,fmax(e0,fmax(e1,e2))); if(o>.75) continue; long i=(long)y*S+x; if(o<D[i]){ D[i]=o; I[i]=t; B[2*i]=w1; B[2*i+1]=w2; } } }
 f=fopen(v[2],"wb"); fwrite(I,4,(long)S*S,f); fwrite(B,4,2L*S*S,f); fclose(f); return 0; }
