// First-person vision limiter for the head restriction.
// VRChat never lets an avatar rotate the real VR camera, so instead this dims everything outside a cone
// centred on where the RESTRICTED head is looking. Rendered only for the wearer's own eyes: the camera
// has to be inside the sphere, and mirrors / VRChat photo cameras are skipped. The setup script also
// enables the object only on the local client (IsLocal), so other players never see it.
Shader "Basaultus/Vision Limit"
{
    Properties
    {
        _Color ("Blind Color", Color) = (0.015, 0.012, 0.014, 1)
        _Cone ("Free View Cone (degrees from restricted forward)", Range(10, 120)) = 60
        _Soft ("Edge Softness (degrees)", Range(1, 60)) = 20
        _Strength ("Strength", Range(0, 1)) = 1
    }
    SubShader
    {
        Tags { "Queue"="Overlay+50" "RenderType"="Overlay" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Cull Off
            ZWrite Off
            ZTest Always
            Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"

            float4 _Color;
            float _Cone, _Soft, _Strength;
            uniform float _VRChatMirrorMode;
            uniform float _VRChatCameraMode;

            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 worldPos : TEXCOORD0; UNITY_VERTEX_OUTPUT_STEREO };

            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.worldPos = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }

            float4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (_VRChatMirrorMode > 0.5 || _VRChatCameraMode > 0.5) discard;
                float3 center = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                float radius = length(float3(unity_ObjectToWorld._m00, unity_ObjectToWorld._m10, unity_ObjectToWorld._m20));
                if (distance(_WorldSpaceCameraPos, center) > radius * 0.95) discard;   // only from inside
                float3 viewDir = normalize(i.worldPos - _WorldSpaceCameraPos);
                float3 fwd = normalize(mul((float3x3)unity_ObjectToWorld, float3(0, 0, 1)));
                float ang = degrees(acos(clamp(dot(viewDir, fwd), -1, 1)));
                float a = smoothstep(_Cone, _Cone + _Soft, ang) * _Strength * _Color.a;
                return float4(_Color.rgb, a);
            }
            ENDCG
        }
    }
}
