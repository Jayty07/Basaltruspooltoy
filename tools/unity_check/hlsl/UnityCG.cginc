// just enough of Unity's includes to compile the avatar's shaders for errors
#ifndef STUB_UNITYCG
#define STUB_UNITYCG
#define UNITY_PI 3.14159265359
typedef float fixed; typedef float2 fixed2; typedef float3 fixed3; typedef float4 fixed4;
float4x4 unity_ObjectToWorld, unity_WorldToObject, unity_MatrixVP, UNITY_MATRIX_VP_, unity_MatrixV_; float4 unity_WorldTransformParams, _Time, _SinTime, _WorldSpaceLightPos0, _LightColor0, _ProjectionParams, _ScreenParams, _ZBufferParams, unity_SpecCube0_HDR, unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0, unity_4LightAtten0, unity_FogColor; float4 unity_LightColor[8]; float3 _WorldSpaceCameraPos; float4x4 unity_CameraProjection, unity_CameraInvProjection, unity_StereoMatrixVP[2], unity_CameraToWorld; float3 unity_StereoWorldSpaceCameraPos[2];
#define UNITY_MATRIX_VP unity_MatrixVP
#define UNITY_MATRIX_V unity_MatrixV_
#define UNITY_MATRIX_P unity_CameraProjection
#define UNITY_MATRIX_MVP mul(unity_MatrixVP,unity_ObjectToWorld)
#define UNITY_VERTEX_INPUT_INSTANCE_ID uint instanceID : SV_InstanceID;
#define UNITY_VERTEX_OUTPUT_STEREO
#define UNITY_SETUP_INSTANCE_ID(v)
#define UNITY_TRANSFER_INSTANCE_ID(a,b)
#define UNITY_INITIALIZE_OUTPUT(T,o) o=(T)0;
#define UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o)
#define UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i)
#define UNITY_FOG_COORDS(n) float fogCoord : TEXCOORD##n;
#define UNITY_TRANSFER_FOG(o,p) o.fogCoord=(p).z;
#define UNITY_APPLY_FOG(c,col) col.rgb=lerp(unity_FogColor.rgb,col.rgb,saturate(c));
#define UNITY_APPLY_FOG_COLOR(c,col,f) col.rgb=lerp(f.rgb,col.rgb,saturate(c));
#define TRANSFORM_TEX(uv,n) ((uv).xy*n##_ST.xy+n##_ST.zw)
#define UNITY_DECLARE_DEPTH_TEXTURE(n) Texture2D<float4> n; SamplerState sampler##n
#define UNITY_DECLARE_SCREENSPACE_TEXTURE(n) Texture2D<float4> n; SamplerState sampler##n
#define UNITY_SAMPLE_SCREENSPACE_TEXTURE(n,uv) n.Sample(sampler##n,(uv).xy)
#define UNITY_SAMPLE_DEPTH(c) (c).r
#define SAMPLE_DEPTH_TEXTURE(n,uv) tex2D(n,uv).r
#define SAMPLE_DEPTH_TEXTURE_PROJ(n,uv) tex2Dproj(n,uv).r
#define SAMPLE_DEPTH_TEXTURE_LOD(n,uv) tex2Dlod(n,uv).r
#define UNITY_PROJ_COORD(a) a
#define UNITY_SPECCUBE_LOD_STEPS 6
TextureCube<float4> unity_SpecCube0; SamplerState samplerunity_SpecCube0;
#define UNITY_SAMPLE_TEXCUBE_LOD(t,d,l) t.SampleLevel(sampler##t,d,l)
#define UNITY_BRANCH [branch]
#define UNITY_LOOP [loop]
#define UNITY_UNROLL [unroll]
#define UNITY_NEAR_CLIP_VALUE 1.0
#define UNITY_REVERSED_Z 1
float4 UnityObjectToClipPos(float4 v){ return mul(unity_MatrixVP,mul(unity_ObjectToWorld,float4(v.xyz,1))); } float4 UnityObjectToClipPos(float3 v){ return UnityObjectToClipPos(float4(v,1)); }
float4 UnityWorldToClipPos(float3 p){ return mul(unity_MatrixVP,float4(p,1)); }
float3 UnityObjectToWorldNormal(float3 n){ return normalize(mul(n,(float3x3)unity_WorldToObject)); } float3 UnityObjectToWorldDir(float3 d){ return normalize(mul((float3x3)unity_ObjectToWorld,d)); }
float LinearEyeDepth(float z){ return 1.0/(_ZBufferParams.z*z+_ZBufferParams.w); } float Linear01Depth(float z){ return 1.0/(_ZBufferParams.x*z+_ZBufferParams.y); }
float3 ShadeSH9(float4 n){ return n.xyz*.5+.5; } float3 DecodeHDR(float4 d,float4 i){ return d.rgb*i.x; } float3 UnpackNormal(float4 p){ return p.xyz*2-1; }
float3 Shade4PointLights(float4 a,float4 b,float4 c,float3 d,float3 e,float3 f,float3 g,float4 h,float3 p,float3 n){ return a.xyz+d+p*n.x+h.xyz; }
float4 ComputeScreenPos(float4 p){ return p; } float4 ComputeGrabScreenPos(float4 p){ return p; } float4 ComputeNonStereoScreenPos(float4 p){ return p; }
#define COMPUTE_EYEDEPTH(o) o=0
#define V2F_SHADOW_CASTER float4 pos : SV_POSITION
#define TRANSFER_SHADOW_CASTER_NORMALOFFSET(o) o.pos=UnityObjectToClipPos(v.vertex);
#define SHADOW_CASTER_FRAGMENT(i) return 0;
float3 WorldSpaceViewDir(float4 v){ return _WorldSpaceCameraPos-mul(unity_ObjectToWorld,v).xyz; } float3 UnityWorldSpaceViewDir(float3 p){ return _WorldSpaceCameraPos-p; } float3 UnityWorldSpaceLightDir(float3 p){ return _WorldSpaceLightPos0.xyz-p*_WorldSpaceLightPos0.w; }
#endif
