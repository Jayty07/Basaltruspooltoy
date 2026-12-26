// Basaultus pooltoy vinyl: glossy latex/vinyl look (seam normals, stretch wrinkles, soft studio reflections)
// with real-time touch squish driven by VRChat Material Contacts (SDK 3.10.6+).
Shader "Basaultus/Pooltoy Vinyl Squish"
{
    Properties
    {
        [Header(Surface)]
        _MainTex ("Base Color", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        [Normal] _BumpMap ("Normal Map (welds)", 2D) = "bump" {}
        _BumpScale ("Weld Strength", Range(0, 2)) = 1
        [Normal][NoScaleOffset] _WrinkleMap ("Wrinkles (next to the welds)", 2D) = "bump" {}
        _WrinkleStrength ("Wrinkle Strength", Range(0, 3)) = 1
        [NoScaleOffset] _MaskMap ("Mask (R Smoothness, G Seams, B AO)", 2D) = "white" {}
        _Smoothness ("Smoothness Multiplier", Range(0, 1.2)) = 1
        _AOStrength ("Occlusion Strength", Range(0, 1)) = 0.7
        _SeamDarken ("Seam Darkening", Range(0, 1)) = 0.12
        _Metallic ("Metal (plates, blades)", Range(0, 1)) = 0

        [Header(Vinyl Reflections)]
        _SpecStrength ("Specular Strength", Range(0, 2)) = 1
        _Clearcoat ("Clearcoat Strength", Range(0, 1)) = 0.35
        _ClearcoatSmoothness ("Clearcoat Smoothness", Range(0.5, 1)) = 0.93
        _FresnelStrength ("Fresnel / Reflection Strength", Range(0, 2)) = 1
        _EnvStrength ("Reflection Probe Strength", Range(0, 2)) = 1
        _FakeEnv ("Studio Reflection Fallback", Range(0, 1)) = 0.6
        _FakeEnvTop ("Studio Top", Color) = (1, 0.97, 0.95, 1)
        _FakeEnvHorizon ("Studio Horizon", Color) = (0.55, 0.52, 0.52, 1)
        _FakeEnvBottom ("Studio Bottom", Color) = (0.12, 0.11, 0.11, 1)
        _RimColor ("Rim Color", Color) = (1, 0.95, 0.95, 1)
        _RimStrength ("Rim Strength", Range(0, 1)) = 0.15
        _Wrap ("Soft Light Wrap", Range(0, 0.5)) = 0.15
        _MinLight ("Minimum Ambient", Range(0, 0.5)) = 0.08

        [Header(Latex Drone (light lines, and the latex spreading over the vinyl))]
        [Toggle(_DRONE)] _Drone ("Latex Drone", Float) = 0
        [NoScaleOffset] _GlowMap ("Light Lines (distance to the nearest line)", 2D) = "black" {}
        [HDR] _GlowColor ("Light Color", Color) = (1.9, 0.42, 0.03, 1)
        _Glow ("Lights Coming Up", Range(0, 1)) = 1
        _GlowOn ("Lights Switch", Range(0, 1)) = 1
        _GlowPulse ("Pulse From the Chest", Range(0, 2)) = 0.7
        _GlowVoice ("Voice (set by the animator)", Range(0, 1)) = 0
        _GlowVoiceGain ("How Much Your Voice Lights It Up", Range(0, 8)) = 1.2
        [Toggle] _GlowMeter ("Rings Show Your Voice (horns)", Float) = 0
        _Spread ("Latex Spread (Base Color alpha = how near the chest)", Range(0, 1)) = 1
        [NoScaleOffset] _VinylTex ("Vinyl Below: Color", 2D) = "white" {}
        _VinylTint ("Vinyl Below: Tint", Color) = (1, 1, 1, 1)
        [NoScaleOffset] _VinylMask ("Vinyl Below: Mask", 2D) = "white" {}
        _VinylSmoothness ("Vinyl Below: Smoothness", Range(0, 1.2)) = 1
        [Normal][NoScaleOffset] _VinylBump ("Vinyl Below: Normal Map", 2D) = "bump" {}

        [Header(Touch Squish  VRChat Material Contacts)]
        [Toggle] _Squish ("Enable Squish", Float) = 1
        _SquishStrength ("Squish Strength", Range(0, 2)) = 1
        _SquishRadiusScale ("Dent Size Multiplier", Range(0.5, 5)) = 2.2
        [Toggle] _SquishUseContactScale ("Use Sender Size", Float) = 1
        _SquishFixedRadius ("Fixed Sender Radius (m)", Range(0.005, 0.2)) = 0.03
        _SquishMinRadius ("Min Sender Radius (m)", Range(0.002, 0.1)) = 0.015
        _SquishMaxRadius ("Max Sender Radius (m)", Range(0.02, 0.4)) = 0.12
        _SquishSkirt ("Soft Falloff (x size)", Range(1, 4)) = 2.2
        _SquishSkirtDepth ("Falloff Depth", Range(0, 1)) = 0.55
        _SquishMaxDepth ("Max Dent Depth (m)", Range(0, 0.3)) = 0.08
        _SquishBulge ("Rim Bulge", Range(0, 0.5)) = 0.12
        _SquishCapsule ("Capsule Length Factor", Range(0, 1)) = 0.5
        _SquishShade ("Dent Shading", Range(0, 1)) = 0.6
        [Enum(Off,0,Dents,1,Sender Spheres,2)] _SquishDebug ("Debug View", Float) = 0
        [Header(Depth Squish (anything without a contact))]
        [Toggle] _DepthSquish ("Enable Depth Squish", Float) = 1
        _DepthSquishRange ("Touch Range (m)", Range(0.01, 0.15)) = 0.05
        _DepthSquishStrength ("Depth Squish Strength", Range(0, 1.5)) = 0.8
        _DepthSquishAOMin ("Ignore Crevices Below AO", Range(0, 1)) = 0.5
        [Header(Inside Blackout (set by the animator for your own view))]
        [Toggle] _InsideBlackout ("Black Inside the Body", Float) = 0
        [HideInInspector] _PortalArmL ("Limb Portal ArmL", Float) = 0
        [HideInInspector] _PortalArmR ("Limb Portal ArmR", Float) = 0
        [HideInInspector] _PortalLegL ("Limb Portal LegL", Float) = 0
        [HideInInspector] _PortalLegR ("Limb Portal LegR", Float) = 0
        [HideInInspector] _PortalShoulderL ("Limb Portal ShoulderL", Float) = 0
        [HideInInspector] _PortalShoulderR ("Limb Portal ShoulderR", Float) = 0
    }

    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" "VRCFallback"="Standard" }

        // ------------------------------------------------------------------ main light, ambient, reflections
        Pass
        {
            Name "FORWARD"
            Tags { "LightMode"="ForwardBase" }
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdbase
            #pragma shader_feature_local _DRONE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "BasaultusPooltoyCore.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD2;                  // limb portals: distance past the arm cuts (L, R)
                float2 uv3 : TEXCOORD3;                  // and past the leg cuts (L, R)
                float2 uv4 : TEXCOORD4;                  // and past the shoulder cuts (L, R)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 nOrig : TEXCOORD2;
                float4 tOrig : TEXCOORD3;
                float3 posOrig : TEXCOORD4;
                float3 vlight : TEXCOORD5;
                SHADOW_COORDS(6)
                UNITY_FOG_COORDS(7)
                float dsink : TEXCOORD8;
                float4 portal : TEXCOORD9;
                float2 portal2 : TEXCOORD10;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posOrig = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.nOrig = UnityObjectToWorldNormal(v.normal);
                o.tOrig = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                float3 nTmp = v.normal;
                o.dsink = ApplySquishVisible(v.vertex, nTmp, v.uv);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.portal = float4(v.uv2, v.uv3); o.portal2 = v.uv4;
                o.vlight = 0;
                #ifdef VERTEXLIGHT_ON
                o.vlight = Shade4PointLights(unity_4LightPosX0, unity_4LightPosY0, unity_4LightPosZ0,
                    unity_LightColor[0].rgb, unity_LightColor[1].rgb, unity_LightColor[2].rgb, unity_LightColor[3].rgb,
                    unity_4LightAtten0, o.worldPos, o.nOrig);
                #endif
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                BAS_PORTAL_CLIP(i.portal, i.portal2)
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 baseTex = tex2D(_MainTex, i.uv) * _Color;
                float4 mask = tex2D(_MaskMap, i.uv);
                float3 albedo = baseTex.rgb * (1 - _SeamDarken * mask.g);
                float smooth = saturate(mask.r * _Smoothness);
                float3 nTS = VinylNormal(i.uv);
                #if defined(_DRONE)
                float2 drone = DroneSkin(i.uv, 1 - baseTex.a, albedo, smooth, nTS);            // how much latex is here, and how far this spot is from the chest
                #endif
                float3 metal = albedo * _Metallic; albedo *= 1 - 0.8 * _Metallic;       // metal: its colour goes into the reflection instead

                // per-pixel dent shading (smooth even on a coarse mesh)
                float3 n0 = normalize(i.nOrig);
                DentAccum dent = ComputeDents(i.posOrig, n0);
                dent.sink = max(dent.sink, i.dsink);
                float3 nGeo = normalize(n0 + dent.tilt);
                float3 T = normalize(i.tOrig.xyz - nGeo * dot(i.tOrig.xyz, nGeo));
                float3 B = cross(nGeo, T) * i.tOrig.w;
                float3 N = normalize(nTS.x * T + nTS.y * B + nTS.z * nGeo);

                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                float NdotV = max(dot(N, V), 1e-4);
                float aoDent = 1 - _SquishShade * 0.4 * saturate(dent.sink / max(_SquishMaxDepth * 0.5, 1e-4));
                float ao = lerp(1, mask.b, _AOStrength) * aoDent;

                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                float3 direct = DirectVinyl(albedo, smooth, N, V, L, _LightColor0.rgb * atten);

                float3 ambient = max(ShadeSH9(float4(N, 1)), _MinLight);
                float lightLevel = clamp(dot(ambient, float3(0.3, 0.59, 0.11)) + dot(_LightColor0.rgb, float3(0.3, 0.59, 0.11)) * 0.5, 0.15, 1.5);

                // reflections: probe + studio fallback for worlds with dark / missing probes
                float3 R = reflect(-V, N);
                float pr = 1 - smooth;
                float mip = pr * (1.7 - 0.7 * pr) * UNITY_SPECCUBE_LOD_STEPS;
                float3 probe = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, mip), unity_SpecCube0_HDR);
                float probeLum = dot(probe, float3(0.3, 0.59, 0.11));
                float3 env = probe * _EnvStrength + StudioEnv(R) * lightLevel * _FakeEnv * saturate(1 - probeLum * 1.5);
                float3 envSpec = env * EnvBRDFApprox(0.045, pr, NdotV) * _FresnelStrength * _SpecStrength;
                envSpec += env * metal * (EnvBRDFApprox(1.0, pr, NdotV) - EnvBRDFApprox(0.0, pr, NdotV));
                float prc = 1 - _ClearcoatSmoothness;
                float mipc = prc * (1.7 - 0.7 * prc) * UNITY_SPECCUBE_LOD_STEPS;
                float3 probeC = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, R, mipc), unity_SpecCube0_HDR);
                float3 envC = probeC * _EnvStrength + StudioEnv(R) * lightLevel * _FakeEnv * saturate(1 - probeLum * 1.5);
                float3 coatSpec = envC * EnvBRDFApprox(0.04, prc, NdotV) * _Clearcoat * basCoat * _FresnelStrength;

                float rim = pow(1 - NdotV, 4) * _RimStrength * lightLevel;
                float3 col = direct + albedo * (ambient + i.vlight) * ao + (envSpec + coatSpec) * lerp(1, ao, 0.6) + _RimColor.rgb * rim;
                #if defined(_DRONE)
                col += DroneLight(i.uv, drone);
                #endif

                if (_SquishDebug > 0.5 && _SquishDebug < 1.5)
                    col = lerp(col, float3(1, 0.1, 0.1), saturate(dent.sink * 80)) + float3(0, 1, 0.2) * saturate(dent.bulge * 300);
                else if (_SquishDebug > 1.5)
                    col = lerp(col, float3(1, 0.9, 0), dent.ring);

                UNITY_APPLY_FOG(i.fogCoord, col);
                return float4(col, 1);
            }
            ENDCG
        }

        // ------------------------------------------------------------------ extra lights
        // Inside blackout: the body's inside faces in solid black. From outside they're always behind the outer surface, so
        // nothing shows; with the camera inside the body they're the nearest thing, so the view goes black instead of seeing
        // through the vinyl. On only for your own first-person view (the animator sets _InsideBlackout locally); never in
        // mirrors or the VRChat camera.
        Pass
        {
            Name "INSIDE"
            Tags { "LightMode"="ForwardBase" }
            Cull Front
            ZWrite On
            ZTest LEqual
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vertIn
            #pragma fragment fragIn
            #pragma multi_compile_instancing
            #include "BasaultusPooltoyCore.cginc"
            float _InsideBlackout;
            uniform float _VRChatCameraMode;
            struct appdataIn { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv2 : TEXCOORD2; float2 uv3 : TEXCOORD3; float2 uv4 : TEXCOORD4; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2fIn { float4 pos : SV_POSITION; float4 portal : TEXCOORD0; float2 portal2 : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            v2fIn vertIn(appdataIn v)
            {
                v2fIn o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2fIn, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                if (_InsideBlackout < 0.5 || _VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5)
                {
                    o.pos = float4(0, 0, 0, 1);          // off: every triangle collapses to a point and draws nothing
                    return o;
                }
                ApplySquish(v.vertex, v.normal);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.portal = float4(v.uv2, v.uv3); o.portal2 = v.uv4;
                return o;
            }
            fixed4 fragIn(v2fIn i) : SV_Target { BAS_PORTAL_CLIP(i.portal, i.portal2) return fixed4(0, 0, 0, 1); }
            ENDCG
        }

        Pass
        {
            Name "FORWARD_DELTA"
            Tags { "LightMode"="ForwardAdd" }
            Blend One One
            ZWrite Off
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_fwdadd_fullshadows
            #pragma shader_feature_local _DRONE
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "BasaultusPooltoyCore.cginc"
            #include "Lighting.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float4 tangent : TANGENT;
                float2 uv : TEXCOORD0;
                float2 uv2 : TEXCOORD2;                  // limb portals: distance past the arm cuts (L, R)
                float2 uv3 : TEXCOORD3;                  // and past the leg cuts (L, R)
                float2 uv4 : TEXCOORD4;                  // and past the shoulder cuts (L, R)
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                float4 pos : SV_POSITION;
                float2 uv : TEXCOORD0;
                float3 worldPos : TEXCOORD1;
                float3 nOrig : TEXCOORD2;
                float4 tOrig : TEXCOORD3;
                float3 posOrig : TEXCOORD4;
                SHADOW_COORDS(5)
                UNITY_FOG_COORDS(6)
                float dsink : TEXCOORD7;
                float4 portal : TEXCOORD8;
                float2 portal2 : TEXCOORD9;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.posOrig = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.nOrig = UnityObjectToWorldNormal(v.normal);
                o.tOrig = float4(UnityObjectToWorldDir(v.tangent.xyz), v.tangent.w * unity_WorldTransformParams.w);
                float3 nTmp = v.normal;
                o.dsink = ApplySquishVisible(v.vertex, nTmp, v.uv);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.portal = float4(v.uv2, v.uv3); o.portal2 = v.uv4;
                TRANSFER_SHADOW(o);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                BAS_PORTAL_CLIP(i.portal, i.portal2)
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float4 baseTex = tex2D(_MainTex, i.uv) * _Color;
                float4 mask = tex2D(_MaskMap, i.uv);
                float3 albedo = baseTex.rgb * (1 - _SeamDarken * mask.g);
                float smooth = saturate(mask.r * _Smoothness);
                float3 nTS = VinylNormal(i.uv);
                #if defined(_DRONE)
                DroneSkin(i.uv, 1 - baseTex.a, albedo, smooth, nTS);
                #endif
                albedo *= 1 - 0.8 * _Metallic;
                float3 n0 = normalize(i.nOrig);
                DentAccum dent = ComputeDents(i.posOrig, n0);
                dent.sink = max(dent.sink, i.dsink);
                float3 nGeo = normalize(n0 + dent.tilt);
                float3 T = normalize(i.tOrig.xyz - nGeo * dot(i.tOrig.xyz, nGeo));
                float3 B = cross(nGeo, T) * i.tOrig.w;
                float3 N = normalize(nTS.x * T + nTS.y * B + nTS.z * nGeo);
                float3 V = normalize(_WorldSpaceCameraPos - i.worldPos);
                #if defined(POINT) || defined(SPOT) || defined(POINT_COOKIE)
                float3 L = normalize(_WorldSpaceLightPos0.xyz - i.worldPos);
                #else
                float3 L = normalize(_WorldSpaceLightPos0.xyz);
                #endif
                UNITY_LIGHT_ATTENUATION(atten, i, i.worldPos);
                float3 col = DirectVinyl(albedo, smooth, N, V, L, _LightColor0.rgb * atten);
                UNITY_APPLY_FOG_COLOR(i.fogCoord, col, float4(0, 0, 0, 0));
                return float4(col, 1);
            }
            ENDCG
        }

        // ------------------------------------------------------------------ shadows follow the dents too
        Pass
        {
            Name "SHADOWCASTER"
            Tags { "LightMode"="ShadowCaster" }
            CGPROGRAM
            #pragma target 4.5
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_shadowcaster
            #pragma multi_compile_instancing
            #include "BasaultusPooltoyCore.cginc"

            struct appdata
            {
                float4 vertex : POSITION;
                float3 normal : NORMAL;
                float2 uv2 : TEXCOORD2;
                float2 uv3 : TEXCOORD3;
                float2 uv4 : TEXCOORD4;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };

            struct v2f
            {
                V2F_SHADOW_CASTER;
                float4 portal : TEXCOORD1;
                float2 portal2 : TEXCOORD2;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                ApplySquish(v.vertex, v.normal);
                o.portal = float4(v.uv2, v.uv3); o.portal2 = v.uv4;
                TRANSFER_SHADOW_CASTER_NORMALOFFSET(o)
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                BAS_PORTAL_CLIP(i.portal, i.portal2)
                SHADOW_CASTER_FRAGMENT(i)
            }
            ENDCG
        }
    }
    FallBack "Standard"
}
