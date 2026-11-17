// Rubber hole, part 2 of 2: the throat. Drawn only where the opening marked the stencil, over the vinyl in front of it
// (ZTest Always), far side only (Cull Front), so you look down into a dark glossy rubber tube. Clears the stencil after.
Shader "Basaultus/Rubber Hole Inside"
{
    Properties
    {
        _RimColor ("Rim Color", Color) = (0.07, 0.065, 0.07, 1)
        _DeepColor ("Deep Color", Color) = (0.0, 0.0, 0.0, 1)
        _Gloss ("Gloss", Range(0, 1)) = 0.8
        [IntRange] _StencilRef ("Stencil Ref", Range(1, 255)) = 77
    }
    SubShader
    {
        Tags { "Queue"="Geometry+11" "RenderType"="Opaque" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        Pass
        {
            Tags { "LightMode"="ForwardBase" }
            Cull Front
            ZTest Always
            ZWrite On
            Stencil { Ref [_StencilRef] Comp Equal Pass Zero }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            float4 _RimColor, _DeepColor; float _Gloss;
            struct appdata { float4 vertex : POSITION; float3 normal : NORMAL; float2 uv : TEXCOORD0; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float3 n : TEXCOORD0; float3 wp : TEXCOORD1; float depth : TEXCOORD2; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                o.n = -UnityObjectToWorldNormal(v.normal);          // we see the inside of the tube
                o.wp = mul(unity_ObjectToWorld, v.vertex).xyz;
                o.depth = v.uv.y;
                return o;
            }
            fixed4 frag(v2f i) : SV_Target
            {
                float3 n = normalize(i.n), vd = normalize(_WorldSpaceCameraPos - i.wp);
                float d = saturate(i.depth / 0.75);
                float3 col = lerp(_RimColor.rgb, _DeepColor.rgb, pow(d, 0.7));
                float3 h = normalize(vd + float3(0.3, 0.8, 0.5));
                col += pow(saturate(dot(n, h)), lerp(8, 90, _Gloss)) * 0.35 * (1 - d);
                col += pow(1 - saturate(dot(n, vd)), 4) * 0.05 * (1 - d);
                return fixed4(col, 1);
            }
            ENDCG
        }
    }
}
