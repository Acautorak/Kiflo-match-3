// Neon road for map paths (put on the path Images). Dark asphalt with glowing edges in the path's
// colour (the Image colour - locked / reachable / travelled) and gold lane dashes flowing from the
// start of the path to its end. Dashes only show on bright paths (colour alpha above ~0.85),
// i.e. the roads you can take right now.
Shader "Kiflo/UI/NeonRoad"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Asphalt ("Asphalt", Color) = (0.06, 0.03, 0.1, 0.95)
        _Dash ("Lane Dashes", Color) = (1, 0.82, 0.3, 1)
        _DashLength ("Dash Period (pixels)", Float) = 26
        _DashSpeed ("Dash Speed", Float) = 2
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Use Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "IgnoreProjector"="True" "RenderType"="Transparent" "PreviewType"="Plane" "CanUseSpriteAtlas"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off
        Lighting Off
        ZWrite Off
        ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "Default"
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
                UNITY_VERTEX_INPUT_INSTANCE_ID
            };
            struct v2f
            {
                float4 vertex        : SV_POSITION;
                fixed4 color         : COLOR;
                float2 texcoord      : TEXCOORD0;
                float4 worldPosition : TEXCOORD1;
                UNITY_VERTEX_OUTPUT_STEREO
            };

            sampler2D _MainTex;
            fixed4 _Color;
            fixed4 _TextureSampleAdd;
            float4 _ClipRect;
            float4 _MainTex_ST;
            fixed4 _Asphalt, _Dash;
            float _DashLength, _DashSpeed;
            v2f vert(appdata_t v)
            {
                v2f OUT;
                UNITY_SETUP_INSTANCE_ID(v);
                UNITY_INITIALIZE_VERTEX_OUTPUT_STEREO(OUT);
                OUT.worldPosition = v.vertex;
                OUT.vertex = UnityObjectToClipPos(OUT.worldPosition);
                OUT.texcoord = TRANSFORM_TEX(v.texcoord, _MainTex);
                OUT.color = v.color * _Color;
                return OUT;
            }


            fixed4 frag(v2f IN) : SV_Target
            {
                float2 uv = IN.texcoord;
                float d = abs(uv.y - 0.5) * 2.0;                  // 0 at the centre line, 1 at the edge
                float3 c = IN.color.rgb;
                float ca = IN.color.a;

                float core = 1.0 - smoothstep(0.40, 0.44, d);
                float edge = exp(-pow((d - 0.45) / 0.05, 2.0));
                float glow = exp(-pow((d - 0.45) / 0.22, 2.0)) * 0.5;

                float3 rgb = _Asphalt.rgb * core;
                float a = _Asphalt.a * core * saturate(ca * 1.5);
                rgb += c * (edge + glow) * ca;
                a = max(a, saturate((edge + glow) * ca));

                // Lane dashes: distance along the path in pixels, flowing toward the end.
                float along = uv.x / max(fwidth(uv.x), 1e-5);
                float dash = step(frac(along / _DashLength - _Time.y * _DashSpeed), 0.5);
                float lane = (1.0 - smoothstep(0.06, 0.1, d)) * dash * saturate((ca - 0.85) / 0.15);
                rgb = lerp(rgb, _Dash.rgb, lane);
                a = max(a, lane);

                half4 color = half4(rgb, a);
                #ifdef UNITY_UI_CLIP_RECT
                color.a *= UnityGet2DClipping(IN.worldPosition.xy, _ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                clip(color.a - 0.001);
                #endif
                return color;
            }
            ENDCG
        }
    }
}
