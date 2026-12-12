// Procedural Miami synthwave backdrop for the shop: night sky with twinkling stars, a striped
// neon sunset with gold rays, and a perspective neon grid floor rolling toward the viewer.
// Put it on a full-screen Image (no sprite needed). Fades with the Image/CanvasGroup alpha.
Shader "Kiflo/UI/NeonBackdrop"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Horizon ("Horizon Height", Range(0.05, 0.6)) = 0.24
        _SkyTop ("Sky Top", Color) = (0.035, 0.015, 0.11, 1)
        _SkyMid ("Sky Middle", Color) = (0.32, 0.05, 0.38, 1)
        _SkyHorizon ("Sky at Horizon", Color) = (1.0, 0.35, 0.55, 1)
        _SunTop ("Sun Top", Color) = (1.0, 0.85, 0.25, 1)
        _SunBottom ("Sun Bottom", Color) = (1.0, 0.2, 0.55, 1)
        _SunSize ("Sun Size", Range(0.05, 0.4)) = 0.17
        _RayColor ("Sun Rays", Color) = (1.0, 0.75, 0.3, 1)
        _GridColor ("Grid", Color) = (1.0, 0.2, 0.75, 1)
        _GridSpeed ("Grid Speed", Float) = 0.8
        _Stars ("Stars", Range(0, 1)) = 1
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
            fixed4 _SkyTop, _SkyMid, _SkyHorizon, _SunTop, _SunBottom, _RayColor, _GridColor;
            float _Horizon, _SunSize, _GridSpeed, _Stars;

            float hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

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
                float t = _Time.y;
                float2 uv = IN.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float hz = _Horizon;
                float3 col;

                // Grid coordinates + their screen-space widths, computed outside any branch
                // (derivatives inside divergent branches are unreliable on some mobile GPUs).
                float gv = max(hz - uv.y, 0.002);
                float z = 0.09 / gv;
                float X = (uv.x - 0.5) * aspect * z * 20.0;
                float Z = z * 0.9 - t * _GridSpeed;
                float wX = fwidth(X) * 2.0;
                float wZ = fwidth(Z) * 2.0;

                if (uv.y >= hz)
                {
                    // Sky gradient: hot pink at the horizon -> purple -> night.
                    float k = saturate((uv.y - hz) / (1.0 - hz));
                    float a = smoothstep(0.0, 0.35, k), b = smoothstep(0.35, 1.0, k);
                    col = lerp(lerp(_SkyHorizon.rgb, _SkyMid.rgb, a), _SkyTop.rgb, b);

                    // Twinkling stars in the upper sky.
                    float2 g = float2(uv.x * aspect, uv.y) * 60.0;
                    float h = hash21(floor(g));
                    float2 c = frac(g) - 0.5;
                    float tw = 0.5 + 0.5 * sin(t * 3.0 + h * 40.0);
                    col += exp(-dot(c, c) * 90.0) * step(0.93, h) * tw * smoothstep(0.45, 0.8, uv.y) * _Stars;

                    // Striped neon sun sitting on the horizon, with a glow and slow gold rays.
                    float2 d2 = float2((uv.x - 0.5) * aspect, uv.y - (hz + _SunSize * 0.65));
                    float d = length(d2);
                    float3 sunCol = lerp(_SunBottom.rgb, _SunTop.rgb, smoothstep(-0.2, 0.15, d2.y));
                    float gap = d2.y < 0.02 ? step(0.25 + saturate(-d2.y / _SunSize) * 0.45, frac(d2.y * 38.0 + t * 0.6)) : 1.0;
                    float sun = (1.0 - smoothstep(_SunSize - 0.004, _SunSize + 0.004, d)) * gap;
                    float glow = exp(-max(d - _SunSize, 0.0) * 9.0) * 0.55;
                    float ang = atan2(d2.y, d2.x);
                    float rays = pow(0.5 + 0.5 * cos(ang * 14.0 + t * 0.4), 8.0) * exp(-d * 2.2) * 0.35;
                    col = lerp(col, sunCol, sun) + _SkyHorizon.rgb * glow + _RayColor.rgb * rays;
                }
                else
                {
                    // Perspective neon grid floor rolling toward the viewer.
                    float lx = 1.0 - smoothstep(0.0, 1.0, abs(frac(X + 0.5) - 0.5) / max(wX, 1e-4));
                    float lz = 1.0 - smoothstep(0.0, 1.0, abs(frac(Z + 0.5) - 0.5) / max(wZ, 1e-4));
                    float lines = max(lx, lz) * saturate(1.6 / z);
                    col = float3(0.05, 0.01, 0.1) + _GridColor.rgb * lines * 0.95;
                    col += _SkyHorizon.rgb * exp(-gv * 25.0) * 0.7; // horizon haze
                }

                // Vignette.
                float2 vq = float2((uv.x - 0.5) * 1.6, (uv.y - 0.55) * 1.2);
                col *= saturate(1.0 - 0.55 * dot(vq, vq));

                half4 color = half4(col, 1.0) * IN.color;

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
