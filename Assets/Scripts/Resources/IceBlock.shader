Shader "Match3/IceBlock"
{
    // Procedural ice block drawn over a frozen tile, inside its lock frame - no textures needed.
    // Symbol creates a child SpriteRenderer for it at runtime (see Symbol.UpdateLockIce), the same
    // size as the lock frame quad (1.25x the tile), so the ice tucks under the frame.
    //
    // Look: tinted ice with chunky crystal facets, frost thick at the rim, a lit bevel, glossy
    // streaks, a shine sweep and twinkles. As the tile takes hits it CRACKS from an impact point
    // (rays first, then a web of cracks) and flashes on every hit. Temporary locks also melt:
    // the frost clears and drips run down as the countdown to the next melt runs out.
    //
    // Per tile (MaterialPropertyBlock, set by Symbol):
    //   _Seed     desyncs tiles             _Layers  1..3, thicker ice per layer
    //   _Damage   0..1 (layers lost / layers it started with) -> cracks
    //   _HitTime  time of the last hit (Time.timeSinceLevelLoad) -> flash
    //   _Melt     0..1 progress to the next auto-melt (temporary locks)
    // Variants are just materials: IceBlock (clear ice) and IceBlock Black (black ice) - set per
    // lock behaviour in the LockVisualConfig asset.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused - ice is procedural)", 2D) = "white" {}
        _Body ("Ice Body (rgb tint, a = opacity)", Color) = (0.55, 0.85, 1.0, 0.30)
        _Frost ("Frost", Color) = (0.92, 0.98, 1.0, 1)
        _Hi ("Highlights / Shine", Color) = (1, 1, 1, 1)
        _Crack ("Cracks", Color) = (1, 1, 1, 1)
        _FrostAmount ("Frost Across The Middle", Range(0, 2)) = 1
        _Intensity ("Overall Intensity", Range(0, 2)) = 1

        [Header(Per tile set from code)]
        _Seed ("Seed", Float) = 0
        _Layers ("Layers", Range(1, 3)) = 1
        _Damage ("Damage", Range(0, 1)) = 0
        _HitTime ("Last Hit Time", Float) = -100
        _Melt ("Melt", Range(0, 1)) = 0
    }

    SubShader
    {
        Tags
        {
            "Queue" = "Transparent"
            "IgnoreProjector" = "True"
            "RenderType" = "Transparent"
            "PreviewType" = "Plane"
            "RenderPipeline" = "UniversalPipeline"
        }

        Cull Off
        Lighting Off
        ZWrite Off
        Blend One OneMinusSrcAlpha // premultiplied

        Pass
        {
            Name "IceBlock"
            HLSLPROGRAM
            #pragma vertex vert
            #pragma fragment frag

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
            };

            CBUFFER_START(UnityPerMaterial)
                float4 _Body, _Frost, _Hi, _Crack;
                float _FrostAmount, _Intensity;
                float _Seed, _Layers, _Damage, _HitTime, _Melt;
            CBUFFER_END

            // ---- IceBlock core (shared by the GLSL look-dev harness and IceBlock.shader) ----
            static const float ICE_HALF = 0.72;
            static const float ICE_RAD = 0.21;
            static const float ICE_TAU = 6.2831853;

            float ice_sq(float x) { return x * x; }
            float ice_hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float ice_hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }
            float2 ice_hash22(float2 p) { return float2(ice_hash21(p), ice_hash21(p + float2(37.2, 11.9))); }
            float ice_sdRoundBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }
            float ice_vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = ice_hash21(i), b = ice_hash21(i + float2(1.0, 0.0));
                float c = ice_hash21(i + float2(0.0, 1.0)), d = ice_hash21(i + float2(1.0, 1.0));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }
            float ice_fbm(float2 p)
            {
                float s = 0.0;
                float a = 0.5;
                for (int i = 0; i < 4; i++) { s += a * ice_vnoise(p); p = p * 2.03 + float2(17.1, 9.2); a *= 0.5; }
                return s;
            }
            // x = distance to the nearest cell edge, y = cell id (0..1)
            float2 ice_voronoi(float2 x)
            {
                float2 n = floor(x);
                float2 f = frac(x);
                float md = 8.0;
                float2 mr = float2(0.0, 0.0);
                float2 mg = float2(0.0, 0.0);
                float id = 0.0;
                for (int j = -1; j <= 1; j++)
                for (int i = -1; i <= 1; i++)
                {
                    float2 g = float2(float(i), float(j));
                    float2 r = g + ice_hash22(n + g) - f;
                    float dd = dot(r, r);
                    if (dd < md) { md = dd; mr = r; mg = g; id = ice_hash21(n + g); }
                }
                float me = 8.0;
                for (int j2 = -2; j2 <= 2; j2++)
                for (int i2 = -2; i2 <= 2; i2++)
                {
                    float2 g = mg + float2(float(i2), float(j2));
                    float2 r = g + ice_hash22(n + g) - f;
                    float2 dr = r - mr;
                    if (dot(dr, dr) > 0.00001) me = min(me, dot(0.5 * (mr + r), normalize(dr)));
                }
                return float2(me, id);
            }

            // p: -1..1 across the quad (1.25x the tile, same as the lock frame quad).
            // Returns premultiplied colour.
            float4 iceBlock(float2 p, float t, float seed, float layers, float damage, float hitAge, float melt,
                            float4 bodyCol, float3 frostCol, float3 hiCol, float3 crackCol, float frostAmount, float aa)
            {
                float d = ice_sdRoundBox(p, float2(ICE_HALF, ICE_HALF), ICE_RAD);
                float inside = 1.0 - smoothstep(-aa, aa, d);
                float L = clamp(layers, 1.0, 3.0) - 1.0;
                float edge = saturate(-d / 0.4);               // 0 at the rim, 1 deep inside
                float2 lightDir = normalize(float2(-0.6, 0.75));

                // Outward normal of the block (for the bevel).
                float2 e = float2(0.003, 0.0);
                float2 g = float2(ice_sdRoundBox(p + e.xy, float2(ICE_HALF, ICE_HALF), ICE_RAD) - ice_sdRoundBox(p - e.xy, float2(ICE_HALF, ICE_HALF), ICE_RAD),
                                  ice_sdRoundBox(p + e.yx, float2(ICE_HALF, ICE_HALF), ICE_RAD) - ice_sdRoundBox(p - e.yx, float2(ICE_HALF, ICE_HALF), ICE_RAD));
                g = g / max(length(g), 0.00001);

                // Body: tinted, a touch denser per extra layer, with chunky crystal facets.
                float2 vo = ice_voronoi((p + seed * 5.3) * 2.3);
                float facet = lerp(0.82, 1.18, vo.y);
                float fracture = (1.0 - smoothstep(0.0, 0.018, vo.x)) * 0.16 * (0.4 + 0.6 * (1.0 - edge));
                float3 rgb = bodyCol.rgb * facet;
                float alpha = bodyCol.a + 0.07 * L;

                // Frost: thick at the rim, wispy across the middle; melting clears it.
                float fro = ice_fbm(p * 3.4 + seed * 7.0);
                float frost = saturate((1.0 - edge) * 1.25 * fro + fro * fro * 0.55 * frostAmount);
                frost *= (1.0 - melt * 0.65);
                rgb = lerp(rgb, frostCol, frost * 0.85);
                alpha = alpha + (1.0 - alpha) * frost * 0.75;
                rgb = lerp(rgb, hiCol, fracture);
                alpha = alpha + (1.0 - alpha) * fracture * 0.5;

                // Bevel: lit top-left rim, shaded bottom-right rim.
                float rim = exp(d * 16.0);
                float lit = saturate(dot(g, lightDir));
                float shade = saturate(dot(g, -lightDir));
                rgb += hiCol * rim * lit * 0.95;
                rgb *= 1.0 - rim * shade * 0.4;
                alpha = alpha + (1.0 - alpha) * rim * 0.45;

                // Glossy streaks in the top-left + a shine sweep every few seconds.
                float c = (p.x - p.y) * 0.7071;
                float along = (p.x + p.y) * 0.7071;
                float streak = (exp(-ice_sq((c + 0.62) / 0.075)) + 0.7 * exp(-ice_sq((c + 0.4) / 0.028)))
                             * (1.0 - smoothstep(0.25, 0.55, abs(along)));
                float s = frac(t / 3.4 + seed * 0.37);
                float pos = lerp(-1.7, 1.7, saturate(s / 0.32));
                float sweep = exp(-ice_sq((c - pos) * 4.2)) * step(s, 0.32);
                rgb += hiCol * (streak * 0.6 + sweep * 0.75);
                alpha = alpha + (1.0 - alpha) * (streak * 0.3 + sweep * 0.25);

                // Twinkles.
                for (int k = 0; k < 3; k++)
                {
                    float fk = float(k);
                    float cyc = t * 0.75 + fk * 0.41 + seed * 2.7;
                    float id = floor(cyc);
                    float env = sin(3.14159 * frac(cyc));
                    env = env * env * env;
                    float2 cpos = (float2(ice_hash11(id * 13.7 + fk * 3.1 + seed * 91.0), ice_hash11(id * 7.9 + fk * 5.3 + seed * 37.0)) - 0.5) * 1.1;
                    float2 v = p - cpos;
                    float star = exp(-abs(v.x) * 80.0) * exp(-abs(v.y) * 11.0) + exp(-abs(v.y) * 80.0) * exp(-abs(v.x) * 11.0);
                    star += exp(-dot(v, v) * 1200.0);
                    rgb += hiCol * star * env * 1.4;
                    alpha = max(alpha, saturate(star * env) * 0.8);
                }

                // Cracks: rays from an impact point, plus a web of cell cracks once it's badly hurt.
                float hit = exp(-max(hitAge, 0.0) * 6.0);
                float crack = 0.0;
                float crackShadow = 0.0;
                if (damage > 0.001)
                {
                    float2 ip = (float2(ice_hash11(seed * 31.0 + 1.0), ice_hash11(seed * 57.0 + 2.0)) - 0.5) * 0.7;
                    float2 v = p - ip;
                    float r = length(v);
                    float ang = atan2(v.y, v.x);
                    float N = 7.0;
                    float a = ang / ICE_TAU * N + seed * 3.0 + (ice_fbm(float2(r * 4.0, ang * 1.3) + seed) - 0.5) * 0.9;
                    float ray = floor(a);
                    float la = abs(frac(a + 0.5) - 0.5) * (ICE_TAU / N) * r;
                    float rayLen = (0.35 + damage * 1.25) * lerp(0.55, 1.0, ice_hash11(ray + seed * 17.0));
                    float fadeLen = 1.0 - smoothstep(rayLen * 0.7, rayLen, r);
                    float w = 0.008 + 0.006 * damage;
                    crack = (1.0 - smoothstep(w * 0.5, w, la)) * fadeLen;
                    crackShadow = (1.0 - smoothstep(w, w * 3.0, la)) * fadeLen;

                    float2 web = ice_voronoi((p + seed * 2.1) * 3.6);
                    float webMask = smoothstep(0.3, 0.6, damage) * (1.0 - smoothstep(damage * 0.55, damage * 0.85, r));
                    float webLine = (1.0 - smoothstep(0.006, 0.014, web.x)) * webMask;
                    crack = max(crack, webLine);
                    crackShadow = max(crackShadow, (1.0 - smoothstep(0.014, 0.035, web.x)) * webMask);

                    // Crushed spot where it was hit.
                    float core = exp(-r * r * 140.0) * damage;
                    crack = max(crack, core);
                }
                rgb *= 1.0 - crackShadow * 0.45;
                rgb = lerp(rgb, crackCol, crack);
                rgb += crackCol * crack * hit * 1.6;
                alpha = max(alpha, crack * 0.95);
                alpha = max(alpha, crackShadow * 0.55);

                // Hit flash.
                rgb += hiCol * hit * 0.45 * edge;
                alpha = alpha + (1.0 - alpha) * hit * 0.25;

                // Melting (temporary locks): clearer toward the bottom + drips sliding down.
                if (melt > 0.001)
                {
                    float low = smoothstep(0.35, -0.75, p.y);
                    alpha *= 1.0 - melt * 0.45 * low;
                    for (int k2 = 0; k2 < 3; k2++)
                    {
                        float fk = float(k2);
                        float ph = frac(t * 0.35 + fk * 0.33 + seed);
                        float cell = floor(t * 0.35 + fk * 0.33 + seed);
                        float x = (ice_hash11(cell * 5.1 + fk * 9.7 + seed * 13.0) - 0.5) * 1.1;
                        float y = lerp(0.1, -0.7, ph * ph);
                        float2 dv = (p - float2(x, y)) * float2(1.0, 0.55);
                        float drip = exp(-dot(dv, dv) * 500.0) * saturate(melt * 1.5) * (1.0 - ph * 0.5);
                        rgb += hiCol * drip * 1.2;
                        alpha = max(alpha, drip * 0.7);
                    }
                }

                alpha = saturate(alpha) * inside;
                return float4(saturate(rgb) * alpha, alpha);
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.uv = v.texcoord;
                o.color = v.color;
                return o;
            }

            half4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float aa = fwidth(ice_sdRoundBox(p, float2(ICE_HALF, ICE_HALF), ICE_RAD)) * 1.2;
                float hitAge = _Time.y - _HitTime;
                float4 c = iceBlock(p, _Time.y, _Seed, _Layers, saturate(_Damage), hitAge, saturate(_Melt),
                                    _Body, _Frost.rgb, _Hi.rgb, _Crack.rgb, _FrostAmount, aa);
                float fade = IN.color.a * _Intensity;
                return half4(c.rgb * IN.color.rgb * fade, c.a * IN.color.a);
            }
            ENDHLSL
        }
    }
}
