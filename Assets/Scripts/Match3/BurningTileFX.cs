using DG.Tweening;
using UnityEngine;

/// <summary>
/// Everything a burning tile shows AROUND its art (the art itself chars, cracks and gets a flame
/// edge in the OutlineGlow shader - see _BurnAmount there):
///  - two flame tongues rising from behind the tile (Kiflo/FX Energy flame mode), taller and
///    wilder with every move it burns,
///  - a flickering orange glow behind it,
///  - embers drifting up off it,
///  - moves-left pips under the tile (one lit ember per move until it burns out), so the player
///    can plan around it.
/// Plus PlayBurnOutFlare, the burst when a tile finally burns out.
///
/// Built in code and parented to the Symbol (falls with it). Symbol creates it lazily on the
/// first ignite and calls Show/Hide/SetMovesLeft from SetBurning/TickBurning.
/// </summary>
public class BurningTileFX : MonoBehaviour
{
    private const int MaxPips = 5;

    private static readonly Color FireOrange = new Color(1f, 0.45f, 0.1f, 1f);
    private static readonly Color FireHot = new Color(1f, 0.85f, 0.35f, 1f);
    private static readonly Color EmberDim = new Color(0.35f, 0.1f, 0.06f, 0.85f);

    private static ParticleSystem embers;

    private SpriteRenderer art;
    private SpriteRenderer glow;
    private readonly SpriteRenderer[] flames = new SpriteRenderer[2];
    private readonly SpriteRenderer[] pips = new SpriteRenderer[MaxPips];
    private float cell = 1f;
    private float seed;
    private int movesLeft, totalMoves;
    private float stage;          // 0 just lit .. 1 about to burn out
    private float nextEmber;

    private static Material FlameMaterial =>
        KifloVFXKit.Energy(EnergyMode.Flame, 3.2f, new Vector2(3f, 3f), 2.4f, 0.08f, 2.4f, new Color(1f, 0.95f, 0.6f));

    // ---------------------------------------------------------------- building

    public static BurningTileFX Create(Transform symbol, SpriteRenderer art)
    {
        var go = new GameObject("BurningFX") { layer = symbol.gameObject.layer };
        go.transform.SetParent(symbol, false);
        var fx = go.AddComponent<BurningTileFX>();
        fx.art = art;
        fx.seed = Random.value * 10f;

        float parentScale = symbol.parent != null ? Mathf.Abs(symbol.parent.lossyScale.x) : 1f;
        if (parentScale < 0.0001f) parentScale = 1f;
        fx.cell = KifloVFXKit.CellSize() / parentScale; // one board cell in the symbol's local units
        fx.Build();
        go.SetActive(false);
        return fx;
    }

    private void Build()
    {
        string layer = art != null ? art.sortingLayerName : "Default";
        glow = KifloVFXKit.MakeSprite(transform, "Glow", KifloVFXKit.Glow, FireOrange, Vector3.zero,
            Vector2.one * cell * 1.5f, layer, 0, true);
        for (int i = 0; i < flames.Length; i++)
            flames[i] = KifloVFXKit.MakeSprite(transform, "Flame" + i, KifloVFXKit.Glow, FireOrange,
                new Vector3((i == 0 ? -0.12f : 0.14f) * cell, 0.2f * cell, 0f), Vector2.zero, layer, 0, true, FlameMaterial);
        for (int i = 0; i < pips.Length; i++)
            pips[i] = KifloVFXKit.MakeSprite(transform, "Pip" + i, KifloVFXKit.Bulb, EmberDim, Vector3.zero,
                Vector2.one * cell * 0.13f, layer, 0, true);
    }

    private static ParticleSystem Embers(string layer, int order)
    {
        if (embers != null) return embers;
        var root = new GameObject("BurningEmbers").transform;
        embers = KifloVFXKit.MakeParticles(root, "Embers", KifloVFXKit.Bulb, true, layer, order, gravity: -0.15f);
        embers.Play();
        return embers;
    }

    // ---------------------------------------------------------------- state

