using DG.Tweening;
using UnityEngine;

/// <summary>
/// The look of a charged tile (see StormSystem / Symbol.SetCharge), in the style of an energetic
/// casino slot: a thin neon frame hugging the cell with plasma streaming around it, a bright
/// "chaser" light running laps along the frame like marquee lights, little four-point stars
/// twinkling at the corners, a faint inner aura, and now and then a tiny electric arc jumping
/// along one edge. Kept deliberately subtle - everything sits on the cell's border, so the
/// symbol art in the middle stays clean.
///
/// SUPERCHARGED (Capacitor, level 2) is the same frame turned up: gold-and-blue, two chasers
/// running opposite each other, faster plasma, brighter aura, more frequent sparks.
///
/// Built in code (KifloVFXKit sprites + the Kiflo/FX Energy line material), parented to the Symbol
/// so it falls and squashes with it, and re-sorted around the art every frame so it stays
/// correct when SymbolHighlight lifts a special's art. Symbol creates it lazily and only calls
/// SetLevel afterwards.
/// </summary>
public class StaticChargeOverlay : MonoBehaviour
{
    private const int PathSamples = 72;
    private const int CometPoints = 12;

    private static readonly Color StormBlue = PowerupFamilyStyle.ColorOf(PowerupFamily.Storm);
    private static readonly Color IceWhite = new Color(0.82f, 0.95f, 1f, 1f);
    private static readonly Color SuperGold = new Color(1f, 0.84f, 0.38f, 1f);

    // Tunables (in fractions of half a cell unless noted).
    private const float FrameInset = 0.94f;     // frame half-size vs half a cell
    private const float CornerRadius = 0.3f;
    private const float GlowWidth = 0.17f;
    private const float CoreWidth = 0.035f;
    private const float CometWidth = 0.09f;
    private const float CometLength = 0.2f;     // fraction of the perimeter
    private const float LapSeconds = 1.6f;      // chaser lap time (normal charge)

    private SpriteRenderer art;
    private Transform frameRoot;
    private SpriteRenderer aura;
    private LineRenderer frameGlow, frameCore, crackle;
    private readonly LineRenderer[] comets = new LineRenderer[2];
    private readonly SpriteRenderer[] cometHeads = new SpriteRenderer[2];
    private readonly SpriteRenderer[] stars = new SpriteRenderer[4];

    private readonly Vector3[] path = new Vector3[PathSamples];
    private readonly Vector3[] cometBuf = new Vector3[CometPoints];
    private readonly Vector3[] crackleBuf = new Vector3[6];
    private float half = 0.47f;
    private int level;
    private float phase;
    private float seed;
    private float nextCrackle;
    private float crackleUntil;

    // ---------------------------------------------------------------- building

    /// <summary>Builds the overlay under `symbol`, sorted around `art` (the symbol's sprite).</summary>
    public static StaticChargeOverlay Create(Transform symbol, SpriteRenderer art)
    {
        var go = new GameObject("StaticCharge") { layer = symbol.gameObject.layer };
        go.transform.SetParent(symbol, false);
        var o = go.AddComponent<StaticChargeOverlay>();
        o.art = art;
        o.seed = Random.value * 10f;

        // Half a board cell, in the symbol's local units (use the parent's scale - the symbol itself
        // may be mid pop-in when it gets charged).
        float parentScale = symbol.parent != null ? Mathf.Abs(symbol.parent.lossyScale.x) : 1f;
        if (parentScale < 0.0001f) parentScale = 1f;
        o.half = KifloVFXKit.CellSize() / parentScale * 0.5f;
        o.Build();
        go.SetActive(false);
        return o;
    }

