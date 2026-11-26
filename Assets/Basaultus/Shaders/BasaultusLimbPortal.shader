// Basaultus pooltoy - limb portal surface: a slowly swirling spiral, purple at the centre to drone orange at the rim,
// self-lit, drawn from both sides. Caps the cut where a limb goes into its portal.
Shader "Basaultus/Limb Portal"
{
    Properties
    {
        _ColorA ("Centre", Color) = (0.45, 0.12, 0.95, 1)
        _ColorB ("Rim", Color) = (1.0, 0.45, 0.08, 1)
        _Speed ("Swirl Speed", Float) = 0.35
        _Arms ("Spiral Arms", Float) = 3
        _Twist ("Twist", Float) = 9
        _Glow ("Glow", Float) = 1.5
    }
    SubShader
    {
        Tags { "RenderType"="Opaque" "Queue"="Geometry" }
        Cull Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #pragma multi_compile_fog
            #include "UnityCG.cginc"
            float4 _ColorA, _ColorB;
            float _Speed, _Arms, _Twist, _Glow;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; UNITY_FOG_COORDS(1) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_OUTPUT(v2f, o);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.uv = v.uv;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            float4 frag(v2f i) : SV_Target
            {
                float2 p = i.uv * 2 - 1;
                float r = saturate(length(p));
                float a = atan2(p.y, p.x);
                float sw = sin(a * _Arms + r * _Twist - _Time.y * _Speed * 6.2831853);
                float band = smoothstep(-0.2, 0.9, sw);
                float3 col = lerp(_ColorA.rgb, _ColorB.rgb, saturate(r * 1.1 + 0.25 * sw));
                col *= _Glow * (0.45 + 0.55 * band);
                col *= lerp(0.25, 1.0, smoothstep(0.0, 0.35, r));      // a dark eye in the middle
                float4 c = float4(col, 1);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
}