    /// <summary>Tile just caught fire: show everything with a flare-up.</summary>
    public void Show(int moves)
    {
        gameObject.SetActive(true);
        totalMoves = Mathf.Max(1, moves);
        SetMovesLeft(moves);

        transform.DOKill();
        transform.localScale = Vector3.one * 1.35f;
        transform.DOScale(1f, 0.35f).SetEase(Ease.OutBack, 2f).SetLink(gameObject);
    }

    public void Hide() => gameObject.SetActive(false);

    /// <summary>Called each move the tile keeps burning: pips go out one by one, flames grow.</summary>
    public void SetMovesLeft(int moves)
    {
        movesLeft = Mathf.Max(0, moves);
        stage = totalMoves > 0 ? 1f - movesLeft / (float)totalMoves : 1f;

        int shown = Mathf.Min(totalMoves, MaxPips);
        float spacing = cell * 0.16f;
        float x0 = -(shown - 1) * spacing * 0.5f;
        for (int i = 0; i < pips.Length; i++)
        {
            bool on = i < shown;
            pips[i].gameObject.SetActive(on);
            if (on) pips[i].transform.localPosition = new Vector3(x0 + i * spacing, -0.43f * cell, 0f);
        }

        // A little kick each time the fire advances.
        foreach (var f in flames)
        {
            f.transform.DOKill();
            f.transform.DOPunchScale(Vector3.one * cell * 0.25f, 0.3f, 6, 0.6f).SetLink(f.gameObject);
        }
    }

    // ---------------------------------------------------------------- animation

    private void LateUpdate()
    {
        float t = Time.time;
        float artAlpha = art != null ? art.color.a : 1f;
        SortAroundArt();

        // Flames: taller and wider as it burns, each swaying on its own rhythm.
        for (int i = 0; i < flames.Length; i++)
        {
            float wob = Mathf.PerlinNoise(t * 2.4f + i * 3.1f, seed);
            float h = cell * Mathf.Lerp(0.95f, 1.6f, stage) * (0.85f + 0.3f * wob);
            float w = cell * Mathf.Lerp(0.55f, 0.8f, stage) * (i == 0 ? 1f : 0.85f);
            if (!DOTween.IsTweening(flames[i].transform))
                flames[i].transform.localScale = new Vector3(w, h, 1f);
            flames[i].transform.localRotation = Quaternion.Euler(0f, 0f, (wob - 0.5f) * 14f + (i == 0 ? 6f : -6f));
            var fc = Color.Lerp(FireOrange, FireHot, 0.3f * wob);
            fc.a = Mathf.Lerp(0.65f, 0.95f, stage) * artAlpha;
            flames[i].color = fc;
        }

        // Glow behind: flickers like a real fire.
        float flick = 0.75f + 0.25f * Mathf.PerlinNoise(t * 9f, seed + 5f);
        var g = FireOrange;
        g.a = Mathf.Lerp(0.35f, 0.7f, stage) * flick * artAlpha;
        glow.color = g;
        glow.transform.localScale = Vector3.one * cell * Mathf.Lerp(1.35f, 1.75f, stage) * (0.95f + 0.1f * flick);

        // Pips: lit ones flicker hot, spent ones are dull embers.
        int shown = Mathf.Min(totalMoves, MaxPips);
        for (int i = 0; i < shown; i++)
        {
            bool lit = i < movesLeft;
            var pc = lit ? Color.Lerp(FireOrange, FireHot, Mathf.PerlinNoise(t * 7f + i, seed)) : EmberDim;
            pc.a *= artAlpha;
            pips[i].color = pc;
            pips[i].transform.localScale = Vector3.one * cell * (lit ? 0.14f : 0.1f);
        }

        // Embers: a few drifting up, more the longer it has burned.
        if (Time.time >= nextEmber && art != null)
        {
            nextEmber = Time.time + Mathf.Lerp(0.35f, 0.12f, stage) * Random.Range(0.7f, 1.3f);
            var ps = Embers(art.sortingLayerName, art.sortingOrder + 3);
            float worldCell = cell * Mathf.Abs(transform.lossyScale.x);
            var pos = transform.position + new Vector3(Random.Range(-0.35f, 0.35f) * worldCell, Random.Range(-0.1f, 0.3f) * worldCell, 0f);
            var vel = new Vector3(Random.Range(-0.25f, 0.25f), Random.Range(0.6f, 1.2f), 0f) * worldCell;
            KifloVFXKit.EmitOne(ps, pos, vel, Random.value < 0.5f ? FireHot : FireOrange,
                worldCell * Random.Range(0.05f, 0.1f), Random.Range(0.6f, 1.1f));
        }
    }

