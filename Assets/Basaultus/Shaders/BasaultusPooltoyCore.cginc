// Basaultus pooltoy vinyl + touch squish - shared code
#ifndef BASAULTUS_POOLTOY_CORE
#define BASAULTUS_POOLTOY_CORE

#include "UnityCG.cginc"
#include "AutoLight.cginc"
#include "UnityStandardUtils.cginc"

// ---------------------------------------------------------------------------------------------
// VRChat Material Contacts (SDK 3.10.6+). Layout from Packages/com.vrchat.base/ShaderLibrary/VRCContacts.cginc:
//   _VRChatContact_Transforms_NAME[9] : localToWorld of the collision shapes of the contacting senders
//                                       (nearest first); index 8 = the receiver's own root transform
//   _VRChatContact_Data_NAME[9]       : x = owner playerId (int bits), y = matched-tag bit flags;
//                                       y at index 8 = current number of targets (int bits)
// Declared inline (same names as VRC_CONTACT_DECLARE) so the shader also compiles on older SDKs.
// Two receivers feed it: BasSquishO (other players) and BasSquishS (your own hands).
// ---------------------------------------------------------------------------------------------
#define BAS_CONTACT_BUFFER 9
#define BAS_CONTACT_SELF 8
uniform float4x4 _VRChatContact_Transforms_BasSquishO[BAS_CONTACT_BUFFER];
uniform float4   _VRChatContact_Data_BasSquishO[BAS_CONTACT_BUFFER];
uniform float4x4 _VRChatContact_Transforms_BasSquishS[BAS_CONTACT_BUFFER];
uniform float4   _VRChatContact_Data_BasSquishS[BAS_CONTACT_BUFFER];

sampler2D _MainTex; float4 _MainTex_ST; float4 _Color;
sampler2D _BumpMap; float _BumpScale;
sampler2D _MaskMap;
float _Smoothness, _AOStrength, _SeamDarken;
float _SpecStrength, _Clearcoat, _ClearcoatSmoothness, _FresnelStrength, _EnvStrength, _FakeEnv;
float4 _FakeEnvTop, _FakeEnvHorizon, _FakeEnvBottom, _RimColor;
float _RimStrength, _MinLight, _Wrap;

float _Squish, _SquishStrength, _SquishRadiusScale, _SquishUseContactScale, _SquishFixedRadius;
float _SquishMinRadius, _SquishMaxRadius, _SquishSkirt, _SquishSkirtDepth, _SquishMaxDepth;
float _SquishBulge, _SquishCapsule, _SquishShade, _SquishDebug;

struct DentAccum
{
    float sink;      // deepest dent at this point (m)
    float bulge;     // summed rim bulge (m)
    float3 tilt;     // normal tilt (world)
    float ring;      // debug: closeness to the decoded sender radius
};

DentAccum DentInit()
{
    DentAccum a;
    a.sink = 0; a.bulge = 0; a.tilt = 0; a.ring = 0;
    return a;
}

void DentFromShape(float4x4 m, float3 p, float3 n, inout DentAccum acc)
{
    float3 c  = float3(m._m03, m._m13, m._m23);
    float3 cx = float3(m._m00, m._m10, m._m20);
    float3 cy = float3(m._m01, m._m11, m._m21);
    float3 cz = float3(m._m02, m._m12, m._m22);
    float lx = length(cx), ly = length(cy), lz = length(cz);
    float lmin = min(lx, min(ly, lz));
    float lmax = max(lx, max(ly, lz));
    if (lmax < 1e-6) return;                                  // empty slot
    float r = (_SquishUseContactScale > 0.5) ? lmin : _SquishFixedRadius;
    float rDecoded = clamp(r, _SquishMinRadius, _SquishMaxRadius);
    r = rDecoded * _SquishRadiusScale;
    // capsules: segment along the longest axis
    float3 axis = (ly >= lx && ly >= lz) ? cy / ly : ((lx >= lz) ? cx / lx : cz / lz);
    float hl = (_SquishUseContactScale > 0.5) ? clamp(lmax * _SquishCapsule - lmin, 0, 0.25) : 0;
    float t = clamp(dot(p - c, axis), -hl, hl);
    float3 q = c + axis * t;
    float3 d = p - q;
    float h = -dot(d, n);                                     // shape centre height above the surface point
    float3 lat = d + n * h;                                   // lateral offset in the tangent plane
    float rho = length(lat);
    float3 latDir = (rho > 1e-6) ? lat / rho : float3(0, 0, 0);
    float infl = r * _SquishSkirt;
    acc.ring = max(acc.ring, saturate(1 - abs(length(d) - rDecoded) / 0.004));
    if (rho > infl * 1.6 || h > r + infl || h < -_SquishMaxDepth) return;
    float pen = clamp(r - h, 0, _SquishMaxDepth + r);         // how far the shape dips below the tangent plane
    if (pen <= 0) return;
    // inside the shape footprint: follow the shape's lower surface
    float push = 0, dpush = 0;
    if (rho < r)
    {
        float zs = sqrt(max(r * r - rho * rho, 1e-8));
        push = max(zs - h, 0);
        dpush = (push > 0) ? -rho / max(zs, r * 0.25) : 0;
    }
    // soft membrane falloff around the dent
    float a0 = r * 0.35;
    float tt = saturate((rho - a0) / max(infl - a0, 1e-5));
    float fall = 1 - tt * tt * (3 - 2 * tt);
    float skirt = pen * _SquishSkirtDepth * fall;
    float dskirt = -pen * _SquishSkirtDepth * 6 * tt * (1 - tt) / max(infl - a0, 1e-5);
    float s = max(push, skirt);
    float ds = (push > skirt) ? dpush : dskirt;
    float sc = min(s, _SquishMaxDepth) * _SquishStrength;
    ds = (s < _SquishMaxDepth) ? ds * _SquishStrength : 0;
    // small displaced-volume bulge just outside the falloff
    float br = (rho - infl * 1.05) / max(r, 1e-4);
    float bump = exp(-br * br * 2.0) * min(pen, _SquishMaxDepth) * _SquishBulge * _SquishStrength;
    float dbump = bump * (-4.0 * br / max(r, 1e-4));
    if (sc > acc.sink) acc.sink = sc;
    acc.bulge += bump;
    // surface height H = -sink + bulge ; tilted normal = n - dH/drho * latDir
    acc.tilt += clamp(ds - dbump, -2.5, 2.5) * latDir;
}

