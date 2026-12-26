#ifndef STUB_AUTOLIGHT
#define STUB_AUTOLIGHT
#define SHADOW_COORDS(n) float4 _ShadowCoord : TEXCOORD##n;
#define UNITY_SHADOW_COORDS(n) float4 _ShadowCoord : TEXCOORD##n;
#define TRANSFER_SHADOW(o) o._ShadowCoord=o.pos;
#define UNITY_LIGHT_ATTENUATION(d,i,p) float d=saturate(i._ShadowCoord.x+(p).x);
#define LIGHT_ATTENUATION(i) 1
#endif