    private void Build()
    {
        string layer = art != null ? art.sortingLayerName : "Default";
        float h = half * FrameInset;

        aura = KifloVFXKit.MakeSprite(transform, "Aura", KifloVFXKit.SoftRect, StormBlue, Vector3.zero,
            Vector2.one * h * 2.25f, layer, 0, true);

        frameRoot = new GameObject("Frame").transform;
        frameRoot.SetParent(transform, false);

        BuildPath(h, h * CornerRadius * 2f);

        // Plasma streaming around the frame (Energy "Flow" runs along the line's length).
        frameGlow = MakeLoop("Plasma", StormBlue, h * GlowWidth, layer,
            KifloVFXKit.EnergyLine(EnergyMode.Flow, 2.2f, new Vector2(6f, 1.5f), 2.2f, 0.15f, 1.6f));
        frameCore = MakeLoop("Core", IceWhite, h * CoreWidth, layer, null);

        for (int i = 0; i < comets.Length; i++)
        {
            comets[i] = KifloVFXKit.MakeLine(frameRoot, "Chaser" + i, Color.white, h * CometWidth, layer, 0);
            comets[i].useWorldSpace = false;
            comets[i].positionCount = CometPoints;
            comets[i].widthCurve = new AnimationCurve(new Keyframe(0f, 0.15f), new Keyframe(1f, 1f)); // thin tail, fat head
            comets[i].widthMultiplier = h * CometWidth;
            cometHeads[i] = KifloVFXKit.MakeSprite(frameRoot, "ChaserHead" + i, KifloVFXKit.Bulb, Color.white,
                Vector3.zero, Vector2.one * h * 0.32f, layer, 0, true);
        }

        var starSprite = KifloVFXKit.Star(4, 0.1f, 12f);
        float c = h * (1f - CornerRadius * 0.45f);
        var corners = new[] { new Vector3(-c, c), new Vector3(c, c), new Vector3(c, -c), new Vector3(-c, -c) };
        for (int i = 0; i < stars.Length; i++)
            stars[i] = KifloVFXKit.MakeSprite(frameRoot, "Twinkle" + i, starSprite, IceWhite, corners[i],
                Vector2.zero, layer, 0, true);

        crackle = KifloVFXKit.MakeLine(frameRoot, "Crackle", IceWhite, h * 0.045f, layer, 0);
        crackle.useWorldSpace = false;
        crackle.positionCount = crackleBuf.Length;
        crackle.enabled = false;
    }

    private LineRenderer MakeLoop(string name, Color color, float width, string layer, Material material)
    {
        var lr = KifloVFXKit.MakeLine(frameRoot, name, color, width, layer, 0, material);
        lr.useWorldSpace = false;
        lr.loop = true;
        lr.numCapVertices = 0;
        lr.positionCount = PathSamples;
        lr.SetPositions(path);
        return lr;
    }

    /// <summary>Evenly spaced points (by arc length) around a rounded square of half-size `h`.</summary>
    private void BuildPath(float h, float radius)
    {
        radius = Mathf.Clamp(radius, 0.001f, h);
        float inner = h - radius;
        const int arcSteps = 10;
        var dense = new System.Collections.Generic.List<Vector3>();
        // Corners counter-clockwise starting at top-right; straight edges are implied between them.
        var centers = new[] { new Vector2(inner, inner), new Vector2(-inner, inner), new Vector2(-inner, -inner), new Vector2(inner, -inner) };
        for (int c = 0; c < 4; c++)
            for (int s = 0; s <= arcSteps; s++)
            {
                float a = (c * 90f + s * 90f / arcSteps) * Mathf.Deg2Rad;
                dense.Add(new Vector3(centers[c].x + Mathf.Cos(a) * radius, centers[c].y + Mathf.Sin(a) * radius, 0f));
            }

        var cum = new float[dense.Count + 1];
        for (int i = 0; i < dense.Count; i++)
            cum[i + 1] = cum[i] + Vector3.Distance(dense[i], dense[(i + 1) % dense.Count]);
        float total = cum[dense.Count];

        int seg = 0;
        for (int k = 0; k < PathSamples; k++)
        {
            float target = total * k / PathSamples;
            while (seg < dense.Count - 1 && cum[seg + 1] < target) seg++;
            float len = cum[seg + 1] - cum[seg];
            float t = len > 0f ? (target - cum[seg]) / len : 0f;
            path[k] = Vector3.Lerp(dense[seg], dense[(seg + 1) % dense.Count], t);
        }
    }

