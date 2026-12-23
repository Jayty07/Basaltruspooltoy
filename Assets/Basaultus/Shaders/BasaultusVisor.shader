// Basaultus Pooltoy - the drone visor's screens: dark glossy glass with a glowing display. _Cell picks the picture (4 x 4 on _MainTex, 0 = top left),
// _Voice sends rings out from the middle while the wearer talks. Works in dark worlds; reflections come from the world's own probes.
Shader "Basaultus/Visor"
{
    Properties
    {
        _MainTex ("Pictures (4 x 4)", 2D) = "black" {}
        _Color ("Glass", Color) = (0.012, 0.012, 0.016, 1)
        _Glow ("Display brightness", Range(0, 4)) = 1.35
        _Cell ("Picture", Float) = 0
        _Voice ("Voice", Range(0, 1)) = 0
        _RingColor ("Ring colour", Color) = (1, 0.42, 0.08, 1)
    }
    SubShader
    {
        Tags { "RenderType" = "Opaque" "Queue" = "Geometry" "VRCFallback" = "Unlit" }
        Pass
        {
            Tags { "LightMode" = "ForwardBase" }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            #include "Lighting.cginc"
            sampler2D _MainTex; float4 _Color, _RingColor; float _Glow, _Cell, _Voice;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; float3 n : TEXCOORD1; float3 w : TEXCOORD2; UNITY_FOG_COORDS(3) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex); o.uv = v.uv; o.n = UnityObjectToWorldNormal(v.normal); o.w = mul(unity_ObjectToWorld, v.vertex).xyz;
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                float cell = floor(_Cell + 0.5), row = floor(cell / 4), col = cell - row * 4;
                float2 uv = (float2(col, 3 - row) + clamp(i.uv, 0.004, 0.996)) * 0.25;
                float3 pic = tex2Dgrad(_MainTex, uv, ddx(i.uv) * 0.25, ddy(i.uv) * 0.25).rgb;       // no seam where the picture changes
                pic *= 0.93 + 0.07 * sin(i.uv.y * 260 - _Time.y * 6);                                 // faint scan lines
                float2 p = (i.uv - 0.5) * float2(1.27, 1); float r = length(p);                       // the screen is 1.27 times as wide as high
                float wave = pow(saturate(0.5 + 0.5 * sin(r * 34 - _Time.y * 15)), 6);
                pic = pic * (1 - 0.45 * _Voice) + _RingColor.rgb * (wave * _Voice * smoothstep(0.85, 0.15, r) * 1.3);
                float edge = smoothstep(0, 0.05, i.uv.x) * smoothstep(0, 0.05, 1 - i.uv.x) * smoothstep(0, 0.07, i.uv.y) * smoothstep(0, 0.07, 1 - i.uv.y);

                float3 n = normalize(i.n), v = normalize(_WorldSpaceCameraPos - i.w); float nv = saturate(dot(n, v));
                float fres = 0.05 + 0.75 * pow(1 - nv, 5);
                float3 refl = DecodeHDR(UNITY_SAMPLE_TEXCUBE_LOD(unity_SpecCube0, reflect(-v, n), 1.2), unity_SpecCube0_HDR);
                float3 l = normalize(_WorldSpaceLightPos0.xyz + float3(0, 1e-4, 0)); float spec = pow(saturate(dot(n, normalize(l + v))), 260) * 1.6;
                float3 c = _Color.rgb * (0.4 + ShadeSH9(float4(n, 1))) + refl * fres + _LightColor0.rgb * spec + pic * _Glow * edge;
                UNITY_APPLY_FOG(i.fogCoord, c);
                return fixed4(c, 1);
            }
            ENDCG
        }
        UsePass "Legacy Shaders/VertexLit/SHADOWCASTER"
    }
    FallBack "Unlit/Texture"
}
