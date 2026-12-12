Shader "Kiflo/UI/FeatureSplash"
{
    // Casino "feature won" backdrop for the madness feature panels. Goes on the panel's own
    // background Image (the plum dim) as its material, so the panel's UIPanelTween fade still
    // drives it and no extra child is needed. Draws the panel sprite as usual, then adds on top:
    // a theme-coloured glow behind the title, a slowly rotating two-colour sunburst, rising
    // bokeh sparkles, an edge vignette and (driven by FeatureSplashFX) an entrance flash +
    // shockwave ring. All procedural - no textures besides the panel sprite.
    //
    // FeatureSplashFX gives each panel its own material instance and sets every frame:
    //   _UnscaledTime - so it animates while the intro pauses the game (timeScale 0)
    //   _Aspect       - the panel's width / height, so rays and sparkles stay round
    //   _Burst        - 1 -> 0 entrance flash
    // Theme colours are baked into the per-feature material by Kiflo > Feature Neon Makeover.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)

        _ColorA ("Primary", Color) = (1, 0.42, 0.08, 1)
        _ColorB ("Secondary", Color) = (1, 0.12, 0.08, 1)
        _ColorC ("Highlight", Color) = (1, 0.85, 0.3, 1)
        _Intensity ("Effect Intensity", Range(0, 1.5)) = 1
        _Center ("Sunburst Centre (uv)", Vector) = (0.5, 0.85, 0, 0)
        _RaySpeed ("Ray Rotation Speed", Float) = 0.35

        _UnscaledTime ("Unscaled Time (set by script)", Float) = 0
        _Aspect ("Aspect (set by script)", Float) = 0.5625
        _Burst ("Burst (set by script)", Range(0, 1)) = 0

        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "CanUseSpriteAtlas" = "True"
            "RenderPipeline" = "UniversalPipeline"
        }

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
        Blend One OneMinusSrcAlpha
        ColorMask [_ColorMask]

        Pass
        {
            Name "FeatureSplash"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT

            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct appdata_t
            {
                float4 vertex   : POSITION;
                float4 color    : COLOR;
                float2 texcoord : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex   : SV_POSITION;
                float4 color    : COLOR;
                float2 uv       : TEXCOORD0;
                float4 localPos : TEXCOORD1;
            };

            TEXTURE2D(_MainTex);
            SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            float4 _Color;
            float4 _ClipRect;
            float4 _ColorA, _ColorB, _ColorC;
            float4 _Center;
            float _Intensity, _RaySpeed, _UnscaledTime, _Aspect, _Burst;

            float h21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            v2f vert(appdata_t v)
            {
                v2f o;
                o.localPos = v.vertex;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.uv = TRANSFORM_TEX(v.texcoord, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            half4 frag(v2f IN) : SV_Target
            {
                float4 baseCol = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, IN.uv) * IN.color;
                float2 uv = IN.uv;
                float t = _UnscaledTime;
                float aspect = max(_Aspect, 0.01);
                float3 A = _ColorA.rgb, B = _ColorB.rgb, C = _ColorC.rgb;
                float k = _Intensity;

                float2 p = (uv - _Center.xy) * float2(aspect, 1.0);
                float r = length(p);
                float ang = atan2(p.y, p.x);

                float3 col = baseCol.rgb;
                float alpha = baseCol.a;

                // theme-coloured heart behind the title
                col = lerp(col, A * 0.55, saturate(exp(-r * r * 6.0) * 0.85 * min(k, 1.0)));

                // sunburst: 16 rays alternating A/B + a wide, slow, counter-rotating layer
                float rot = t * _RaySpeed;
                float s = 0.5 + 0.5 * cos(ang * 16.0 + rot * 2.0);
                float rays = smoothstep(0.5, 0.97, s);
                float side = step(0.0, cos(ang * 8.0 + rot));
                float3 rayCol = lerp(A, B, side);
                float fall = exp(-r * 1.35) * smoothstep(0.0, 0.12, r);
                float wide = smoothstep(0.6, 1.0, 0.5 + 0.5 * cos(ang * 5.0 - t * 0.22)) * exp(-r * 0.9) * 0.35;
                col += rayCol * rays * fall * (0.42 + 0.5 * _Burst) * k;
                col += C * wide * 0.3 * k;

                // rising bokeh sparkles, two layers
                [unroll]
                for (int l = 0; l < 2; l++)
                {
                    float fl = (float)l;
                    float N = lerp(7.0, 12.0, fl);
                    float2 q = uv * float2(aspect, 1.0) * N + float2(fl * 3.7, -t * lerp(0.35, 0.6, fl));
                    float2 id = floor(q);
                    float2 f = frac(q) - 0.5;
                    float rnd = h21(id + fl * 17.0);
                    float2 o = (float2(h21(id + 3.1), h21(id + 7.7)) - 0.5) * 0.6;
                    float d = length(f - o);
                    float rad = lerp(0.05, 0.14, h21(id + 11.0)) * (1.0 - fl * 0.35);
                    float tw = 0.55 + 0.45 * sin(t * (2.0 + rnd * 3.0) + rnd * 40.0);
                    float dotv = smoothstep(rad, rad * 0.35, d) * tw * step(0.55, rnd);
                    col += lerp(B, C, h21(id + 5.0)) * dotv * lerp(0.55, 0.35, fl) * k;
                }

                // vignette - edges sink back so the centre pops
                float vg = length((uv - 0.5) * float2(aspect * 1.25, 1.0));
                col *= lerp(1.0, 0.55, smoothstep(0.45, 1.1, vg));

                // entrance burst: flash + shockwave ring from the title (_Burst 1 -> 0)
                if (_Burst > 0.0)
                {
                    float ph = 1.0 - _Burst;
                    float rr = lerp(0.02, 1.7, ph);
                    float ring = exp(-pow((r - rr) / (0.025 + 0.08 * ph), 2.0)) * _Burst;
                    col += lerp(C, A, ph) * ring * 1.6;
                    col += C * exp(-r * r * 9.0) * _Burst * _Burst * 1.4;
                }

                half4 outc = half4(col * alpha, alpha); // premultiplied

                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, IN.localPos.xy) * step(IN.localPos.xy, _ClipRect.zw);
                outc *= inside.x * inside.y;
                #endif

                return outc;
            }
            ENDHLSL
        }
    }
}
