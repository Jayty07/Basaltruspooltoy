// "Blindness": the wearer sees nothing (black), except
//   - near your hands: the world within a hand's reach shows dimly, brighter right up against your hand (touch vision);
//   - sound waves: rings expand from other players' heads, bodies, hands and feet (within VRChat's 3 m contact range) and
//     outline whatever they pass over; a body part only sends rings while it moves faster than a threshold (the animator
//     feeds _GateHead/_GateTorso/_GateHand/_GateFoot from contact Sender Velocity); your own voice sends rings from your head.
// Positions come from VRChat Material Contacts (BasBlindO = other players, BasBlindS = your own hands); the world position of
// each pixel comes from the camera depth texture (the setup adds a tiny depth light so every world has one).
// Only for the wearer's own view: camera inside the sphere, no mirrors / VRChat cameras, enabled locally only by the setup.
Shader "Basaultus/Blindness"
{
    Properties
    {
        _Strength ("Strength", Range(0, 1)) = 1
        _TouchRadius ("Touch Reach (metres, set by the setup)", Float) = 0.3
        _TouchColor ("Touch Tint", Color) = (1, 1, 1, 1)
        _WaveColor ("Sound Wave Color", Color) = (0.55, 0.78, 1, 1)
        _WaveRate ("Waves per Second", Range(0.1, 3)) = 0.8
        _WaveRange ("Wave Range (metres)", Float) = 2
        _WaveWidth ("Wave Width (metres)", Float) = 0.08
        _VoiceRange ("Voice Wave Range (metres)", Float) = 4
        _GateHead ("Gate Head", Range(0, 1)) = 0
        _GateTorso ("Gate Torso", Range(0, 1)) = 0
        _GateHand ("Gate Hands", Range(0, 1)) = 0
        _GateFoot ("Gate Feet", Range(0, 1)) = 0
        _Voice ("Voice Level", Range(0, 1)) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay+60" "RenderType"="Overlay" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        GrabPass { "_BasBlindGrab" }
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

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_BasBlindGrab);
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float _Strength, _TouchRadius, _WaveRate, _WaveRange, _WaveWidth, _VoiceRange;
            float _GateHead, _GateTorso, _GateHand, _GateFoot, _Voice;
            float4 _TouchColor, _WaveColor;
            uniform float _VRChatMirrorMode;
            uniform float _VRChatCameraMode;
            // VRChat Material Contacts (8 nearest senders + the receiver's own transform at index 8; [8].y = count)
            uniform float4x4 _VRChatContact_Transforms_BasBlindO[9];
            uniform float4   _VRChatContact_Data_BasBlindO[9];
            uniform float4x4 _VRChatContact_Transforms_BasBlindS[9];
            uniform float4   _VRChatContact_Data_BasBlindS[9];

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; float4 grab : TEXCOORD1; float4 scr : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.grab = ComputeGrabScreenPos(o.pos);
                o.scr = ComputeScreenPos(o.pos);
                return o;
            }

            float Hash(float x) { return frac(sin(x * 12.9898 + 4.1414) * 43758.5453); }
            float Ring(float dist, float phase, float range)
            {
                float r = phase * range, k = (dist - r) / max(_WaveWidth, 1e-3);
                return exp(-k * k) * (1 - phase);
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5) discard;
                float scaleLen = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 center0 = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                if (distance(_WorldSpaceCameraPos, center0) > scaleLen * 0.95) discard;     // only from inside: the wearer's eyes

                // world position of the scene under this pixel
                float3 cam = _WorldSpaceCameraPos;
                float3 d = normalize(i.worldPos - cam);
                float3 camF = -normalize(UNITY_MATRIX_V[2].xyz);
                float2 suv = i.scr.xy / i.scr.w;
                float z = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, suv));
                float3 P = cam + d * (z / max(dot(d, camF), 1e-4));
                bool sky = z > _ProjectionParams.z * 0.98;
                float3 n = normalize(cross(ddy(P), ddx(P)));
                float facing = abs(dot(n, d));
                float edge = saturate(fwidth(z) / max(z, 1e-3) * 12);
                float3 grab = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_BasBlindGrab, i.grab.xy / i.grab.w).rgb;

                // touch vision around your own hands
                float touch = 0;
                int cs = min(asint(_VRChatContact_Data_BasBlindS[8].y), 8);
                [loop] for (int k = 0; k < 8; k++)
                {
                    if (k >= cs) break;
                    float3 hc = _VRChatContact_Transforms_BasBlindS[k]._m03_m13_m23;
                    float dd = distance(P, hc);
                    touch = max(touch, (1 - smoothstep(_TouchRadius * 0.35, _TouchRadius, dd)) * (dd < _TouchRadius * 0.15 ? 1.6 : 1.0));
                }

                // sound waves from other players' moving body parts
                float wave = 0;
                int co = min(asint(_VRChatContact_Data_BasBlindO[8].y), 8);
                float anyGate = max(max(_GateHead, _GateTorso), max(_GateHand, _GateFoot));
                [loop] for (int m = 0; m < 8; m++)
                {
                    if (m >= co) break;
                    float4 dat = _VRChatContact_Data_BasBlindO[m];
                    int fl = asint(dat.y);
                    float gate = fl == 0 ? anyGate : 0;                     // tag bits follow the receiver's tag list: Head, Torso, Hand, Foot
                    if (fl & 1) gate = max(gate, _GateHead);
                    if (fl & 2) gate = max(gate, _GateTorso);
                    if (fl & 4) gate = max(gate, _GateHand);
                    if (fl & 8) gate = max(gate, _GateFoot);
                    if (gate <= 0.001) continue;
                    float3 c = _VRChatContact_Transforms_BasBlindO[m]._m03_m13_m23;
                    float ph = frac(_Time.y * _WaveRate + Hash(asint(dat.x) * 0.618 + m * 0.37));
                    wave = max(wave, Ring(distance(P, c), ph, _WaveRange) * gate);
                }
                // your own voice: echolocation rings from your head
                if (_Voice > 0.02)
                {
                    float vd = distance(P, center0);
                    [unroll] for (int j = 0; j < 3; j++)
                        wave = max(wave, Ring(vd, frac(_Time.y * _WaveRate * 1.3 + j / 3.0), _VoiceRange) * saturate(_Voice * 3));
                }
                if (sky) { touch = 0; wave = 0; }

                float3 col = grab * saturate(touch) * _TouchColor.rgb + _WaveColor.rgb * wave * (0.25 + 0.75 * facing + edge);
                return float4(lerp(grab, col, _Strength), 1);
            }
            ENDCG
        }
    }
}
