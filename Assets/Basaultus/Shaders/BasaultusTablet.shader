// Basaultus Pooltoy - the command tablet and its badge. One mesh: uv2.x says which button a piece belongs to (-1 = none); a lit button shows its second
// picture (one cell to the right on _MainTex). _Press = the button being touched. The back is plain dark.
Shader "Basaultus/Tablet"
{
    Properties
    {
        _MainTex ("Pictures", 2D) = "white" {}
        _Press ("Touched button", Float) = -1
        [HideInInspector] _Lit0 ("Button 0 lit", Float) = 0
        [HideInInspector] _Lit1 ("Button 1 lit", Float) = 0
        [HideInInspector] _Lit2 ("Button 2 lit", Float) = 0
        [HideInInspector] _Lit3 ("Button 3 lit", Float) = 0
        [HideInInspector] _Lit4 ("Button 4 lit", Float) = 0
        [HideInInspector] _Lit5 ("Button 5 lit", Float) = 0
        [HideInInspector] _Lit6 ("Button 6 lit", Float) = 0
        [HideInInspector] _Lit7 ("Button 7 lit", Float) = 0
        [HideInInspector] _Lit8 ("Button 8 lit", Float) = 0
        [HideInInspector] _Lit9 ("Button 9 lit", Float) = 0
        [HideInInspector] _Lit10 ("Button 10 lit", Float) = 0
        [HideInInspector] _Lit11 ("Button 11 lit", Float) = 0
        [HideInInspector] _Lit12 ("Button 12 lit", Float) = 0
        [HideInInspector] _Lit13 ("Button 13 lit", Float) = 0
        [HideInInspector] _Lit14 ("Button 14 lit", Float) = 0
        [HideInInspector] _Lit15 ("Button 15 lit", Float) = 0
        [HideInInspector] _Lit16 ("Button 16 lit", Float) = 0
        [HideInInspector] _Lit17 ("Button 17 lit", Float) = 0
        [HideInInspector] _Lit18 ("Button 18 lit", Float) = 0
        [HideInInspector] _Lit19 ("Button 19 lit", Float) = 0
        [HideInInspector] _Lit20 ("Button 20 lit", Float) = 0
        [HideInInspector] _Lit21 ("Button 21 lit", Float) = 0
        [HideInInspector] _Lit22 ("Button 22 lit", Float) = 0
        [HideInInspector] _Lit23 ("Button 23 lit", Float) = 0
    }
    SubShader
    {
        Tags { "RenderType" = "Transparent" "Queue" = "AlphaTest+60" "IgnoreProjector" = "True" "VRCFallback" = "Hidden" }
        Pass
        {
            Cull Off ZWrite On Blend SrcAlpha OneMinusSrcAlpha
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.5
            #pragma multi_compile_fog
            #pragma multi_compile_instancing
            #include "UnityCG.cginc"
            sampler2D _MainTex; float _Press;
            float _Lit0, _Lit1, _Lit2, _Lit3, _Lit4, _Lit5, _Lit6, _Lit7, _Lit8, _Lit9, _Lit10, _Lit11, _Lit12, _Lit13, _Lit14, _Lit15, _Lit16, _Lit17, _Lit18, _Lit19, _Lit20, _Lit21, _Lit22, _Lit23;
            struct appdata { float4 vertex : POSITION; float2 uv : TEXCOORD0; float2 button : TEXCOORD1; UNITY_VERTEX_INPUT_INSTANCE_ID };
            struct v2f { float4 pos : SV_POSITION; float2 uv : TEXCOORD0; nointerpolation float press : TEXCOORD1; UNITY_FOG_COORDS(2) UNITY_VERTEX_OUTPUT_STEREO };
            v2f vert(appdata v)
            {
                v2f o; UNITY_SETUP_INSTANCE_ID(v); UNITY_INITIALIZE_OUTPUT(v2f, o); UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(o);
                float lit[24] = { _Lit0, _Lit1, _Lit2, _Lit3, _Lit4, _Lit5, _Lit6, _Lit7, _Lit8, _Lit9, _Lit10, _Lit11, _Lit12, _Lit13, _Lit14, _Lit15, _Lit16, _Lit17, _Lit18, _Lit19, _Lit20, _Lit21, _Lit22, _Lit23 };
                int b = (int)floor(v.button.x + 0.5); o.uv = v.uv; o.press = 0;
                if (b >= 0 && b < 24)
                {
                    if (lit[b] > 0.5) o.uv.x += 0.125;
                    if (abs(_Press - b) < 0.5) { o.press = 1; v.vertex.z -= 0.35; }                  // pushed in a little (the mesh is in cm)
                }
                o.pos = UnityObjectToClipPos(v.vertex);
                UNITY_TRANSFER_FOG(o, o.pos);
                return o;
            }
            fixed4 frag(v2f i, fixed face : VFACE) : SV_Target
            {
                UNITY_SETUP_STEREO_EYE_INDEX_POST_VERTEX(i);
                fixed4 c = tex2D(_MainTex, i.uv);
                clip(c.a - 0.02);
                if (face < 0) c.rgb = float3(0.05, 0.045, 0.05); else c.rgb = lerp(c.rgb, 1, 0.45 * i.press);
                UNITY_APPLY_FOG(i.fogCoord, c);
                return c;
            }
            ENDCG
        }
    }
    FallBack Off
}
