Shader "Match3/UI/MapMarker"
{
    // Procedural "you are here" visuals for the map screen (MapScreenUI) - no textures needed.
    //   _Mode 0 = SPOTLIGHT behind the current node: rotating sunburst rays, gold bevel ring with
    //             chasing bulbs, looping shockwave rings, orbiting sparkles.
    //   _Mode 1 = MAP PIN floating above the node: gold bevel rim, magenta enamel, ruby jewel,
    //             shine sweep and twinkle.
    // _Mode is set once per Image (MapScreenUI gives each its own material instance). The animated
    // values are GLOBAL shader properties set by MapScreenUI with Shader.SetGlobalFloat - globals
    // still reach the hidden material copy that a uGUI Mask renders with, per-material values don't:
    //   _MapMarkerTime   - unscaled time, so it animates even while Time.timeScale is 0.
    //   _MapMarkerEnergy - 0..1 spin-up while the marker travels to the next node.
    //   _MapMarkerBurst  - 1 -> 0 arrival flash + shockwave.
    Properties
    {
        [PerRendererData] _MainTex ("Sprite (unused - procedural)", 2D) = "white" {}
        _Color ("Tint", Color) = (1, 1, 1, 1)
        _Mode ("Mode (0 = spotlight, 1 = pin)", Range(0, 1)) = 0
        _RingRadius ("Spotlight Ring Radius", Range(0.2, 0.8)) = 0.52

        [Header(Palette)]
        _GoldDeep ("Gold Deep", Color) = (0.45, 0.16, 0.02, 1)
        _GoldMid ("Gold Mid", Color) = (1.00, 0.72, 0.15, 1)
        _GoldHi ("Gold Highlight", Color) = (1.00, 0.98, 0.80, 1)
        _RayInner ("Rays Inner", Color) = (1.00, 0.78, 0.20, 1)
        _RayOuter ("Rays Outer", Color) = (1.00, 0.20, 0.60, 1)
        _Halo ("Halo", Color) = (1.00, 0.45, 0.10, 1)
        _Gem ("Pin Jewel", Color) = (1.00, 0.15, 0.35, 1)
        _Enamel ("Pin Enamel", Color) = (0.85, 0.10, 0.45, 1)

        // Standard uGUI masking boilerplate (works inside Mask / RectMask2D like UI/Default).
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
        Blend One OneMinusSrcAlpha // premultiplied - glows are additive, solid parts are opaque
        ColorMask [_ColorMask]

        Pass
        {
            Name "MapMarker"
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

            float4 _Color;
            float4 _ClipRect;
            float _Mode, _RingRadius;
            float _MapMarkerTime, _MapMarkerEnergy, _MapMarkerBurst; // globals - see header
            float4 _GoldDeep, _GoldMid, _GoldHi, _RayInner, _RayOuter, _Halo, _Gem, _Enamel;

            static const float TAU = 6.2831853;

            float sdCircle(float2 p, float r) { return length(p) - r; }

            float sdTri(float2 p, float2 p0, float2 p1, float2 p2)
            {
                float2 e0 = p1 - p0, e1 = p2 - p1, e2 = p0 - p2;
                float2 v0 = p - p0, v1 = p - p1, v2 = p - p2;
                float2 pq0 = v0 - e0 * saturate(dot(v0, e0) / dot(e0, e0));
                float2 pq1 = v1 - e1 * saturate(dot(v1, e1) / dot(e1, e1));
                float2 pq2 = v2 - e2 * saturate(dot(v2, e2) / dot(e2, e2));
                float s = sign(e0.x * e2.y - e0.y * e2.x);
                float2 d = min(min(float2(dot(pq0, pq0), s * (v0.x * e0.y - v0.y * e0.x)),
                                   float2(dot(pq1, pq1), s * (v1.x * e1.y - v1.y * e1.x))),
                                   float2(dot(pq2, pq2), s * (v2.x * e2.y - v2.y * e2.x)));
                return -sqrt(d.x) * sign(d.y);
            }

            float smin(float a, float b, float k)
            {
                float h = saturate(0.5 + 0.5 * (b - a) / k);
                return lerp(b, a, h) - k * h * (1.0 - h);
            }

            float star4(float2 v, float sharp, float len)
            {
                return exp(-abs(v.x) * sharp) * exp(-abs(v.y) * len)
                     + exp(-abs(v.y) * sharp) * exp(-abs(v.x) * len)
                     + exp(-dot(v, v) * sharp * sharp * 0.2);
            }

            float3 GoldBevel(float3 n)
            {
                float3 L = normalize(float3(-0.5, 0.7, 0.6));
                float diff = saturate(dot(n, L));
                float spec = pow(saturate(dot(reflect(-L, n), float3(0, 0, 1))), 20.0);
                float3 metal = lerp(_GoldDeep.rgb, _GoldMid.rgb, smoothstep(0.0, 0.7, diff));
                return lerp(metal, _GoldHi.rgb, smoothstep(0.7, 1.0, diff) * 0.6) + spec * 0.9;
            }

            // ---------------- spotlight ----------------
            float4 Spotlight(float2 p, float t, float energy, float burst)
            {
                float r = length(p);
                float a = atan2(p.y, p.x);
                float R = _RingRadius;
                float3 rgb = 0;
                float alpha = 0;
                float spin = t * (0.35 + 2.5 * energy);

                // sunburst rays
                float rays = pow(0.5 + 0.5 * cos(a * 12.0 + spin), 5.0);
                float rays2 = pow(0.5 + 0.5 * cos(a * 7.0 - spin * 1.6), 8.0);
                float rayFall = smoothstep(1.0, 0.5, r) * smoothstep(R - 0.05, R + 0.12, r);
                float3 rayCol = lerp(_RayInner.rgb, _RayOuter.rgb, smoothstep(0.5, 0.95, r));
                rgb += rayCol * (rays * 0.55 + rays2 * 0.35) * rayFall * (0.8 + 0.6 * burst + 0.5 * energy);

                // soft halo
                float halo = exp(-pow(max(r - R, 0.0) * 5.0, 2.0)) * step(R, r) * (0.45 + 0.15 * sin(t * 4.0));
                rgb += _Halo.rgb * halo;
                alpha = max(alpha, halo * 0.25);

                // looping shockwave rings
                [unroll]
                for (int k = 0; k < 2; k++)
                {
                    float ph = frac(t / 1.5 + k * 0.5);
                    float rr = lerp(R, 0.97, ph);
                    float ring = exp(-pow((r - rr) / 0.018, 2.0)) * pow(1.0 - ph, 1.6);
                    rgb += lerp(float3(1.0, 0.95, 0.7), _RayOuter.rgb, ph) * ring * 1.3;
                }

                // gold bevel ring
                float aa = fwidth(r) * 1.2;
                float w = 0.045;
                float dr = r - R;
                float band = clamp(dr / w, -1.0, 1.0);
                float bandMask = 1.0 - smoothstep(w - aa, w + aa, abs(dr));
                float3 n = normalize(float3(normalize(p + 1e-5) * band, sqrt(max(0.0, 1.0 - band * band)) + 1e-4));
                rgb = lerp(rgb, GoldBevel(n), bandMask);
                alpha = max(alpha, bandMask);

                // chasing bulbs on the ring
                float N = 14.0;
                float u = (a / TAU + 0.5) * N;
                float idx = floor(u);
                float f = frac(u) - 0.5;
                float bd = length(float2(f * TAU * R / N, dr));
                float bulbR = w * 0.62;
                float bulb = 1.0 - smoothstep(bulbR - aa, bulbR + aa, bd);
                float chase = pow(0.5 + 0.5 * cos(TAU * (idx / 3.5 - t * (2.0 + 3.0 * energy))), 3.0);
                float3 bulbCol = lerp(float3(0.55, 0.15, 0.1), float3(1.0, 0.97, 0.85), chase);
                rgb = lerp(rgb, bulbCol, bulb) + float3(1.0, 0.8, 0.4) * exp(-bd * bd / (bulbR * bulbR * 3.0)) * chase * 0.9;
                alpha = max(alpha, bulb);

                // orbiting sparkles
                [unroll]
                for (int s = 0; s < 3; s++)
                {
                    float ang = t * (1.1 + 1.5 * energy) + s * TAU / 3.0;
                    float rad = 0.66 + 0.05 * sin(t * 2.3 + s * 2.0);
                    float2 c = rad * float2(cos(ang), sin(ang));
                    float tw = 0.6 + 0.4 * sin(t * 7.0 + s * 2.1);
                    rgb += float3(1.0, 0.95, 0.8) * star4(p - c, 60.0, 9.0) * tw * 1.4;
                }

                // arrival burst (burst animates 1 -> 0)
                if (burst > 0.0)
                {
                    float ph = 1.0 - burst;
                    float rr = lerp(R, 1.0, ph);
                    float ring = exp(-pow((r - rr) / (0.03 + 0.05 * ph), 2.0)) * burst;
                    rgb += float3(1.0, 0.95, 0.75) * ring * 2.0;
                    rgb += float3(1.0, 0.9, 0.6) * exp(-r * r * 3.0) * burst * burst * 1.2;
                }

                float edgeFade = 1.0 - smoothstep(0.9, 1.0, r);
                return float4(rgb * edgeFade, saturate(alpha) * edgeFade);
            }

            // ---------------- map pin ----------------
            static const float2 PIN_C = float2(0.0, 0.22);

            float PinD(float2 p)
            {
                return smin(sdCircle(p - PIN_C, 0.52),
                            sdTri(p, float2(-0.40, 0.0), float2(0.40, 0.0), float2(0.0, -0.86)), 0.12);
            }

            float4 Pin(float2 p, float t)
            {
                float d = PinD(p);
                float aa = fwidth(d) * 1.2;
                float body = 1.0 - smoothstep(-aa, aa, d);
                float3 rgb = 0;

                // outer glow (additive)
                float glow = exp(-max(d, 0.0) * 9.0) * step(0.0, d) * (0.7 + 0.3 * sin(t * 5.0));
                rgb += float3(1.0, 0.55, 0.2) * glow;

                // gold rim bevel
                float rimW = 0.13;
                float band = saturate(-d / rimW) * 2.0 - 1.0;
                float2 e = float2(0.003, 0.0);
                float2 g = normalize(float2(PinD(p + e.xy) - PinD(p - e.xy), PinD(p + e.yx) - PinD(p - e.yx)) + 1e-5);
                float3 n = normalize(float3(g * -band, sqrt(max(0.0, 1.0 - band * band)) + 1e-4));
                float3 metal = GoldBevel(n);
                float rimMask = body * (1.0 - smoothstep(rimW - aa, rimW + aa, -d));

                // enamel body + ruby jewel
                float3 enamel = lerp(_Enamel.rgb * 0.4, _Enamel.rgb, smoothstep(-0.6, 0.6, p.y));
                float gd = length(p - PIN_C) - 0.24;
                float gem = 1.0 - smoothstep(-aa, aa, gd);
                float3 gemCol = lerp(_Gem.rgb, float3(1.0, 0.65, 0.8),
                                     smoothstep(0.24, -0.1, length(p - PIN_C - float2(-0.07, 0.08))));
                float2 hl = p - PIN_C - float2(-0.09, 0.1);
                gemCol += exp(-dot(hl, hl) * 300.0) * 1.5;
                float3 inner = lerp(enamel, gemCol, gem);
                inner = lerp(inner, float3(1.0, 0.85, 0.4), (1.0 - smoothstep(0.0, 0.025, abs(gd))) * 0.9);

                float3 col = lerp(inner, metal, rimMask);

                // shine sweep + jewel twinkle
                float s = frac(t / 1.8);
                float sweepPos = lerp(-1.6, 1.6, saturate(s / 0.4));
                col += float3(1.0, 0.95, 0.85) * exp(-pow(((p.x - p.y) * 0.7071 - sweepPos) * 6.0, 2.0)) * step(s, 0.4) * 0.9;
                float tw = pow(max(0.0, sin(t * 2.7)), 8.0);
                col += star4(p - PIN_C - float2(0.12, 0.13), 80.0, 10.0) * tw * 1.5;

                rgb = lerp(rgb, col, body);
                float edgeFade = 1.0 - smoothstep(0.88, 1.0, max(abs(p.x), abs(p.y)));
                return float4(rgb * edgeFade, body * edgeFade);
            }

            v2f vert(appdata_t v)
            {
                v2f o;
                o.localPos = v.vertex;
                o.vertex = TransformObjectToHClip(v.vertex.xyz);
                o.uv = v.texcoord;
                o.color = v.color * _Color;
                return o;
            }

            half4 frag(v2f IN) : SV_Target
            {
                float2 p = IN.uv * 2.0 - 1.0;
                float t = _MapMarkerTime;
                float4 c = _Mode < 0.5 ? Spotlight(p, t, _MapMarkerEnergy, _MapMarkerBurst) : Pin(p, t);

                // Image colour / CanvasGroup alpha fade the whole effect (premultiplied).
                c.rgb *= IN.color.rgb * IN.color.a;
                c.a *= IN.color.a;

                #ifdef UNITY_UI_CLIP_RECT
                float2 inside = step(_ClipRect.xy, IN.localPos.xy) * step(IN.localPos.xy, _ClipRect.zw);
                c *= inside.x * inside.y;
                #endif

                return c;
            }
            ENDHLSL
        }
    }
}