    // ---------------------------------------------------------------- state

    /// <summary>0 = hidden, 1 = charged, 2 = supercharged. Pops in when the level goes up.</summary>
    public void SetLevel(int newLevel)
    {
        bool rising = newLevel > level;
        level = Mathf.Clamp(newLevel, 0, 2);
        gameObject.SetActive(level > 0);
        if (level == 0) return;

        bool super = level >= 2;
        comets[1].gameObject.SetActive(super);
        cometHeads[1].gameObject.SetActive(super);
        frameGlow.sharedMaterial = KifloVFXKit.EnergyLine(EnergyMode.Flow, super ? 3.6f : 2.2f,
            new Vector2(6f, 1.5f), 2.2f, 0.15f, super ? 2.2f : 1.6f);

        var tail = super ? SuperGold : StormBlue;
        var head = super ? Color.white : IceWhite;
        var grad = new Gradient();
        grad.SetKeys(
            new[] { new GradientColorKey(tail, 0f), new GradientColorKey(head, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(0.9f, 0.75f), new GradientAlphaKey(1f, 1f) });
        foreach (var c in comets) c.colorGradient = grad;

        if (rising)
        {
            // Flash in: frame snaps from big to its place, aura blooms.
            frameRoot.DOKill();
            frameRoot.localScale = Vector3.one * 1.3f;
            frameRoot.DOScale(1f, 0.4f).SetEase(Ease.OutBack, 2.2f).SetUpdate(true).SetLink(gameObject);
            aura.transform.DOKill();
            float auraSize = half * FrameInset * 2.25f;
            aura.transform.localScale = Vector3.one * auraSize * 1.6f;
            aura.transform.DOScale(auraSize, 0.5f).SetEase(Ease.OutCubic).SetUpdate(true).SetLink(gameObject);
            nextCrackle = Time.unscaledTime + 0.15f;
        }
    }

    // ---------------------------------------------------------------- animation

    private void LateUpdate()
    {
        if (level <= 0) return;
        float t = Time.unscaledTime;
        float dt = Time.unscaledDeltaTime;
        bool super = level >= 2;
        float h = half * FrameInset;
        float artAlpha = art != null ? art.color.a : 1f;

        SortAroundArt();

        float pulse = 0.5f + 0.5f * Mathf.Sin((t * (super ? 3.2f : 1.8f) + seed) * Mathf.PI);

        // Aura: faint inner glow, breathing.
        var auraCol = super ? Color.Lerp(StormBlue, SuperGold, 0.55f) : StormBlue;
        auraCol.a = (super ? 0.32f : 0.16f) * (0.7f + 0.3f * pulse) * artAlpha;
        aura.color = auraCol;

        // Frame: plasma + hot core line.
        var glowCol = super ? Color.Lerp(SuperGold, StormBlue, 0.25f * pulse) : StormBlue;
        glowCol.a = (super ? 0.85f : 0.6f) * (0.75f + 0.25f * pulse) * artAlpha;
        frameGlow.startColor = frameGlow.endColor = glowCol;
        var coreCol = super ? Color.Lerp(SuperGold, Color.white, 0.5f) : IceWhite;
        coreCol.a = (super ? 0.95f : 0.7f) * artAlpha;
        frameCore.startColor = frameCore.endColor = coreCol;

        // Chasers: one lap per LapSeconds (faster when supercharged), two opposite each other.
        phase = Mathf.Repeat(phase + dt / (super ? LapSeconds * 0.6f : LapSeconds), 1f);
        UpdateComet(0, phase, h, artAlpha);
        if (super) UpdateComet(1, phase + 0.5f, h, artAlpha);

        // Corner twinkles: staggered sparkle pops.
        for (int i = 0; i < stars.Length; i++)
        {
            float tw = Mathf.Repeat(t * (super ? 1.3f : 0.8f) + i * 0.25f + seed, 1f);
            float k = tw < 0.35f ? Mathf.Sin(tw / 0.35f * Mathf.PI) : 0f; // short pop, then rest
            stars[i].transform.localScale = Vector3.one * h * (super ? 0.42f : 0.3f) * k;
            stars[i].transform.localRotation = Quaternion.Euler(0f, 0f, t * 90f + i * 45f);
            var sc = super && (i % 2 == 0) ? SuperGold : IceWhite;
            sc.a = k * artAlpha;
            stars[i].color = sc;
        }

        UpdateCrackle(t, h, super, artAlpha);
    }

    private void UpdateComet(int i, float headU, float h, float artAlpha)
    {
        for (int p = 0; p < CometPoints; p++)
        {
            float u = headU - CometLength * (1f - p / (float)(CometPoints - 1));
            cometBuf[p] = SamplePath(u);
        }
        comets[i].SetPositions(cometBuf);
        comets[i].widthMultiplier = h * CometWidth * artAlpha;

        var head = cometHeads[i];
        head.transform.localPosition = cometBuf[CometPoints - 1];
        var hc = level >= 2 ? Color.white : IceWhite;
        hc.a = artAlpha;
        head.color = hc;
    }

    /// <summary>Every so often a tiny jagged arc jumps along a stretch of the frame.</summary>
    private void UpdateCrackle(float t, float h, bool super, float artAlpha)
    {
        if (t >= nextCrackle)
        {
            nextCrackle = t + (super ? Random.Range(0.35f, 0.8f) : Random.Range(0.8f, 1.8f));
            crackleUntil = t + 0.09f;
            float start = Random.value;
            float span = Random.Range(0.06f, 0.11f);
            for (int p = 0; p < crackleBuf.Length; p++)
            {
                var on = SamplePath(start + span * p / (crackleBuf.Length - 1));
                float jit = (p == 0 || p == crackleBuf.Length - 1) ? 0f : Random.Range(-1f, 1f) * h * 0.09f;
                // Push off the frame along the outward direction (it's a square-ish loop around 0,0).
                crackleBuf[p] = on + on.normalized * jit;
            }
            crackle.SetPositions(crackleBuf);
        }

        bool show = t < crackleUntil;
        crackle.enabled = show;
        if (show)
        {
            var cc = super && Random.value < 0.5f ? SuperGold : IceWhite;
            cc.a = Random.Range(0.6f, 1f) * artAlpha;
            crackle.startColor = crackle.endColor = cc;
        }
    }

    private Vector3 SamplePath(float u)
    {
        u = Mathf.Repeat(u, 1f) * PathSamples;
        int a = Mathf.FloorToInt(u) % PathSamples;
        int b = (a + 1) % PathSamples;
        return Vector3.Lerp(path[a], path[b], u - Mathf.Floor(u));
    }

    /// <summary>Aura just under the art; frame, chasers, twinkles and sparks just over it (they only
    /// touch the cell's border, so the art itself stays clear).</summary>
    private void SortAroundArt()
    {
        if (art == null) return;
        int layer = art.sortingLayerID;
        int o = art.sortingOrder;
        Sort(aura, layer, o - 1);
        Sort(frameGlow, layer, o + 1);
        Sort(frameCore, layer, o + 2);
        Sort(comets[0], layer, o + 3);
        Sort(comets[1], layer, o + 3);
        Sort(cometHeads[0], layer, o + 4);
        Sort(cometHeads[1], layer, o + 4);
        foreach (var s in stars) Sort(s, layer, o + 4);
        Sort(crackle, layer, o + 4);
    }

    private static void Sort(Renderer r, int layer, int order)
    {
        if (r.sortingLayerID != layer) r.sortingLayerID = layer;
        if (r.sortingOrder != order) r.sortingOrder = order;
    }
}
