// Animated energy shader for Kiflo's powerup effects (sprites, LineRenderers, TrailRenderers and
// particles). The texture's alpha is the shape; vertex colour tints it; procedural noise animates it,
// and the brightest parts burn towards _CoreColor for a white-hot slot-machine look.
//
// _Mode picks the look:
//   0 Flow    - turbulent plasma streaming along U (bolts, fire trails, magnet ribbon)
//   1 Scan    - bright bands travelling up V with flicker (tractor beam)
//   2 Stripes - diagonal casino stripes scrolling along U (tension reel backdrop)
//   3 Flame   - noise-warped, eroding fire licking upwards (fireball halo, ignite)
//   4 Shimmer - noisy glow with a bright diagonal sweep (rings, auras, win sweeps)
//
// Plain unlit CG - renders in URP's default unlit pass and in the built-in pipeline.
Shader "Kiflo/FX Energy"
{
    Properties
    {
        _MainTex ("Shape (alpha)", 2D) = "white" {}
        [Enum(Flow,0,Scan,1,Stripes,2,Flame,3,Shimmer,4)] _Mode ("Mode", Float) = 0
        _CoreColor ("Hot Core Colour", Color) = (1,1,1,1)
        _Intensity ("Intensity", Range(0, 6)) = 1.8
        _Speed ("Speed", Float) = 2
        _NoiseScale ("Noise Scale (xy)", Vector) = (4, 2, 0, 0)
        _Core ("Core Tightness", Range(0.5, 8)) = 3
        _Erode ("Erode", Range(0, 1)) = 0.3
        [Enum(Additive,1,Alpha,10)] _DstBlend ("Blend", Float) = 1
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" "PreviewType"="Plane" }
        Blend SrcAlpha [_DstBlend]
        ZWrite Off
        Cull Off
        Lighting Off

        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #include "UnityCG.cginc"

            sampler2D _MainTex;
            float4 _MainTex_ST;
            fixed4 _CoreColor;
            half _Intensity, _Speed, _Core, _Erode, _Mode;
            float4 _NoiseScale;

            struct appdata { float4 vertex : POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; };
            struct v2f { float4 pos : SV_POSITION; fixed4 color : COLOR; float2 uv : TEXCOORD0; float seed : TEXCOORD1; };

            float hash21(float2 p)
            {
                p = frac(p * float2(123.34, 456.21));
                p += dot(p, p + 45.32);
                return frac(p.x * p.y);
            }

            float vnoise(float2 p)
            {
                float2 i = floor(p);
                float2 f = frac(p);
                float2 u = f * f * (3.0 - 2.0 * f);
                float a = hash21(i);
                float b = hash21(i + float2(1, 0));
                float c = hash21(i + float2(0, 1));
                float d = hash21(i + float2(1, 1));
                return lerp(lerp(a, b, u.x), lerp(c, d, u.x), u.y);
            }

            float fbm(float2 p)
            {
                float v = 0.0;
                float amp = 0.5;
                for (int k = 0; k < 3; k++)
                {
                    v += vnoise(p) * amp;
                    p = p * 2.03 + 17.1;
                    amp *= 0.5;
                }
                return v / 0.875;
            }

            v2f vert (appdata v)
            {
                v2f o;
                o.pos = UnityObjectToClipPos(v.vertex);
                o.color = v.color;
                o.uv = TRANSFORM_TEX(v.uv, _MainTex);
                // Per-object offset so two effects on screen don't animate in lockstep.
                float3 wp = mul(unity_ObjectToWorld, float4(0, 0, 0, 1)).xyz;
                o.seed = frac(dot(wp.xy, float2(0.137, 0.271))) * 37.0;
                return o;
            }

            fixed4 frag (v2f i) : SV_Target
            {
                float2 uv = i.uv;
                float t = _Time.y * _Speed + i.seed;
                float2 sc = _NoiseScale.xy;
                float shape;
                float hot;

                if (_Mode < 0.5)            // Flow
                {
                    shape = tex2D(_MainTex, uv).a;
                    float n = fbm(float2(uv.x * sc.x - t, uv.y * sc.y + t * 0.3));
                    float body = smoothstep(_Erode, 1.0, n * 1.1 + shape * 0.3);
                    shape *= 0.35 + 0.65 * body;              // clumpy plasma, never fully broken
                    hot = pow(saturate(shape * (0.45 + n)), _Core);
                }
                else if (_Mode < 1.5)       // Scan
                {
                    shape = tex2D(_MainTex, uv).a;
                    float bands = 0.5 + 0.5 * sin((uv.y * sc.y - t) * 6.2832);
                    bands = pow(bands, 3.0);
                    float n = fbm(float2(uv.x * sc.x, uv.y * 3.0 - t * 1.7));
                    shape *= 0.45 + 0.55 * bands + 0.3 * (n - 0.5);
                    hot = pow(saturate(shape), _Core) + bands * 0.35 * shape;
                }
                else if (_Mode < 2.5)       // Stripes
                {
                    shape = tex2D(_MainTex, uv).a;
                    float s = frac(uv.x * sc.x + uv.y * sc.y - t);
                    float stripe = smoothstep(0.0, 0.08, s) * (1.0 - smoothstep(0.42, 0.5, s));
                    float n = vnoise(uv * 6.0 + t);
                    shape *= 0.55 + 0.45 * stripe;
                    hot = stripe * 0.6 * pow(shape, _Core) + n * 0.12 * shape;
                }
                else if (_Mode < 3.5)       // Flame
                {
                    float2 warp = float2(fbm(uv * sc - float2(0, t)), fbm(uv * sc + float2(5.2, -t * 1.3))) - 0.5;
                    float2 uv2 = uv + warp * float2(0.18, 0.28);
                    shape = tex2D(_MainTex, uv2).a;
                    float n = fbm(uv * sc * 1.7 - float2(0, t * 1.4));
                    float lick = smoothstep(_Erode, 1.0, n * (0.6 + 0.6 * (1.0 - uv.y)) + shape * 0.6);
                    shape *= lick;
                    hot = pow(saturate(shape * 1.2), _Core);
                }
                else                        // Shimmer
                {
                    shape = tex2D(_MainTex, uv).a;
                    float n = fbm(uv * sc + t * 0.5);
                    float s = frac((uv.x + uv.y) * 0.5 - t * 0.25);
                    float d = (s - 0.5) * 10.0;
                    float sweep = exp(-d * d); // (not pow: pow() of a negative base is NaN on GPUs)
                    shape *= 0.65 + 0.35 * n + sweep * 0.5;
                    hot = sweep * shape + pow(saturate(shape), _Core) * 0.5;
                }

                fixed4 c;
                c.rgb = lerp(i.color.rgb, _CoreColor.rgb, saturate(hot)) * _Intensity;
                c.a = saturate(shape) * i.color.a;
                return c;
            }
            ENDCG
        }
    }
}
