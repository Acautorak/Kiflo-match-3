// Procedural top-down neon night city (Miami) for the run map: streets glowing pink and cyan,
// traffic lights flowing along them, rooftop lights and neon signs, pools and parks, and a beach
// with a pink boardwalk and an animated ocean on the right. _Scroll (screen heights) pans the
// city vertically - MapNeonBackdrop drives it so the city rolls by as you advance.
Shader "Kiflo/UI/NeonCityMap"
{
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _Scroll ("Scroll (screen heights)", Float) = 0
        _Brightness ("Brightness", Range(0, 2)) = 0.85
        _StreetH ("Streets (across)", Color) = (1, 0.25, 0.7, 1)
        _StreetV ("Streets (up)", Color) = (0.2, 0.85, 1, 1)
        _Ocean ("Ocean Waves", Color) = (0.2, 0.85, 1, 1)
        _Boardwalk ("Boardwalk", Color) = (1, 0.3, 0.8, 1)
        _ShoreX ("Shoreline (0-1 across)", Range(0.5, 1.1)) = 0.83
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
            fixed4 _StreetH, _StreetV, _Ocean, _Boardwalk;
            float _Scroll, _Brightness, _ShoreX;

            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float h2(float a, float b) { return h21(float2(a, b)); }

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
                float T = _Time.y;
                float2 uv = IN.texcoord;
                float aspect = _ScreenParams.x / _ScreenParams.y;
                float2 p = float2(uv.x * aspect, uv.y + _Scroll);

                // ---------------- city grid
                const float CW = 0.105, RH = 0.085;
                float2 g = p / float2(CW, RH);
                float2 id = floor(g);
                float2 f = frac(g);
                float ave = fmod(abs(id.x), 3.0) < 0.5 ? 1.0 : 0.0;    // every 3rd street up is a wide avenue
                float swx = lerp(0.09, 0.16, ave), swy = 0.11;
                bool street = f.x < swx || f.y < swy;
                float hb = h21(id);

                float2 b = saturate((f - float2(swx, swy)) / (1.0 - float2(swx, swy)));
                float2 sb = frac(b * 2.0);
                float bid = h21(id * 2.0 + floor(b * 2.0));
                bool gap = sb.x < 0.06 || sb.x > 0.94 || sb.y < 0.06 || sb.y > 0.94;

                float3 roof = (float3(0.09, 0.06, 0.16) + float3(0.05, 0.02, 0.06) * hb) * (0.8 + 0.4 * bid);
                float3 block = gap ? float3(0.03, 0.015, 0.05) : roof;

                // rooftop lights
                float2 w = frac(b * float2(9.0, 7.0));
                float wid = h21(floor(b * float2(9.0, 7.0)) + id * float2(17.0, 13.0));
                float lit = (!gap && length(w - 0.5) < 0.22 && wid > 0.82) ? 1.0 : 0.0;
                block += float3(1.0, 0.75, 0.45) * 0.55 * lit * (0.6 + 0.4 * sin(T * 2.0 + wid * 50.0));

                // neon rooftop signs
                bool pool = hb < 0.16 && abs(b.x - 0.5) < 0.28 && abs(b.y - 0.5) < 0.2;
                bool park = hb > 0.88;
                if (bid > 0.9 && !gap && !pool && !park)
                {
                    float e = min(min(sb.x - 0.06, 0.94 - sb.x), min(sb.y - 0.06, 0.94 - sb.y));
                    float ring = exp(-pow((e - 0.05) / 0.02, 2.0));
                    float3 sc = h2(bid, 3.0) > 0.5 ? float3(1.0, 0.3, 0.8) : float3(0.25, 0.9, 1.0);
                    block += sc * ring * (0.75 + 0.25 * sin(T * 4.0 + bid * 30.0));
                }
                if (park)
                {
                    float palm = length(frac(b * 4.0) - 0.5) < 0.18 ? 1.0 : 0.0;
                    block = float3(0.04, 0.12, 0.08) + float3(0.05, 0.25, 0.12) * palm;
                }
                if (pool) block = float3(0.1, 0.75, 0.95) * 0.8 * (0.75 + 0.25 * sin(b.x * 20.0 + b.y * 10.0 + T * 3.0));

                float3 col = street ? float3(0.025, 0.015, 0.05) : block;

                // neon street centre lines with a soft glow
                float dyl = f.y - swy * 0.5, dxl = f.x - swx * 0.5;
                float lh = (exp(-pow(dyl / 0.014, 2.0)) + 0.35 * exp(-pow(dyl / 0.07, 2.0))) * (0.45 + 0.55 * h2(id.y, 7.0));
                float lv = (exp(-pow(dxl / lerp(0.014, 0.02, ave), 2.0)) + 0.35 * exp(-pow(dxl / 0.08, 2.0))) * lerp(0.5, 1.0, ave);
                col += _StreetH.rgb * lh * 0.75 + _StreetV.rgb * lv * 0.75;

                // traffic: headlights one way, tail lights the other
                [unroll]
                for (int k = 0; k < 2; k++)
                {
                    float fk = (float)k;
                    float dir = k == 0 ? 1.0 : -1.0;
                    float3 cc = k == 0 ? float3(1.0, 0.95, 0.7) : float3(1.0, 0.2, 0.2);
                    float cy = frac(p.x * 2.5 + T * (0.35 + 0.2 * h2(id.y, fk)) * dir + h2(id.y, fk + 3.0));
                    col += cc * 1.26 * exp(-pow((cy - 0.5) / 0.05, 2.0)) * exp(-pow((f.y - swy * (0.3 + 0.4 * fk)) / 0.016, 2.0));
                    float cx = frac(p.y * 2.2 + T * (0.3 + 0.2 * h2(id.x, fk + 5.0)) * dir + h2(id.x, fk + 9.0));
                    col += cc * 1.26 * exp(-pow((cx - 0.5) / 0.05, 2.0)) * exp(-pow((f.x - swx * (0.3 + 0.4 * fk)) / 0.018, 2.0));
                }

                // ---------------- beach, boardwalk, ocean
                float shore = aspect * _ShoreX + 0.03 * sin(p.y * 8.0) + 0.012 * sin(p.y * 23.0 + 1.3);
                float dx = p.x - shore;
                if (dx > -0.035 && dx < 0.0) col = float3(0.55, 0.32, 0.35) * (0.7 + 0.3 * smoothstep(-0.035, 0.0, dx));
                col += _Boardwalk.rgb * 0.9 * exp(-pow((dx + 0.04) / 0.004, 2.0));
                if (dx >= 0.0)
                {
                    float waves = exp(-pow((frac(dx * 28.0 - T * 0.35) - 0.5) / 0.06, 2.0)) * exp(-dx * 9.0);
                    float3 oc = float3(0.02, 0.07, 0.16) + float3(0.0, 0.05, 0.08) * sin(p.y * 3.0 + T * 0.5) * 0.5 + _Ocean.rgb * waves * 0.55;
                    float foam = exp(-pow(dx / 0.006, 2.0)) * (0.6 + 0.4 * sin(p.y * 40.0 + T * 2.0));
                    col = oc + float3(0.7, 0.95, 1.0) * foam * 0.6;
                }

                // dim so the nodes pop; darker at the top (title) and bottom; vignette
                col *= _Brightness;
                col *= (1.0 - 0.55 * smoothstep(0.8, 1.0, uv.y)) * (1.0 - 0.35 * smoothstep(0.15, 0.0, uv.y));
                float2 vq = float2((uv.x - 0.5) * 1.5, (uv.y - 0.5) * 1.1);
                col *= saturate(1.0 - 0.45 * dot(vq, vq));

                half4 color = half4(saturate(col), 1.0) * IN.color;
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
