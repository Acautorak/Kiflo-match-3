Shader "Match3/Sprite/OutlineGlow"
{
    // The symbol art shader. Two independent jobs:
    //
    // 1) HINT OUTLINE - draws a solid-color outline around the sprite's silhouette, faded in/out
    //    via _GlowIntensity (0 = invisible, unchanged from a plain sprite; 1 = full outline).
    //    Driven by Symbol.PlayHintPulse. Technique: for each (mostly) transparent pixel, sample the
    //    texture at 8 points _OutlineWidth texels away; if any is opaque, this pixel is just outside
    //    the silhouette - paint it _OutlineColor.
    //
    // 2) BURNING - driven by _BurnAmount, which Symbol sets per tile through a MaterialPropertyBlock
    //    (see Symbol.SetBurning / TickBurning / PlayBurnAway and BurningSystem):
    //      0         not burning - the shader returns the plain sprite, exactly as before.
    //      0 .. 1    burning; rises each move the tile burns (just lit ~0.05, about to burn out ~1).
    //                The tile gets fire-lit and slowly charred, glowing ember cracks spread through
    //                it, and a flickering band of flame eats in from its silhouette edge - wider and
    //                hotter every move, so you can read how close it is to burning out.
    //      1 .. 2    burning away (the burn-out itself): the art dissolves into ash along a
    //                white-hot erosion front.
    //    Flames above the tile, the glow behind it, rising embers and the moves-left pips are
    //    drawn by BurningTileFX, not here.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite Texture", 2D) = "white" {}
        _Color ("Tint", Color) = (1,1,1,1)
        _OutlineColor ("Outline/Glow Color", Color) = (1, 0.9, 0.3, 1)
        _OutlineWidth ("Outline Width (texels)", Range(0, 8)) = 2
        _GlowIntensity ("Glow Intensity", Range(0,1)) = 0

        [Header(Burning)]
        [PerRendererData] _BurnAmount ("Burn Amount (set by code)", Range(0, 2)) = 0
        _BurnHot ("Burn Hot Color", Color) = (1, 0.86, 0.4, 1)
        _BurnEdge ("Burn Edge Color", Color) = (1, 0.4, 0.06, 1)
        _CharColor ("Char Color", Color) = (0.16, 0.05, 0.04, 1)
        _BurnIntensity ("Burn Glow Intensity (above 1 feeds Bloom)", Range(1, 4)) = 2.2
        _BurnRimMin ("Flame Band At Ignite (UV)", Range(0.005, 0.1)) = 0.018
        _BurnRimMax ("Flame Band At Burn-Out (UV)", Range(0.01, 0.2)) = 0.05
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

        Cull Off
        Lighting Off
        ZWrite Off
        Blend SrcAlpha OneMinusSrcAlpha

        Pass
        {
            Name "OutlineGlow"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"

            struct appdata
            {
                float4 vertex : POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            struct v2f
            {
                float4 vertex : SV_POSITION;
                float4 color  : COLOR;
                float2 uv     : TEXCOORD0;
            };

            TEXTURE2D(_MainTex); SAMPLER(sampler_MainTex);
            float4 _MainTex_ST;
            float4 _MainTex_TexelSize;
            float4 _Color;
            float4 _OutlineColor;
            float _OutlineWidth;
            float _GlowIntensity;

            float _BurnAmount;
            float4 _BurnHot;
            float4 _BurnEdge;
            float4 _CharColor;
            float _BurnIntensity;
            float _BurnRimMin;
            float _BurnRimMax;

            v2f vert(appdata v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                o.color = v.color * _Color;
                return o;
            }

            // ---------------------------------------------------------------- noise

            float Hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float ValueNoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float a = Hash21(i);
                float b = Hash21(i + float2(1, 0));
                float c = Hash21(i + float2(0, 1));
                float d = Hash21(i + float2(1, 1));
                float2 u = f * f * (3.0 - 2.0 * f);
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float Fbm(float2 p)
            {
                float v = 0.0, amp = 0.55;
                for (int k = 0; k < 3; k++)
                {
                    v += ValueNoise(p) * amp;
                    p = p * 2.03 + 7.1;
                    amp *= 0.5;
                }
                return v / 0.9625; // normalise to ~0..1
            }

            float AlphaAt(float2 uv) { return SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, uv).a; }

            // ---------------------------------------------------------------- burning

            half4 Burn(float2 uv, half4 c)
            {
                float t = _Time.y;
                float stage = saturate(_BurnAmount);        // 0..1 while burning
                float away = saturate(_BurnAmount - 1.0);   // 0..1 while burning away

                // Fire noise licking upward, and a slower one for the char pattern.
                float fire = Fbm(uv * float2(6.0, 4.5) + float2(0.0, -t * 1.6));
                float flick = 0.75 + 0.25 * sin(t * 13.0 + fire * 9.0);
                float charN = Fbm(uv * 5.0 + 3.7);

                // How close this pixel is to the silhouette edge (0 deep inside -> 1 at the edge).
                // The band widens as the burn progresses, so the flame visibly eats inward.
                float r = lerp(_BurnRimMin, _BurnRimMax, stage) * (0.75 + 0.5 * fire);
                float2 o1 = float2(r, 0), o2 = float2(0, r), o3 = float2(r, r) * 0.7071, o4 = float2(r, -r) * 0.7071;
                float aSum = AlphaAt(uv + o1) + AlphaAt(uv - o1) + AlphaAt(uv + o2) + AlphaAt(uv - o2)
                           + AlphaAt(uv + o3) + AlphaAt(uv - o3) + AlphaAt(uv + o4) + AlphaAt(uv - o4);
                float edge = 1.0 - saturate(aSum / 8.0);
                edge = saturate(edge * 1.8);

                half3 col = c.rgb;

                // Fire-lit warm tint from the start, then charring as it burns.
                col = lerp(col, col * half3(1.18, 0.78, 0.55), 0.3 + 0.35 * stage);
                col = lerp(col, _CharColor.rgb, stage * 0.5 * (0.55 + 0.45 * charN));

                // Glowing ember cracks spreading through the tile.
                float crack = 1.0 - abs(Fbm(uv * 7.0 + float2(t * 0.05, t * 0.08)) * 2.0 - 1.0);
                crack = pow(saturate(crack), 9.0) * smoothstep(0.0, 0.6, stage + 0.12);
                col += _BurnEdge.rgb * _BurnIntensity * crack * flick * 0.9;

                // Flame band along the silhouette - hot yellow at the very edge, orange inside it.
                float rim = edge * (0.55 + 0.45 * fire) * flick;
                half3 rimCol = lerp(_BurnEdge.rgb, _BurnHot.rgb, saturate(edge * 1.4 - 0.35 + fire * 0.3));
                col = lerp(col, rimCol * _BurnIntensity, saturate(rim));

                float a = c.a;

                // Burning away: erode to ash along a white-hot front.
                if (away > 0.0)
                {
                    float solid = charN - away * 1.15;
                    if (solid < 0.0) a = 0.0;
                    else if (solid < 0.14)
                    {
                        float e = 1.0 - solid / 0.14;
                        col = lerp(col, _BurnHot.rgb * _BurnIntensity * 1.35, e);
                    }
                    col = lerp(col, _CharColor.rgb, away * 0.35);
                }

                return half4(col, a);
            }

            // ---------------------------------------------------------------- main

            half4 frag(v2f i) : SV_Target
            {
                half4 baseColor = SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv) * i.color;

                if (_BurnAmount > 0.001 && baseColor.a > 0.004)
                    return Burn(i.uv, baseColor);

                if (_GlowIntensity <= 0.001 || baseColor.a > 0.1)
                    return baseColor; // fully inside the sprite, or glow off - no outline work needed

                float2 texel = _MainTex_TexelSize.xy * max(_OutlineWidth, 0.0001);
                float neighborAlpha = 0;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(texel.x, 0)).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(texel.x, 0)).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(0, texel.y)).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - float2(0, texel.y)).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + texel).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv - texel).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(texel.x, -texel.y)).a;
                neighborAlpha += SAMPLE_TEXTURE2D(_MainTex, sampler_MainTex, i.uv + float2(-texel.x, texel.y)).a;

                if (neighborAlpha <= 0.1)
                    return baseColor; // no nearby opaque pixel - not an edge, stays fully transparent

                half4 outline = _OutlineColor;
                outline.a *= _GlowIntensity;
                return outline;
            }
            ENDHLSL
        }
    }
}
