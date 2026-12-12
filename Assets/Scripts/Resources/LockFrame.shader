Shader "Match3/LockFrame"
{
    // Animated, fully procedural frame drawn around a frozen/locked tile - no textures needed.
    // Symbol creates a child SpriteRenderer for it at runtime (see Symbol.UpdateLockFrame) using
    // Resources/LockFrame.mat, sized 1.25x the tile so the glow has room; the frame itself sits
    // just inside the tile edge.
    //
    // _Mode 0 = frozen tile that FALLS: icy blue bevel, crystal facets, shine sweep, twinkles.
    // _Mode 1 = gold casino bevel, chasing marquee bulbs, hot pulsing glow (was the blocker look;
    //           kept here unchanged for other uses).
    // _Mode 2 = BLOCKER FUNNEL: downward triangle with a steel bevel, hot chevrons flowing down
    //           inside it, energy pulses sliding down its sides and sparks dripping out of the tip -
    //           "tiles go around and down past this one".
    // _Layers (1..3) thickens the frame and boosts the glow. _Seed desyncs tiles from each other.
    // Symbol sets all three per tile through a MaterialPropertyBlock.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused - frame is procedural)", 2D) = "white" {}
        _Mode ("Mode (0 = falls, 1 = gold marquee, 2 = funnel)", Range(0, 2)) = 0
        _Layers ("Layers", Range(1, 3)) = 1
        _Seed ("Seed", Float) = 0
        _Intensity ("Overall Intensity", Range(0, 2)) = 1

        [Header(Falling frozen tile)]
        _IceDeep ("Ice Deep", Color) = (0.03, 0.22, 0.65, 1)
        _IceMid ("Ice Mid", Color) = (0.25, 0.80, 1.00, 1)
        _IceHi ("Ice Highlight", Color) = (0.92, 1.00, 1.00, 1)
        _IceGlow ("Ice Glow", Color) = (0.20, 0.75, 1.00, 1)

        [Header(Blocker)]
        _GoldDeep ("Gold Deep", Color) = (0.45, 0.16, 0.02, 1)
        _GoldMid ("Gold Mid", Color) = (1.00, 0.70, 0.12, 1)
        _GoldHi ("Gold Highlight", Color) = (1.00, 0.98, 0.78, 1)
        _BlockerGlow ("Blocker Glow", Color) = (1.00, 0.28, 0.08, 1)
        _BulbOn ("Bulb On", Color) = (1.00, 0.97, 0.80, 1)
        _BulbOff ("Bulb Off", Color) = (0.55, 0.20, 0.05, 1)
        _ChaseSpeed ("Bulb Chase Speed", Float) = 2.2

        [Header(Blocker funnel)]
        _FunnelDeep ("Funnel Steel Deep", Color) = (0.07, 0.08, 0.14, 1)
        _FunnelMid ("Funnel Steel Mid", Color) = (0.55, 0.62, 0.76, 1)
        _FunnelHi ("Funnel Steel Highlight", Color) = (1.00, 1.00, 1.00, 1)
        _FunnelEnergy ("Funnel Chevrons / Sparks", Color) = (1.00, 0.55, 0.10, 1)
        _FunnelGlow ("Funnel Glow", Color) = (1.00, 0.32, 0.06, 1)
        _FlowSpeed ("Funnel Flow Speed", Float) = 1.8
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
        Blend One OneMinusSrcAlpha // premultiplied: frame is opaque-ish, outer glow is additive

        Pass
        {
            Name "LockFrame"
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
                float _Mode, _Layers, _Seed, _Intensity, _ChaseSpeed, _FlowSpeed;
                float4 _IceDeep, _IceMid, _IceHi, _IceGlow;
                float4 _GoldDeep, _GoldMid, _GoldHi, _BlockerGlow, _BulbOn, _BulbOff;
                float4 _FunnelDeep, _FunnelMid, _FunnelHi, _FunnelEnergy, _FunnelGlow;
            CBUFFER_END

            static const float HALF = 0.74;
            static const float RAD = 0.22;
            static const float TAU = 6.2831853;

            float sdRoundBox(float2 p, float2 b, float r)
            {
                float2 q = abs(p) - b + r;
                return length(max(q, 0.0)) + min(max(q.x, q.y), 0.0) - r;
            }
            float hash11(float n) { return frac(sin(n * 127.1) * 43758.5453); }
            float hash21(float2 p) { return frac(sin(dot(p, float2(127.1, 311.7))) * 43758.5453); }

            // Perimeter coordinate 0..4, one unit per side.
            float perimCoord(float2 p)
            {
                float2 a = abs(p);
                if (a.x >= a.y) return p.x > 0.0 ? 0.0 + (p.y / HALF * 0.5 + 0.5) : 2.0 + (-p.y / HALF * 0.5 + 0.5);
                return p.y > 0.0 ? 1.0 + (-p.x / HALF * 0.5 + 0.5) : 3.0 + (p.x / HALF * 0.5 + 0.5);
            }
            float2 perimPoint(float s)
            {
                s = fmod(s, 4.0);
                float side = floor(s);
                float f = frac(s) * 2.0 - 1.0;
                if (side < 0.5) return float2(HALF, f * HALF);
                if (side < 1.5) return float2(-f * HALF, HALF);
                if (side < 2.5) return float2(-HALF, -f * HALF);
                return float2(f * HALF, -HALF);
            }

            // Signed distance to a triangle (negative inside) - Inigo Quilez.
            float sdTriangle(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
                float2 pq0 = v0 - e0 * clamp(dot(v0, e0) / dot(e0, e0), 0.0, 1.0);
                float2 pq1 = v1 - e1 * clamp(dot(v1, e1) / dot(e1, e1), 0.0, 1.0);
                float2 pq2 = v2 - e2 * clamp(dot(v2, e2) / dot(e2, e2), 0.0, 1.0);
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            // Mode 2: downward funnel for blocker locks.
            static const float2 FUN_A = float2(-0.62, 0.62);
            static const float2 FUN_B = float2(0.62, 0.62);
            static const float2 FUN_C = float2(0.0, -0.56);
            static const float FUN_R = 0.1;
            float sdFunnel(float2 p) { return sdTriangle(p, FUN_A, FUN_B, FUN_C) - FUN_R; }

            half4 FunnelFrag(float2 p, float4 vcol)
            {
                float t = _Time.y * _FlowSpeed;
                float seed = _Seed;
                float L = clamp(_Layers, 1.0, 3.0) - 1.0;

                float d = sdFunnel(p);
                float aa = fwidth(d) * 1.2;
                float w = 0.06 + 0.012 * L;
                float band = clamp(d / w, -1.0, 1.0);
                float bandMask = 1.0 - smoothstep(w - aa, w + aa, abs(d));

                // Steel tube bevel lit from the top-left.
                float2 e = float2(0.002, 0.0);
                float2 g = float2(sdFunnel(p + e.xy) - sdFunnel(p - e.xy), sdFunnel(p + e.yx) - sdFunnel(p - e.yx));
                g = g / max(length(g), 1e-5);
                float3 n = normalize(float3(g * band, sqrt(max(0.0, 1.0 - band * band)) + 0.0001));
                float3 lightDir = normalize(float3(-0.55, 0.65, 0.55));
                float diff = saturate(dot(n, lightDir));
                float spec = pow(saturate(dot(reflect(-lightDir, n), float3(0, 0, 1))), 24.0);
                float3 metal = lerp(_FunnelDeep.rgb, _FunnelMid.rgb, smoothstep(0.0, 0.7, diff));
                metal = lerp(metal, _FunnelHi.rgb, smoothstep(0.7, 1.0, diff) * 0.6) + _FunnelHi.rgb * spec * 0.9;

                // Energy pulses sliding DOWN the two slanted sides toward the tip.
                float slanted = 1.0 - smoothstep(0.45, 0.6, p.y);
                float runner = pow(1.0 - abs(frac(p.y * 1.4 + t + seed) - 0.5) * 2.0, 8.0);
                metal += _FunnelEnergy.rgb * runner * 1.2 * slanted;

                float3 rgb = metal * bandMask;
                float alpha = bandMask;

                // Chevrons (V shapes) flowing down inside, brighter toward the tip. Partly opaque so
                // they read on light tiles too; the art still shows between them.
                float inside = 1.0 - smoothstep(-w - 0.03, -w, d);
                float v = (p.y - abs(p.x) * 0.95) * 3.2 + t * 1.3 + seed;
                float fv = frac(v);
                float chev = smoothstep(0.42, 0.55, fv) * (1.0 - smoothstep(0.8, 0.95, fv));
                float depth = saturate((0.62 - p.y) / 1.25);
                float k = chev * inside * (0.35 + 0.65 * depth);
                rgb = rgb * (1.0 - k * 0.6) + _FunnelEnergy.rgb * k * 0.95;
                alpha = max(alpha, k * 0.6);

                // Hot spot at the tip + sparks dripping out of it, down into the tile below.
                float2 tip = float2(0.0, FUN_C.y - FUN_R);
                float2 dt2 = p - tip;
                float tipPulse = 0.7 + 0.3 * sin(_Time.y * 7.0 + seed * TAU);
                rgb += _FunnelGlow.rgb * exp(-dot(dt2, dt2) * 55.0) * tipPulse * 1.3;
                [unroll]
                for (int k = 0; k < 3; k++)
                {
                    float fk = (float)k;
                    float ph = frac(t * 0.9 + fk / 3.0 + seed);
                    float2 c = tip + float2((hash11(floor(t * 0.9 + fk / 3.0 + seed) * 7.3 + fk) - 0.5) * 0.12, -ph * 0.32);
                    float2 dv = p - c;
                    float spark = exp(-dot(dv, dv) * 1400.0) * (1.0 - ph);
                    rgb += _FunnelEnergy.rgb * spark * 2.0;
                    alpha = max(alpha, spark * 0.6);
                }

                // Pulsing glow hugging the triangle, inside and out.
                float pulse = 0.65 + 0.35 * sin(_Time.y * 4.0 + seed * TAU);
                float strength = pulse * (1.0 + 0.3 * L);
                float edgeFade = 1.0 - smoothstep(0.86, 0.99, max(abs(p.x), abs(p.y)));
                float outer = exp(-max(d - w, 0.0) * 13.0) * step(w, d) * strength * edgeFade;
                float innerG = exp(-max(-d - w, 0.0) * 12.0) * step(d, -w) * strength * 0.25;
                rgb += _FunnelGlow.rgb * (outer + innerG);
                alpha = max(alpha, innerG * 0.3);

                float fade = vcol.a * _Intensity;
                return half4(rgb * vcol.rgb * fade, saturate(alpha) * vcol.a);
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
                if (_Mode > 1.5) return FunnelFrag(IN.uv * 2.0 - 1.0, IN.color);

                float t = _Time.y;
                float mode = step(0.5, _Mode);
                float seed = _Seed;
                float2 p = IN.uv * 2.0 - 1.0;

                float d = sdRoundBox(p, HALF, RAD);
                float aa = fwidth(d) * 1.2;
                float L = clamp(_Layers, 1.0, 3.0) - 1.0;
                float w = lerp(0.055, 0.085, mode) + 0.012 * L;
                float band = clamp(d / w, -1.0, 1.0);
                float bandMask = 1.0 - smoothstep(w - aa, w + aa, abs(d));

                // Tube bevel lit from the top-left (SDF gradient = outward normal).
                float2 e = float2(0.002, 0.0);
                float2 g = normalize(float2(sdRoundBox(p + e.xy, HALF, RAD) - sdRoundBox(p - e.xy, HALF, RAD),
                                            sdRoundBox(p + e.yx, HALF, RAD) - sdRoundBox(p - e.yx, HALF, RAD)));
                float3 n = normalize(float3(g * band, sqrt(max(0.0, 1.0 - band * band)) + 0.0001));
                float3 lightDir = normalize(float3(-0.55, 0.65, 0.55));
                float diff = saturate(dot(n, lightDir));
                float spec = pow(saturate(dot(reflect(-lightDir, n), float3(0, 0, 1))), 24.0);

                float3 deep    = lerp(_IceDeep.rgb, _GoldDeep.rgb, mode);
                float3 mid     = lerp(_IceMid.rgb,  _GoldMid.rgb,  mode);
                float3 hi      = lerp(_IceHi.rgb,   _GoldHi.rgb,   mode);
                float3 glowCol = lerp(_IceGlow.rgb, _BlockerGlow.rgb, mode);

                float3 metal = lerp(deep, mid, smoothstep(0.0, 0.7, diff));
                metal = lerp(metal, hi, smoothstep(0.7, 1.0, diff) * 0.6) + hi * spec * 0.9;

                // Ice: big diagonal crystal facets so it reads as ice, not chrome.
                float2 r45 = float2(p.x + p.y, p.x - p.y) * 0.7071;
                float facet = hash21(floor((r45 + seed) * 7.0));
                metal *= lerp(0.9 + 0.22 * facet, 1.0, mode);

                // Diagonal shine sweep with a pause between passes.
                float period = lerp(2.6, 1.7, mode);
                float s = frac(t / period + seed);
                float sweepPos = lerp(-2.4, 2.4, saturate(s / 0.42));
                float q = (p.x - p.y) * 0.7071;
                float shine = exp(-pow((q - sweepPos) * 5.5, 2.0)) * step(s, 0.42);
                metal += hi * shine * 1.4;

                float3 rgb = metal * bandMask;
                float alpha = bandMask;

                // Blocker: 16 marquee bulbs chasing around the frame.
                if (mode > 0.5)
                {
                    float sc = perimCoord(p) * 4.0;
                    float idx = floor(sc);
                    float f = frac(sc) - 0.5;
                    float spacing = (HALF * 2.0) / 4.0;
                    float bd = length(float2(f * spacing, d));
                    float bulbR = w * 0.55;
                    float bulb = 1.0 - smoothstep(bulbR - aa, bulbR + aa, bd);
                    float chase = pow(0.5 + 0.5 * cos(TAU * (idx / 3.0 - t * _ChaseSpeed)), 3.0);
                    float3 bulbCol = lerp(_BulbOff.rgb, _BulbOn.rgb, chase);
                    float halo = exp(-bd * bd / (bulbR * bulbR * 3.5)) * chase;
                    rgb = lerp(rgb, bulbCol, bulb) + float3(1.0, 0.85, 0.45) * halo * 0.9;
                    alpha = max(alpha, bulb);
                }

                // Pulsing glows - blocker pulses fast and hot, ice breathes slowly.
                float pulse = mode < 0.5 ? 0.55 + 0.25 * sin(t * 2.2 + seed * TAU)
                                         : 0.65 + 0.35 * sin(t * 6.0 + seed * TAU);
                float strength = pulse * (1.0 + 0.3 * L);
                float edgeFade = 1.0 - smoothstep(0.86, 0.99, max(abs(p.x), abs(p.y)));
                float outer = exp(-max(d - w, 0.0) * lerp(16.0, 12.0, mode)) * step(w, d) * strength * edgeFade;
                float inner = exp(-max(-d - w, 0.0) * lerp(18.0, 11.0, mode)) * step(d, -w) * strength * lerp(0.35, 0.55, mode);
                rgb += glowCol * (outer + inner);
                alpha = max(alpha, inner * 0.35); // outer glow stays purely additive - no dark halo

                // Ice: little 4-point stars popping along the frame.
                if (mode < 0.5)
                {
                    [unroll]
                    for (int k = 0; k < 3; k++)
                    {
                        float fk = (float)k;
                        float cyc = t * 0.9 + fk * 0.37 + seed * 3.1;
                        float id = floor(cyc);
                        float env = sin(3.14159 * frac(cyc));
                        env = env * env * env;
                        float2 c = perimPoint(hash11(id * 13.7 + fk * 3.3 + seed * 91.0) * 4.0);
                        float2 v = p - c;
                        float star = exp(-abs(v.x) * 70.0) * exp(-abs(v.y) * 9.0) + exp(-abs(v.y) * 70.0) * exp(-abs(v.x) * 9.0);
                        star += exp(-dot(v, v) * 900.0);
                        rgb += float3(0.9, 1.0, 1.0) * star * env * 1.6;
                        alpha = max(alpha, saturate(star * env));
                    }
                }

                // Premultiplied output; SpriteRenderer color/alpha still fades it as a whole.
                float fade = IN.color.a * _Intensity;
                return half4(rgb * IN.color.rgb * fade, saturate(alpha) * IN.color.a);
            }
            ENDHLSL
        }
    }
}
