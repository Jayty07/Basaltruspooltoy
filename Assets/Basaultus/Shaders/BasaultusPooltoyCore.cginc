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
// One receiver per body region feeds it (BasaultusSquishRegions.cginc, generated): each brings its 8 nearest touches, so
// up to 8 x regions touches at once. A region's receiver transform is scaled to the region's size, so the shader only
// runs a region's touches for points near that region.
// ---------------------------------------------------------------------------------------------
#define BAS_CONTACT_BUFFER 9
#define BAS_CONTACT_SELF 8
#include "BasaultusSquishRegions.cginc"
#define BAS_REGION_DECLARE(N) uniform float4x4 _VRChatContact_Transforms_##N[BAS_CONTACT_BUFFER]; uniform float4 _VRChatContact_Data_##N[BAS_CONTACT_BUFFER];
BAS_SQUISH_REGIONS_DECLARE
// region gate: [8] = the receiver's own transform (its scale = the region's reach); unscaled (1) or missing -> no gate
#define BAS_REGION_APPLY(N, p, n, acc) \
    { \
        int cnt_ = min(asint(_VRChatContact_Data_##N[BAS_CONTACT_SELF].y), 8); \
        if (cnt_ > 0) \
        { \
            float4x4 rm_ = _VRChatContact_Transforms_##N[BAS_CONTACT_SELF]; \
            float rb_ = length(float3(rm_._m00, rm_._m10, rm_._m20)); \
            bool gate_ = rb_ > 0.05 && abs(rb_ - 1.0) > 0.002; \
            if (!gate_ || distance(p, float3(rm_._m03, rm_._m13, rm_._m23)) < rb_ * 1.15 + 0.1) \
            { \
                [loop] for (int k_ = 0; k_ < cnt_; k_++) DentFromShape(_VRChatContact_Transforms_##N[k_], p, n, acc); \
            } \
        } \
    }

sampler2D _MainTex; float4 _MainTex_ST; float4 _Color;
sampler2D _BumpMap; float _BumpScale;
sampler2D _WrinkleMap; float _WrinkleStrength;
sampler2D _MaskMap;
float _Smoothness, _AOStrength, _SeamDarken, _Metallic;
float _SpecStrength, _Clearcoat, _ClearcoatSmoothness, _FresnelStrength, _EnvStrength, _FakeEnv;
float4 _FakeEnvTop, _FakeEnvHorizon, _FakeEnvBottom, _RimColor;
float _RimStrength, _MinLight, _Wrap;

float _Squish, _SquishStrength, _SquishRadiusScale, _SquishUseContactScale, _SquishFixedRadius;
float _SquishMinRadius, _SquishMaxRadius, _SquishSkirt, _SquishSkirtDepth, _SquishMaxDepth;
float _SquishBulge, _SquishCapsule, _SquishShade, _SquishDebug;
float _DepthSquish, _DepthSquishRange, _DepthSquishStrength, _DepthSquishAOMin;
uniform float _VRChatMirrorMode;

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
    BAS_SQUISH_REGIONS_APPLY(wpos, wnrm, acc)
    acc.bulge = min(acc.bulge, _SquishMaxDepth * 0.3);
    #endif
    return acc;
}

// ---------------------------------------------------------------------------------------------
// Depth squish: anything else pressing in (world props, floors, walls, other avatars' tails or props, anything without a
// contact). Uses the camera depth texture: where some other surface sits just in front of a point on the body (closer to
// the camera by less than the touch range), the body there is pushed in by about that much. Seen from every camera on
// its own, both eyes in VR are checked together so they agree. Only in the visible passes (the depth texture itself is
// drawn with the shadow-caster pass, which must not read it), never in mirrors (their depth isn't this camera's).
// Crevices (low baked AO) are left out so the body's own folds and spikes don't dent it.
// ---------------------------------------------------------------------------------------------
// ---------------------------------------------------------------------------------------------
// Limb portals: each vertex carries its signed distance (m, rest pose) past each limb's cut plane, baked into UV2 (arms L, R)
// and UV3 (legs L, R) and UV4 (shoulders L, R) by the builder; everything else carries 0 or less. With a limb's portal on, whatever lies past its cut
// is discarded per pixel, so the cut is a clean plane that follows the limb, inflated or not. Meshes without the data never clip.
// ---------------------------------------------------------------------------------------------
float _PortalArmL, _PortalArmR, _PortalLegL, _PortalLegR, _PortalShoulderL, _PortalShoulderR;
#define BAS_PORTAL_CLIP(p, q) if ((_PortalArmL > 0.5 && (p).x > 1e-5) || (_PortalArmR > 0.5 && (p).y > 1e-5) || (_PortalLegL > 0.5 && (p).z > 1e-5) || \
                                  (_PortalLegR > 0.5 && (p).w > 1e-5) || (_PortalShoulderL > 0.5 && (q).x > 1e-5) || (_PortalShoulderR > 0.5 && (q).y > 1e-5)) discard;

UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);

