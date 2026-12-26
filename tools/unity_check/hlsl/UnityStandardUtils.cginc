#ifndef STUB_UTILS
#define STUB_UTILS
float3 UnpackScaleNormal(float4 p,float s){ float3 n=p.xyz*2-1; n.xy*=s; return n; }
#endif
