// "Printed Eye View": in VR, each of your eyes sees from the printed eye on that side of the snout (about 20 cm apart instead
// of ~6.3 cm), looking straight ahead the way the head faces.
// VRChat never lets an avatar move the real camera, so this re-creates each eye's view from the picture your real eye already
// rendered plus the scene's depth buffer: for every pixel it follows the ray from the printed eye's position through the
// depth buffer (screen-space ray march) and shows what that ray hits. Things the real eye couldn't see (behind close edges)
// fall back to the nearest visible pixel, and pixels outside what the headset rendered come out dark.
// Needs the camera depth texture: the setup adds a tiny depth-only directional light with the effect so every world has one.
// Rendered only for the wearer's own eyes (camera inside the sphere, no mirrors / VRChat cameras; the setup also enables it
// only on the local client). Desktop has no separate eyes, so it does nothing there unless Desktop Preview is set.
Shader "Basaultus/Printed Eye View"
{
    Properties
    {
        _HalfSpread ("Half Eye Spread (metres, set by the setup)", Float) = 0.12
        _EyeLeft ("Left Printed Eye (offset from the head, metres, set by the setup)", Vector) = (0, 0, 0, 0)
        _EyeRight ("Right Printed Eye (offset from the head, metres, set by the setup)", Vector) = (0, 0, 0, 0)
        _EyeOutward ("Eyes Turned Outward (degrees)", Range(0, 45)) = 18
        _FollowHead ("Look Where The Head Faces (0 = where you look)", Range(0, 1)) = 1
        _Steps ("Ray Steps", Range(8, 96)) = 48
        _Thickness ("Surface Thickness (m)", Range(0.02, 2)) = 0.25
        _Strength ("Strength", Range(0, 1)) = 1
        [Enum(Off,0,Left Eye,1,Right Eye,2)] _DesktopPreview ("Desktop Preview (testing only)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay+40" "RenderType"="Overlay" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        GrabPass { "_BasEyeViewGrab" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "BasaultusEyeView.cginc"

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_BasEyeViewGrab);
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Steps, _Thickness;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; float4 grab : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.grab = ComputeGrabScreenPos(o.pos);
                return o;
            }

            float3 Grab(float2 uv) { return UNITY_SAMPLE_SCREENSPACE_TEXTURE(_BasEyeViewGrab, uv).rgb; }

            // project a world point into the current eye: x,y = depth-texture uv, z = grab uv.x, w = grab uv.y ; returns eye depth
            float Project(float3 p, out float2 duv, out float2 guv)
            {
                float4 c = mul(UNITY_MATRIX_VP, float4(p, 1));
                float w = max(c.w, 1e-5);
                duv = ComputeScreenPos(c).xy / w;
                guv = ComputeGrabScreenPos(c).xy / w;
                return c.w;
            }

            float SceneDepth(float2 duv) { return LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, duv)); }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (!BasEyeActive()) discard;
                float scaleLen = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 center0 = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                if (distance(_WorldSpaceCameraPos, center0) > scaleLen * 0.95) discard;     // only from inside: the wearer's eyes

                float3 eye, R, U, F, camR, camU, camF;
                BasEyeFrame(eye, R, U, F, camR, camU, camF);
                float3 d = normalize(i.worldPos - _WorldSpaceCameraPos);
                float3 dir = normalize(dot(d, camR) * R + dot(d, camU) * U + dot(d, camF) * F);   // same pixel, from the printed eye

                float2 baseGuv = i.grab.xy / i.grab.w;
                float tMin = 0.02, tMax = _ProjectionParams.z * 0.98;
                float ratio = pow(tMax / tMin, 1.0 / max(_Steps, 1.0));
                float t = tMin, prevT = tMin;
                bool hit = false;
                float2 duv, guv;
                [loop] for (int k = 0; k < 96; k++)
                {
                    if (k >= (int)_Steps) break;
                    t *= ratio;
                    float sz = Project(eye + dir * t, duv, guv);
                    if (sz <= 0 || any(duv < 0) || any(duv > 1)) { prevT = t; continue; }
                    float diff = sz - SceneDepth(duv);
                    if (diff > 0 && diff < _Thickness + 0.02 * sz)
                    {
                        // refine between the last free sample and this one
                        float a = prevT, b = t;
                        [unroll] for (int r = 0; r < 6; r++)
                        {
                            float m = 0.5 * (a + b);
                            float2 du2, gu2;
                            float s2 = Project(eye + dir * m, du2, gu2);
                            if (s2 - SceneDepth(du2) > 0) b = m; else a = m;
                        }
                        Project(eye + dir * b, duv, guv);
                        hit = true;
                        break;
                    }
                    prevT = t;
                }
                if (!hit) Project(eye + dir * tMax, duv, guv);                                 // nothing closer: far away / sky
                float inside = all(guv >= 0) && all(guv <= 1) ? 1.0 : 0.0;
                float3 col = Grab(saturate(guv)) * inside;
                return float4(col, 1);
            }
            ENDCG
        }
    }
}
