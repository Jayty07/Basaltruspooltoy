// Rubber hole, part 1 of 2: the opening on the snout. Draws nothing visible; where the opening is in front of everything
// else (depth tested against the head it sits on) it marks the stencil, so the throat (part 2) can show through the vinyl.
Shader "Basaultus/Rubber Hole Portal"
{
    Properties
    {
        [IntRange] _StencilRef ("Stencil Ref", Range(1, 255)) = 77
    }
    SubShader
    {
        Tags { "Queue"="Geometry+10" "RenderType"="Opaque" "IgnoreProjector"="True" "ForceNoShadowCasting"="True" "VRCFallback"="Hidden" }
        Pass
        {
            ColorMask 0
            ZWrite Off
            ZTest LEqual
            Cull Back
            Offset -1, -4
            Stencil { Ref [_StencilRef] Comp Always Pass Replace }
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            struct appdata { float4 vertex : POSITION; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                o.pos = UnityObjectToClipPos(v.vertex);
                return o;
            }
            fixed4 frag(v2f i) : SV_Target { return 0; }
            ENDCG
        }
    }
}
