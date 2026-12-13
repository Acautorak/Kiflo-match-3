using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared runtime-generated sprites and materials for the powerup visualizers (lightning, meteor,
/// magnet, UFO, tension spin). Everything is built in code on first use, so the visualizers need
/// no art assets: white masks that get tinted per renderer, drawn with the project's
/// "Kiflo/FX Additive" shader for glowy bits and Sprites/Default for solid cartoon shapes.
/// </summary>
public enum EnergyMode { Flow = 0, Scan = 1, Stripes = 2, Flame = 3, Shimmer = 4 }

public static class KifloVFXKit
{
    private static Sprite circle, glow, ring, beam, rock, bulb, streak, softRect, underShade, puff;
    private static readonly Dictionary<int, Sprite> stars = new Dictionary<int, Sprite>();
    private static Texture2D lineTexture;
    private static Material additive, solid, additiveLine;

    // ------------------------------------------------------------------ sprites

    /// <summary>Hard-edged (anti-aliased) disc.</summary>
    public static Sprite Circle => circle != null ? circle : circle = Build(192, (x, y, d, a) => Edge(1f - d, 192));

    /// <summary>Soft radial glow, bright centre fading to nothing.</summary>
    public static Sprite Glow => glow != null ? glow : glow = Build(96, (x, y, d, a) => Mathf.Pow(Mathf.Clamp01(1f - d), 2.2f));

    /// <summary>Soft ring (shockwaves, reticles).</summary>
    public static Sprite Ring => ring != null ? ring : ring = Build(256, (x, y, d, a) =>
    {
        float t = (d - 0.84f) / 0.09f;
        return Mathf.Exp(-t * t);
    });

    /// <summary>Marquee bulb: solid core plus a soft halo.</summary>
    public static Sprite Bulb => bulb != null ? bulb : bulb = Build(64, (x, y, d, a) =>
        Mathf.Max(Edge(0.42f - d, 64), 0.55f * Mathf.Pow(Mathf.Clamp01(1f - d), 2f)));

    /// <summary>Tractor beam: wide at the bottom, narrow at the top, brighter near the top.</summary>
    public static Sprite Beam => beam != null ? beam : beam = Build(128, (x, y, d, a) =>
    {
        float v = (y + 1f) * 0.5f;                    // 0 bottom .. 1 top
        float half = Mathf.Lerp(1f, 0.32f, v);        // half-width at this height
        float side = Mathf.Clamp01((half - Mathf.Abs(x)) * 6f);
        float core = Mathf.Lerp(0.35f, 1f, 1f - Mathf.Abs(x) / Mathf.Max(0.01f, half));
        return side * core * Mathf.Lerp(0.45f, 1f, v) * Mathf.Clamp01(v * 5f); // soft foot, no hard cut
    });

    /// <summary>Lumpy cartoon rock silhouette.</summary>
    public static Sprite Rock => rock != null ? rock : rock = Build(256, (x, y, d, a) =>
    {
        float r = 0.84f + 0.07f * Mathf.Sin(3f * a + 1.1f) + 0.05f * Mathf.Sin(5f * a + 2.3f) + 0.03f * Mathf.Sin(9f * a);
        return Edge(r - d, 256);
    });

    /// <summary>Horizontal speed streak: soft across, tapered at both ends.</summary>
    public static Sprite Streak => streak != null ? streak : streak = Build(64, (x, y, d, a) =>
        Mathf.Pow(Mathf.Clamp01(1f - Mathf.Abs(y)), 2f) * Mathf.Clamp01((1f - Mathf.Abs(x)) * 2.5f));

    /// <summary>Disc that is clear on top and solid on the bottom - tint it dark for an underside
    /// shadow, or flip it (negative y scale) and tint it white for a top highlight.</summary>
    public static Sprite UnderShade => underShade != null ? underShade : underShade = Build(192, (x, y, d, a) =>
        Edge(1f - d, 192) * Mathf.Clamp01((0.15f - y) * 2.2f));

    /// <summary>Cartoon smoke puff: a disc with a soft rim.</summary>
    public static Sprite Puff => puff != null ? puff : puff = Build(128, (x, y, d, a) =>
        Edge(0.9f - d, 128) * Mathf.Lerp(1f, 0.75f, Mathf.Clamp01((d - 0.55f) * 3f)));

    /// <summary>Rectangle with soft edges (stretch it over a row/column).</summary>
    public static Sprite SoftRect => softRect != null ? softRect : softRect = Build(64, (x, y, d, a) =>
        Mathf.Clamp01((1f - Mathf.Abs(x)) * 3f) * Mathf.Clamp01((1f - Mathf.Abs(y)) * 3f));

    /// <summary>Spiky starburst with `points` points. `inner` is the valley radius (0..1);
    /// higher `sharpness` makes thinner spikes.</summary>
    public static Sprite Star(int points, float inner = 0.45f, float sharpness = 6f)
    {
        int key = points * 100000 + Mathf.RoundToInt(inner * 100f) * 100 + Mathf.RoundToInt(sharpness);
        if (stars.TryGetValue(key, out var s) && s != null) return s;
        s = Build(256, (x, y, d, a) =>
        {
            float spike = Mathf.Pow(Mathf.Abs(Mathf.Cos(a * points * 0.5f)), sharpness);
            float r = Mathf.Lerp(inner, 0.98f, spike);
            return Edge(r - d, 256);
        });
        stars[key] = s;
        return s;
    }

    /// <summary>Line texture: bright along the middle, soft to the edges (for LineRenderer/TrailRenderer).</summary>
    public static Texture2D LineTexture
    {
        get
        {
            if (lineTexture != null) return lineTexture;
            const int h = 32;
            lineTexture = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "KifloVFX Line" };
            var px = new Color[4 * h];
            for (int y = 0; y < h; y++)
            {
                float v = Mathf.Abs((y + 0.5f) / h * 2f - 1f);
                float al = Mathf.Pow(Mathf.Clamp01(1f - v), 1.6f);
                for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, al);
            }
            lineTexture.SetPixels(px);
            lineTexture.Apply();
            return lineTexture;
        }
    }

    // ------------------------------------------------------------------ painted art (Resources/KifloFX/Powerups)

    private const string ArtFolder = "KifloFX/Powerups/";
    private static readonly Dictionary<string, Sprite> artCache = new Dictionary<string, Sprite>();
    private static readonly Dictionary<string, Sprite[]> sheetCache = new Dictionary<string, Sprite[]>();

    private static Texture2D LoadArt(string name)
    {
        var tex = Resources.Load<Texture2D>(ArtFolder + name);
        if (tex != null) tex.wrapMode = TextureWrapMode.Clamp;
        return tex;
    }

    /// <summary>A painted sprite from Resources/KifloFX/Powerups, 1 world unit wide; null if it's missing
    /// (callers fall back to the code-drawn shapes).</summary>
    public static Sprite Art(string name)
    {
        if (artCache.TryGetValue(name, out var s) && s != null) return s;
        var tex = LoadArt(name);
        if (tex == null) return null;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), tex.width, 0, SpriteMeshType.FullRect);
        s.name = name;
        artCache[name] = s;
        return s;
    }

    /// <summary>9-sliced painted sprite (border in texture pixels); `pixelsPerUnit` sets how thick the border looks.</summary>
    public static Sprite Sliced(string name, float border, float pixelsPerUnit)
    {
        string key = name + "#9";
        if (artCache.TryGetValue(key, out var s) && s != null) return s;
        var tex = LoadArt(name);
        if (tex == null) return null;
        s = Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), pixelsPerUnit, 0,
            SpriteMeshType.FullRect, new Vector4(border, border, border, border));
        artCache[key] = s;
        return s;
    }

    /// <summary>Frames of a painted sheet in reading order (left-to-right, top-to-bottom), each 1 unit wide.</summary>
    public static Sprite[] Sheet(string name, int cols, int rows)
    {
        if (sheetCache.TryGetValue(name, out var frames) && frames != null && frames.Length > 0 && frames[0] != null) return frames;
        var tex = LoadArt(name);
        if (tex == null) return null;
        int fw = tex.width / cols, fh = tex.height / rows;
        frames = new Sprite[cols * rows];
        for (int r = 0; r < rows; r++)
            for (int c = 0; c < cols; c++)
                frames[r * cols + c] = Sprite.Create(tex, new Rect(c * fw, (rows - 1 - r) * fh, fw, fh), new Vector2(0.5f, 0.5f), fw, 0, SpriteMeshType.FullRect);
        sheetCache[name] = frames;
        return frames;
    }

    /// <summary>The sparkle used by every particle system: the painted spark, or a drawn star.</summary>
    public static Sprite Spark => Art("spark") ?? Star(4, 0.12f, 10f);

    /// <summary>Plays `frames` on `sr` over `duration`, then calls `done`. Run it with StartCoroutine.</summary>
    public static IEnumerator Flipbook(SpriteRenderer sr, Sprite[] frames, float duration, bool unscaled, System.Action done = null)
    {
        if (sr == null || frames == null || frames.Length == 0) { done?.Invoke(); yield break; }
        float t = 0f;
        while (t < duration && sr != null)
        {
            sr.sprite = frames[Mathf.Min(frames.Length - 1, Mathf.FloorToInt(t / duration * frames.Length))];
            yield return null;
            t += unscaled ? Time.unscaledDeltaTime : Time.deltaTime;
        }
        done?.Invoke();
    }

    /// <summary>Adds flipbook animation to a particle system using a painted sheet. With `randomFrame`
    /// each particle keeps one random frame (variants); otherwise frames play over its lifetime.</summary>
    public static void UseSheet(ParticleSystem ps, string sheetName, int cols, int rows, bool glowy, bool randomFrame)
    {
        var tex = LoadArt(sheetName);
        if (ps == null || tex == null) return;
        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = ParticleMaterialFor(tex, glowy);
        var tsa = ps.textureSheetAnimation;
        tsa.enabled = true;
        tsa.mode = ParticleSystemAnimationMode.Grid;
        tsa.numTilesX = cols;
        tsa.numTilesY = rows;
        tsa.animation = ParticleSystemAnimationType.WholeSheet;
        if (randomFrame)
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(0f);
            tsa.startFrame = new ParticleSystem.MinMaxCurve(0f, 0.999f); // normalized over the sheet
        }
        else
        {
            tsa.frameOverTime = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0f, 1f, 1f));
            tsa.startFrame = 0f;
        }
    }

    public static Material ParticleMaterialFor(Texture tex, bool glowy)
    {
        string key = tex.GetInstanceID() + (glowy ? "+" : "-");
        if (particleCache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(glowy ? Additive : Solid) { name = "KifloVFX Particles", mainTexture = tex };
        particleCache[key] = m;
        return m;
    }

    // ------------------------------------------------------------------ materials

    /// <summary>Glowy additive material (shared - don't modify it).</summary>
    public static Material Additive
    {
        get
        {
            if (additive != null) return additive;
            var sh = Shader.Find("Kiflo/FX Additive");
            if (sh == null) sh = Shader.Find("Sprites/Default");
            additive = new Material(sh) { name = "KifloVFX Additive" };
            if (additive.HasProperty("_Intensity")) additive.SetFloat("_Intensity", 1.5f);
            return additive;
        }
    }

    /// <summary>Additive material with the soft line texture, for Line/Trail renderers.</summary>
    public static Material AdditiveLine
    {
        get
        {
            if (additiveLine != null) return additiveLine;
            additiveLine = new Material(Additive) { name = "KifloVFX Additive Line", mainTexture = LineTexture };
            return additiveLine;
        }
    }

    // ------------------------------------------------------------------ energy shader

    private static Material energyBase;
    private static readonly Dictionary<string, Material> energyCache = new Dictionary<string, Material>();
    private static readonly Dictionary<string, Material> particleCache = new Dictionary<string, Material>();

    /// <summary>The "Kiflo/FX Energy" template (Resources/KifloFX/FXEnergy.mat keeps the shader in builds).</summary>
    private static Material EnergyBase
    {
        get
        {
            if (energyBase != null) return energyBase;
            energyBase = Resources.Load<Material>("KifloFX/FXEnergy");
            if (energyBase == null)
            {
                var sh = Shader.Find("Kiflo/FX Energy");
                energyBase = sh != null ? new Material(sh) : null;
            }
            return energyBase;
        }
    }

    /// <summary>
    /// Shared animated material (see KifloFXEnergy.shader). Materials are cached per parameter set,
    /// so call this freely - never modify the returned material. `texture` is only needed for
    /// LineRenderer/TrailRenderer/particles (SpriteRenderers supply their sprite's texture).
    /// Falls back to the plain additive material if the shader is missing.
    /// </summary>
    public static Material Energy(EnergyMode mode, float speed, Vector2 noiseScale, float core = 3f, float erode = 0.3f,
        float intensity = 1.8f, Color? coreColor = null, Texture texture = null, bool alphaBlend = false)
    {
        Color cc = coreColor ?? Color.white;
        string key = $"{(int)mode}|{speed:F2}|{noiseScale.x:F2},{noiseScale.y:F2}|{core:F2}|{erode:F2}|{intensity:F2}|{cc}|{(texture != null ? texture.GetInstanceID() : 0)}|{alphaBlend}";
        if (energyCache.TryGetValue(key, out var m) && m != null) return m;
        var b = EnergyBase;
        if (b == null) return texture != null ? AdditiveLine : Additive;
        m = new Material(b) { name = "KifloVFX Energy " + mode };
        m.SetFloat("_Mode", (int)mode);
        m.SetFloat("_Speed", speed);
        m.SetVector("_NoiseScale", new Vector4(noiseScale.x, noiseScale.y, 0f, 0f));
        m.SetFloat("_Core", core);
        m.SetFloat("_Erode", erode);
        m.SetFloat("_Intensity", intensity);
        m.SetColor("_CoreColor", cc);
        m.SetFloat("_DstBlend", alphaBlend ? 10f : 1f);
        if (texture != null) m.mainTexture = texture;
        energyCache[key] = m;
        return m;
    }

    /// <summary>Energy material with the soft line texture, for Line/Trail renderers.</summary>
    public static Material EnergyLine(EnergyMode mode, float speed, Vector2 noiseScale, float core = 3f, float erode = 0.3f, float intensity = 1.8f, Color? coreColor = null) =>
        Energy(mode, speed, noiseScale, core, erode, intensity, coreColor, LineTexture);

    // ------------------------------------------------------------------ particles

    private static Transform particleRoot;

    /// <summary>
    /// World-space particle system with a sprite texture, everything hand-emitted or driven by the
    /// caller's emission settings. Fades out and shrinks over its lifetime by default.
    /// </summary>
    public static ParticleSystem MakeParticles(Transform parent, string name, Sprite sprite, bool glowy, string layer, int order,
        float gravity = 0f, bool unscaled = false, Material material = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = unscaled;
        main.maxParticles = 400;
        main.gravityModifier = gravity;
        main.startSpeed = 0f;
        main.startLifetime = 0.5f;
        main.startSize = 0.2f;
        main.scalingMode = ParticleSystemScalingMode.Shape; // parents' (squash/stretch) scale never distorts particles

        var emission = ps.emission;
        emission.rateOverTime = 0f;
        emission.rateOverDistance = 0f;
        var shape = ps.shape;
        shape.enabled = false;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                  new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.6f), new Keyframe(0.2f, 1f), new Keyframe(1f, 0f)));

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = material != null ? material : ParticleMaterial(sprite, glowy);
        r.sortingLayerName = layer;
        r.sortingOrder = order;
        ps.Play();
        return ps;
    }

    /// <summary>Material showing `sprite`'s texture on particles (cached).</summary>
    public static Material ParticleMaterial(Sprite sprite, bool glowy)
    {
        var tex = sprite != null ? sprite.texture : Texture2D.whiteTexture;
        string key = tex.GetInstanceID() + (glowy ? "+" : "-");
        if (particleCache.TryGetValue(key, out var m) && m != null) return m;
        m = new Material(glowy ? Additive : Solid) { name = "KifloVFX Particles", mainTexture = tex };
        particleCache[key] = m;
        return m;
    }

    /// <summary>Emit `count` particles flying out from `pos` in random directions (+ `bias`).</summary>
    public static void Burst(ParticleSystem ps, Vector3 pos, int count, Color color, Vector2 speed, Vector2 size, Vector2 life,
        Vector2 bias = default, float spin = 300f)
    {
        if (ps == null) return;
        for (int i = 0; i < count; i++)
        {
            float a = Random.Range(0f, Mathf.PI * 2f);
            Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) + bias;
            ps.Emit(new ParticleSystem.EmitParams
            {
                position = pos,
                velocity = (Vector3)(dir * Random.Range(speed.x, speed.y)),
                startColor = color,
                startSize = Random.Range(size.x, size.y),
                startLifetime = Random.Range(life.x, life.y),
                rotation = Random.Range(0f, 360f),
                angularVelocity = Random.Range(-spin, spin)
            }, 1);
        }
    }

    /// <summary>Emit one particle with an exact velocity.</summary>
    public static void EmitOne(ParticleSystem ps, Vector3 pos, Vector3 velocity, Color color, float size, float life, float spin = 200f)
    {
        if (ps == null) return;
        ps.Emit(new ParticleSystem.EmitParams
        {
            position = pos, velocity = velocity, startColor = color, startSize = size, startLifetime = life,
            rotation = Random.Range(0f, 360f), angularVelocity = Random.Range(-spin, spin)
        }, 1);
    }

    /// <summary>Detach a particle system from an effect that's about to be destroyed, stop it emitting,
    /// and destroy it once its last particles have died - so trails and embers finish naturally.</summary>
    public static void Release(ParticleSystem ps, float maxLifetime = 1.5f)
    {
        if (ps == null) return;
        if (particleRoot == null) particleRoot = new GameObject("KifloVFX Released Particles").transform;
        ps.transform.SetParent(particleRoot, true);
        ps.Stop(true, ParticleSystemStopBehavior.StopEmitting);
        Object.Destroy(ps.gameObject, maxLifetime);
    }

    /// <summary>Plain alpha-blended sprite material for solid cartoon shapes.</summary>
    public static Material Solid => solid != null ? solid : solid = new Material(Shader.Find("Sprites/Default")) { name = "KifloVFX Solid" };

    // ------------------------------------------------------------------ renderers

    public static SpriteRenderer MakeSprite(Transform parent, string name, Sprite sprite, Color color,
        Vector3 localPos, Vector2 scale, string layer, int order, bool glowy, Material material = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = new Vector3(scale.x, scale.y, 1f);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.color = color;
        sr.sharedMaterial = material != null ? material : (glowy ? Additive : Solid);
        sr.sortingLayerName = layer;
        sr.sortingOrder = order;
        return sr;
    }

    /// <summary>A solid shape with a darker copy behind it as a cartoon outline. Returns the fill;
    /// the outline is its child, so scaling/rotating the fill carries the outline along.</summary>
    public static SpriteRenderer MakeOutlined(Transform parent, string name, Sprite sprite, Color fill, Color outline,
        float outlineScale, Vector3 localPos, Vector2 scale, string layer, int order)
    {
        var sr = MakeSprite(parent, name, sprite, fill, localPos, scale, layer, order, false);
        MakeSprite(sr.transform, "Outline", sprite, outline, Vector3.zero, Vector2.one * outlineScale, layer, order - 1, false);
        return sr;
    }

    public static LineRenderer MakeLine(Transform parent, string name, Color color, float width, string layer, int order, Material material = null)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var lr = go.AddComponent<LineRenderer>();
        lr.sharedMaterial = material != null ? material : AdditiveLine;
        lr.textureMode = LineTextureMode.Stretch;
        lr.useWorldSpace = true;
        lr.numCapVertices = 4;
        lr.numCornerVertices = 2;
        lr.startColor = lr.endColor = color;
        lr.startWidth = lr.endWidth = width;
        lr.sortingLayerName = layer;
        lr.sortingOrder = order;
        lr.alignment = LineAlignment.View;
        return lr;
    }

    /// <summary>World size of one board cell (falls back to 1).</summary>
    public static float CellSize()
    {
        var board = Object.FindAnyObjectByType<Board>();
        if (board == null) return 1f;
        float s = Vector3.Distance(board.GridToWorldPosition(0, 0), board.GridToWorldPosition(1, 0));
        return s > 0.01f ? s : 1f;
    }

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }

    /// <summary>Scale that makes `sprite`'s largest side exactly 1 world unit (for custom art slots).</summary>
    public static float UnitScale(Sprite sprite)
    {
        if (sprite == null) return 1f;
        var size = sprite.bounds.size;
        float m = Mathf.Max(size.x, size.y);
        return m > 0.0001f ? 1f / m : 1f;
    }

    // ------------------------------------------------------------------ texture builder

    private delegate float AlphaFn(float x, float y, float dist, float angle);

    private static float Edge(float signedDistance, int size) => Mathf.Clamp01(signedDistance * size * 0.5f + 0.5f);

    private static Sprite Build(int size, AlphaFn fn)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "KifloVFX" };
        var px = new Color[size * size];
        for (int j = 0; j < size; j++)
            for (int i = 0; i < size; i++)
            {
                float x = (i + 0.5f) / size * 2f - 1f;
                float y = (j + 0.5f) / size * 2f - 1f;
                float d = Mathf.Sqrt(x * x + y * y);
                float a = Mathf.Atan2(y, x);
                px[j * size + i] = new Color(1f, 1f, 1f, Mathf.Clamp01(fn(x, y, d, a)));
            }
        tex.SetPixels(px);
        tex.Apply();
        // FullRect: the default Tight mesh traces the alpha and cuts soft glows into hard polygons.
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size, 0, SpriteMeshType.FullRect);
    }
}
