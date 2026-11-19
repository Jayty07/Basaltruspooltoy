// "Blindness" touch vision: one of these spheres rides on each of your (visible) hands (long reach), and a set of smaller
// ones covers your body (short reach all round, as if you felt what's touching you). It shows the real scene, taken
// from the same grab the blindness overlay uses (grabbed once per frame, before the overlay blacks it out), wherever the
// scene lies within reach of that hand: your hand itself and anything it's near. Drawn after the overlay, only in your
// own view (the rig is enabled only for the wearer; mirrors and the VRChat camera are skipped).
Shader "Basaultus/Blindness Touch"
{
    Properties
    {
        _TouchColor ("Touch Tint", Color) = (1, 1, 1, 1)
        _Strength ("Strength", Range(0, 1)) = 1
        _Core ("Fully Clear Within (x reach)", Range(0, 1)) = 0.35
        _FadeWidth ("Fade Width (metres; 0 = use Fully Clear Within)", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Overlay+61" "RenderType"="Overlay" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        GrabPass { "_BasBlindGrab" }
        Pass
        {
            Cull Front
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 4.5
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            UNITY_DECLARE_SCREENSPACE_TEXTURE(_BasBlindGrab);
            UNITY_DECLARE_DEPTH_TEXTURE(_CameraDepthTexture);
            float4 _TouchColor; float _Strength, _Core, _FadeWidth;
            uniform float _VRChatMirrorMode;
            uniform float _VRChatCameraMode;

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

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5) discard;
                float reach = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                float3 centre = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;

                // world position of the scene under this pixel
                float3 cam = _WorldSpaceCameraPos;
                float3 d = normalize(i.worldPos - cam);
                float3 camF = -normalize(UNITY_MATRIX_V[2].xyz);
                float z = LinearEyeDepth(SAMPLE_DEPTH_TEXTURE(_CameraDepthTexture, i.scr.xy / i.scr.w));
                if (z > _ProjectionParams.z * 0.98) discard;                     // sky
                float3 P = cam + d * (z / max(dot(d, camF), 1e-4));
                float dist = distance(P, centre);
                // hands: clear near the middle, fading to the edge; body spheres: clear up to the last _FadeWidth metres
                float inner = _FadeWidth > 0 ? max(reach - _FadeWidth, 0) : reach * _Core;
                float touch = 1 - smoothstep(inner, reach, dist);
                if (touch < 0.004) discard;
                float3 grab = UNITY_SAMPLE_SCREENSPACE_TEXTURE(_BasBlindGrab, i.grab.xy / i.grab.w).rgb;
                return float4(grab * _TouchColor.rgb, saturate(touch) * _Strength);
            }
            ENDCG
        }
    }
}