float BasRawDepth(float2 uv, int eye)
{
#if defined(UNITY_STEREO_INSTANCING_ENABLED) || defined(UNITY_STEREO_MULTIVIEW_ENABLED)
    return UNITY_SAMPLE_TEX2DARRAY_LOD(_CameraDepthTexture, float3(uv, eye), 0).r;
#else
    #if defined(UNITY_SINGLE_PASS_STEREO)
    uv = uv * float2(0.5, 1) + float2(0.5 * eye, 0);
    #endif
    return tex2Dlod(_CameraDepthTexture, float4(uv, 0, 0)).r;
#endif
}

float BasDepthGapEye(float3 wpos, float3 wn, float4x4 vp, float3 cam, int eye)
{
    float3 toCam = cam - wpos;
    float facing = dot(wn, toCam) / max(length(toCam), 1e-5);
    if (facing < 0.05) return 0;
    float4 cp = mul(vp, float4(wpos, 1));
    if (cp.w <= 1e-3) return 0;
    float2 uv = (cp.xy / cp.w) * float2(0.5, 0.5 * _ProjectionParams.x) + 0.5;
    if (any(uv < 0.001) || any(uv > 0.999)) return 0;
    float gap = cp.w - LinearEyeDepth(BasRawDepth(uv, eye));   // > 0: something sits in front of this point
    float range = max(_DepthSquishRange, 0.005);
    if (gap < 0.004 || gap > range) return 0;
    return gap * (1 - smoothstep(range * 0.6, range, gap)) * saturate(facing * 3);
}

float DepthDent(float3 wpos, float3 wn, float ao)
{
    if (_DepthSquish < 0.5 || _Squish < 0.5 || _VRChatMirrorMode > 0.5) return 0;
    float g;
    #if defined(USING_STEREO_MATRICES)
    g = max(BasDepthGapEye(wpos, wn, unity_StereoMatrixVP[0], unity_StereoWorldSpaceCameraPos[0], 0),
            BasDepthGapEye(wpos, wn, unity_StereoMatrixVP[1], unity_StereoWorldSpaceCameraPos[1], 1));
    #else
    g = BasDepthGapEye(wpos, wn, UNITY_MATRIX_VP, _WorldSpaceCameraPos, 0);
    #endif
    return min(g, _SquishMaxDepth) * _DepthSquishStrength * smoothstep(_DepthSquishAOMin, _DepthSquishAOMin + 0.25, ao);
}

// object-space vertex displacement shared by every pass (contacts only)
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

// visible passes: contact dents + depth dents; returns the depth dent (m) for shading
float ApplySquishVisible(inout float4 vertex, inout float3 normal, float2 uv)
{
    float3 wpos0 = mul(unity_ObjectToWorld, vertex).xyz;
    float3 wn0 = normalize(UnityObjectToWorldNormal(normal));
    float ao = tex2Dlod(_MaskMap, float4(uv, 0, 0)).b;
    float dd = DepthDent(wpos0, wn0, ao);
    ApplySquish(vertex, normal);
    if (dd > 1e-5)
    {
        float3 w = mul(unity_ObjectToWorld, vertex).xyz - wn0 * dd;
        vertex.xyz = mul(unity_WorldToObject, float4(w, 1)).xyz;
    }
    return dd;
}


