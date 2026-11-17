// Drool: clear, wet and glossy. Mostly transparent, with bright highlights, a reflection of the surroundings and a
// stronger rim, so a thin strand still reads against any background.
Shader "Basaultus/Drool"
{
    Properties
    {
        _Tint ("Tint", Color) = (0.86, 0.92, 1.0, 1)
        _Alpha ("Body Opacity", Range(0, 1)) = 0.28
        _Rim ("Rim Opacity", Range(0, 1)) = 0.85
        _Gloss ("Gloss", Range(0, 1)) = 0.95
        _Reflect ("Reflection", Range(0, 1)) = 0.6
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Back
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "UnityLightingCommon.cginc"
            float4 _Tint; float _Alpha, _Rim, _Gloss, _Reflect;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = UnityObjectToWorldNormal(v.normal);
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n), vd = normalize(_WorldSpaceCameraPos - i.wp);
                float nv = saturate(dot(n, vd));
                float fres = pow(1 - nv, 3);
                float3 L = length(_WorldSpaceLightPos0.xyz) > 0.01 ? normalize(_WorldSpaceLightPos0.xyz) : normalize(float3(0.3, 0.8, 0.5));
                float3 lc = max(_LightColor0.rgb, 0.35);
                float spec = pow(saturate(dot(n, normalize(L + vd))), lerp(16, 400, _Gloss)) * 3.0;
                float spec2 = pow(saturate(dot(n, normalize(float3(-0.4, 0.6, 0.7) + vd))), lerp(12, 200, _Gloss)) * 0.6;
                float3 r = reflect(-vd, n);
                float3 env = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, r, (1 - _Gloss) * 6), unity_SpecCube0_HDR);
                float3 ambient = ShadeSH9(float4(n, 1));
                float3 col = _Tint.rgb * (ambient * 0.6 + lc * 0.25) + env * _Reflect * (0.25 + fres) + (spec * lc + spec2);
                float a = saturate(_Alpha + fres * _Rim + spec * 0.5);
                return fixed4(col, a);
            }
            ENDCG
        }
    }
}