    private void SortAroundArt()
    {
        if (art == null) return;
        int layer = art.sortingLayerID;
        int o = art.sortingOrder;
        Sort(glow, layer, o - 2);
        foreach (var f in flames) Sort(f, layer, o - 1);
        foreach (var p in pips) Sort(p, layer, o + 2);
    }

    private static void Sort(Renderer r, int layer, int order)
    {
        if (r.sortingLayerID != layer) r.sortingLayerID = layer;
        if (r.sortingOrder != order) r.sortingOrder = order;
    }

    // ---------------------------------------------------------------- burn-out

    /// <summary>The burst when a tile burns out: a flame column shoots up, a hot flash, a ring of
    /// heat and a spray of embers and ash. Lives on its own (not on the symbol, which is about
    /// to be pooled).</summary>
    public static void PlayBurnOutFlare(Vector3 worldPos, SpriteRenderer art, float scale = 1f)
    {
        string layer = art != null ? art.sortingLayerName : "Symbols";
        int order = art != null ? art.sortingOrder + 3 : 100;
        float s = KifloVFXKit.CellSize() * scale;

        var root = new GameObject("BurnOutFlare").transform;
        root.position = worldPos;

        var column = KifloVFXKit.MakeSprite(root, "Column", KifloVFXKit.Glow, FireOrange, new Vector3(0f, 0.3f * s, 0f),
            Vector2.zero, layer, order, true, FlameMaterial);
        var flash = KifloVFXKit.MakeSprite(root, "Flash", KifloVFXKit.Glow, FireHot, Vector3.zero, Vector2.zero, layer, order + 1, true);
        var ring = KifloVFXKit.MakeSprite(root, "Heat", KifloVFXKit.Ring, FireOrange, Vector3.zero, Vector2.one * s * 0.4f, layer, order, true);

        var seq = DOTween.Sequence().SetLink(root.gameObject);
        seq.Append(column.transform.DOScale(new Vector3(s * 0.9f, s * 2.1f, 1f), 0.16f).SetEase(Ease.OutBack, 2.5f));
        seq.Join(flash.transform.DOScale(s * 1.4f, 0.1f).SetEase(Ease.OutQuad));
        seq.Join(ring.transform.DOScale(s * 1.9f, 0.4f).SetEase(Ease.OutCubic));
        seq.Join(ring.DOFade(0f, 0.4f));
        seq.Insert(0.1f, flash.DOFade(0f, 0.25f));
        seq.Insert(0.2f, column.transform.DOScale(new Vector3(s * 0.4f, s * 2.6f, 1f), 0.35f).SetEase(Ease.InQuad));
        seq.Insert(0.2f, column.DOFade(0f, 0.35f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Object.Destroy(root.gameObject));

        var ps = Embers(layer, order + 1);
        KifloVFXKit.Burst(ps, worldPos, 16, FireOrange, new Vector2(1f, 3f) * s, new Vector2(0.06f, 0.14f) * s, new Vector2(0.4f, 0.9f), new Vector2(0f, 1.1f));
        KifloVFXKit.Burst(ps, worldPos, 8, FireHot, new Vector2(0.6f, 2f) * s, new Vector2(0.05f, 0.1f) * s, new Vector2(0.3f, 0.6f), new Vector2(0f, 1.3f));
        KifloVFXKit.Burst(ps, worldPos, 6, new Color(0.25f, 0.22f, 0.22f, 0.9f), new Vector2(0.3f, 1f) * s, new Vector2(0.08f, 0.16f) * s, new Vector2(0.6f, 1.1f), new Vector2(0f, 0.6f), 90f);
    }
}
