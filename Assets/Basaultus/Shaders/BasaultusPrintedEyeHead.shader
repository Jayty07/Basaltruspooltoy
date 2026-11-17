// "Printed Eye Head": during Printed Eye View, draws your own head (snout, horn, jaw) as seen from each printed eye, on top
// of the warped view. The real view point sits inside the head, so the normal render can't show the head from there; this
// copy of the head mesh is projected from the printed eye instead (same eye as BasaultusEyeView.cginc).
// It sorts against itself with a depth pre-pass written just in front of the near plane (it's always the closest thing to
// you), and is only drawn for the wearer's own eyes (no mirrors / VRChat cameras; the setup enables it locally only).
Shader "Basaultus/Printed Eye Head"
{
    Properties
    {
        _MainTex ("Base Color", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _HalfSpread ("Half Eye Spread (metres, set by the setup)", Float) = 0.12
        _EyeLeft ("Left Printed Eye (offset from the head, metres, set by the setup)", Vector) = (0, 0, 0, 0)
        _EyeRight ("Right Printed Eye (offset from the head, metres, set by the setup)", Vector) = (0, 0, 0, 0)
        _EyeOutward ("Eyes Turned Outward (degrees)", Range(0, 45)) = 18
        _FollowHead ("Look Where The Head Faces (0 = where you look)", Range(0, 1)) = 1
        _Strength ("Strength", Range(0, 1)) = 1
        [Enum(Off,0,Left Eye,1,Right Eye,2)] _DesktopPreview ("Desktop Preview (testing only)", Float) = 0
    }
    CGINCLUDE
    #include "UnityCG.cginc"
    #include "BasaultusEyeView.cginc"
    sampler2D _MainTex; float4 _MainTex_ST; float4 _Color;

    struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
    struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 v : TEXCOORD2; float depth : TEXCOORD3; float on : TEXCOORD4; UNITY_VERTEX_OUTPUT_STEREO };

    v2f vert(appdata v)
    {
        v2f o;
        UNITY_SETUP_INSTANCE_ID(v);
        UNITY_INITIALIZE_OUTPUT(v2f, o);
        UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
        float3 eye, R, U, F, camR, camU, camF;
        BasEyeFrame(eye, R, U, F, camR, camU, camF);
        float3 wp = mul(unity_ObjectToWorld, v.vertex).xyz;
        float3 rel = wp - eye;
        float3 vp = float3(dot(rel, R), dot(rel, U), -dot(rel, F));        // view space of the printed eye (Unity: -z forward)
        o.pos = mul(UNITY_MATRIX_P, float4(vp, 1));
        o.depth = -vp.z;
        o.uv = TRANSFORM_TEX(v.uv, _MainTex);
        o.n = UnityObjectToWorldNormal(v.normal);
        o.v = normalize(eye - wp);
        o.on = BasEyeActive() ? 1 : 0;
        return o;
    }

    // closest-of-all depth, still ordered by distance from the printed eye
    float SortDepth(float d)
    {
        float k = saturate(d / 50.0) * 0.002;
    #if defined(UNITY_REVERSED_Z)
        return 0.9995 - k;
    #else
        return 0.0005 + k;
    #endif
    }
    ENDCG

    SubShader
    {
        Tags { "Queue"="Overlay+45" "RenderType"="Overlay" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        Pass   // depth only (in front of everything in the scene, sorted among the head's own triangles)
        {
            Cull Back
            ZWrite On
            ZTest LEqual
            ColorMask 0
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragDepth
            #pragma target 4.5
            #pragma multi_compile_instancing
            void fragDepth(v2f i, out float4 col : SV_Target, out float dep : SV_Depth)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (i.on < 0.5 || i.depth < 0.005) discard;
                col = 0; dep = SortDepth(i.depth);
            }
            ENDCG
        }
        Pass   // colour: vinyl-ish shading
        {
            Cull Back
            ZWrite Off
            ZTest LEqual
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment fragColor
            #pragma target 4.5
            #pragma multi_compile_instancing
            void fragColor(v2f i, out float4 col : SV_Target, out float dep : SV_Depth)
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                if (i.on < 0.5 || i.depth < 0.005) discard;
                float3 n = normalize(i.n), v = normalize(i.v), l = normalize(float3(0.35, 1.0, 0.25));
                float3 albedo = tex2D(_MainTex, i.uv).rgb * _Color.rgb;
                float diff = 0.45 + 0.55 * saturate(dot(n, l) * 0.5 + 0.5);
                float spec = pow(saturate(dot(n, normalize(l + v))), 48) * 0.35;
                float rim = pow(1 - saturate(dot(n, v)), 3) * 0.15;
                col = float4(albedo * diff + spec + rim, 1);
                dep = SortDepth(i.depth);
            }
            ENDCG
        }
    }
}