// ---------------------------------------------------------------------------------------------
// Vinyl BRDF
// ---------------------------------------------------------------------------------------------
// the welds, plus the folds the vinyl makes next to them: those pull flat as he fills up and deepen as he goes limp (the animator sets the strength)
float3 VinylNormal(float2 uv)
{
    float3 weld = UnpackScaleNormal(tex2D(_BumpMap, uv), _BumpScale);
    float3 fold = UnpackNormal(tex2D(_WrinkleMap, uv));
    return normalize(float3(weld.xy / max(weld.z, 0.05) + fold.xy / max(fold.z, 0.05) * _WrinkleStrength, 1));
}

static float basCoat = 1;                                   // how much of the clear coat is on this spot (the drone's satin panels have none)

// ---------------------------------------------------------------------------------------------
// Latex drone: black latex with lines of light. _Spread lets it grow over the vinyl from the chest outwards, hexagon by hexagon: the base colour's
// alpha holds for every hexagon how near the chest it is. One flips when the front passes it, flares up in the light's colour and settles to black.
// The lines are stored as the distance to their edge (0.5 = the edge, 1.6 cm of the model either way), so they stay sharp at any size.
// ---------------------------------------------------------------------------------------------
#if defined(_DRONE)
sampler2D _GlowMap, _VinylTex, _VinylMask, _VinylBump;
float4 _GlowColor, _VinylTint;
float _Glow, _GlowOn, _GlowPulse, _GlowVoice, _GlowVoiceGain, _GlowMeter, _Spread, _VinylSmoothness;

// way = how far from the chest this spot is (0..1). Mixes the vinyl below back in where the latex hasn't arrived yet; returns how much latex is here, and way
float2 DroneSkin(float2 uv, float way, inout float3 albedo, inout float smooth, inout float3 nTS)
{
    float satin = smoothstep(0.6, 0.9, smooth);              // the satin panels have no clear coat
    float latex = 1;
    float3 vinyl = tex2D(_VinylTex, uv).rgb * _VinylTint.rgb;
    float vinylSmooth = saturate(tex2D(_VinylMask, uv).r * _VinylSmoothness);
    float3 vinylNormal = UnpackNormal(tex2D(_VinylBump, uv));
    if (_Spread < 0.9995)
    {
        latex = smoothstep(0, 0.012, _Spread * 1.25 - way);
        albedo = lerp(vinyl, albedo, latex);
        smooth = lerp(vinylSmooth, smooth, latex);
        nTS = normalize(lerp(vinylNormal, nTS, latex));
    }
    basCoat = lerp(0.6, satin, latex);
    return float2(latex, way);
}

float3 DroneLight(float2 uv, float2 drone)
{
    float v = tex2D(_GlowMap, uv).r;
    float edge = max(fwidth(v), 1e-4);
    float lit = saturate((v - 0.5) / edge + 0.5);
    float away = max(0.5 - v, 0) * 3.2;                     // cm from the line
    float halo = max(exp(-away * 1.4) - 0.107, 0) * 0.12;
    float breath = 0.82 + 0.18 * sin(_Time.y * 1.3);
    float run = (drone.y - (frac(_Time.y / 7.0) * 1.7 - 0.15)) * 13.0;
    float body = breath + exp(-run * run) * _GlowPulse + _GlowVoice * _GlowVoiceGain;
    float rings = breath * 0.35 + 1.5 * smoothstep(0, 0.05, _GlowVoice - 0.02 - saturate((uv.y - 0.25) / 0.75) * 0.5);        // one after the other, base to tip
    float power = _Glow * _GlowOn * lerp(body, rings, _GlowMeter);
    float fresh = _Spread * 1.25 - drone.y;                 // hexagons that have just flipped flare up
    float flare = _Spread < 0.9995 && _Spread > 0.0005 ? exp(-max(fresh, 0) * 26.0) * 0.9 : 0;
    return _GlowColor.rgb * drone.x * ((lit + halo * (1 - lit)) * power + flare);
}
#endif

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
    float coat = D_GGX(NdotH, ac) * V_SmithJoint(NdotV, nl, ac) * Fc * _Clearcoat * basCoat;
    float3 diff = albedo * wrapped * (1 - F) * (1 - Fc * _Clearcoat * basCoat);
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