DentAccum ComputeDents(float3 wpos, float3 wnrm)
{
    DentAccum acc = DentInit();
    #if !defined(BAS_NO_SQUISH)
    if (_Squish < 0.5) return acc;
    int cO = min(asint(_VRChatContact_Data_BasSquishO[BAS_CONTACT_SELF].y), 8);
    int cS = min(asint(_VRChatContact_Data_BasSquishS[BAS_CONTACT_SELF].y), 8);
    [loop] for (int i = 0; i < 8; i++)
    {
        if (i >= cO) break;
        DentFromShape(_VRChatContact_Transforms_BasSquishO[i], wpos, wnrm, acc);
    }
    [loop] for (int j = 0; j < 8; j++)
    {
        if (j >= cS) break;
        DentFromShape(_VRChatContact_Transforms_BasSquishS[j], wpos, wnrm, acc);
    }
    acc.bulge = min(acc.bulge, _SquishMaxDepth * 0.3);
    #endif
    return acc;
}

// object-space vertex displacement shared by every pass
void ApplySquish(inout float4 vertex, inout float3 normal)
{
    float3 wpos = mul(unity_ObjectToWorld, vertex).xyz;
    float3 wn = normalize(UnityObjectToWorldNormal(normal));
    DentAccum acc = ComputeDents(wpos, wn);
    float disp = acc.bulge - acc.sink;
    if (abs(disp) > 1e-6 || dot(acc.tilt, acc.tilt) > 1e-8)
    {
        wpos += wn * disp;
        float3 wn2 = normalize(wn + acc.tilt);
        vertex.xyz = mul(unity_WorldToObject, float4(wpos, 1)).xyz;
        normal = normalize(mul(wn2, (float3x3)unity_ObjectToWorld));
    }
}

// ---------------------------------------------------------------------------------------------
// Vinyl BRDF
// ---------------------------------------------------------------------------------------------
float D_GGX(float NdotH, float a)
{
    float a2 = a * a;
    float d = NdotH * NdotH * (a2 - 1) + 1;
    return a2 / (UNITY_PI * d * d + 1e-7);
}

float V_SmithJoint(float NdotV, float NdotL, float a)
{
    float k = a * 0.5;
    float gv = NdotV / (NdotV * (1 - k) + k);
    float gl = NdotL / (NdotL * (1 - k) + k);
    return gv * gl / max(4 * NdotV * NdotL, 1e-4);
}

float3 EnvBRDFApprox(float3 f0, float rough, float NoV)
{
    const float4 c0 = float4(-1, -0.0275, -0.572, 0.022);
    const float4 c1 = float4(1, 0.0425, 1.04, -0.04);
    float4 r = rough * c0 + c1;
    float a004 = min(r.x * r.x, exp2(-9.28 * NoV)) * r.x + r.y;
    float2 AB = float2(-1.04, 1.04) * a004 + r.zw;
    return f0 * AB.x + AB.y;
}

float3 DirectVinyl(float3 albedo, float smooth, float3 N, float3 V, float3 L, float3 lightCol)
{
    float3 H = normalize(L + V);
    float NdotL = dot(N, L);
    float wrapped = saturate((NdotL + _Wrap) / (1 + _Wrap));
    float nl = saturate(NdotL);
    float NdotV = max(dot(N, V), 1e-4);
    float NdotH = saturate(dot(N, H));
    float VdotH = saturate(dot(V, H));
    float pr = 1 - smooth;
    float a = max(pr * pr, 0.002);
    float3 f0 = 0.045;
    float3 F = f0 + (1 - f0) * pow(1 - VdotH, 5);
    float3 spec = D_GGX(NdotH, a) * V_SmithJoint(NdotV, nl, a) * F * _SpecStrength;
    float prc = 1 - _ClearcoatSmoothness;
    float ac = max(prc * prc, 0.002);
    float Fc = 0.04 + 0.96 * pow(1 - VdotH, 5);
    float coat = D_GGX(NdotH, ac) * V_SmithJoint(NdotV, nl, ac) * Fc * _Clearcoat;
    float3 diff = albedo * wrapped * (1 - F) * (1 - Fc * _Clearcoat);
    return (diff + (spec + coat) * nl * UNITY_PI) * lightCol;
}

float3 StudioEnv(float3 R)
{
    float y = R.y;
    float3 col = (y > 0) ? lerp(_FakeEnvHorizon.rgb, _FakeEnvTop.rgb, pow(saturate(y), 0.6))
                         : lerp(_FakeEnvHorizon.rgb, _FakeEnvBottom.rgb, pow(saturate(-y), 0.5));
    // two soft boxes (key light upper-front, fill on the side) for that toy-photo reflection
    float k1 = saturate((dot(R, normalize(float3(0.35, 0.8, 0.5))) - 0.82) / 0.12);
    float k2 = saturate((dot(R, normalize(float3(-0.9, 0.25, 0.1))) - 0.88) / 0.08);
    return col + (k1 * k1 * 1.6 + k2 * k2 * 0.7) * _FakeEnvTop.rgb;
}

#endif
