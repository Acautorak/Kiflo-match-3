using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// The look of a Hot Spot multiplier frame (see CellModifierSystem): it belongs to a board CELL,
/// not a symbol, so it stays put while tiles fall through it - the classic slot "multiplier spot".
/// Drawn in the style of an energetic casino slot:
///  - a glowing plate washing over the tile's dark background,
///  - a neon rounded frame with a soft outer glow, breathing,
///  - 12 marquee bulbs around the frame that blink slowly at x2 and chase faster and brighter
///    with every tier, all lit and twinkling at the top tiers,
///  - a multiplier badge ("x4") in the corner, above the symbol.
/// Tiers change colour: x2 cyan, x3 green, x4-x5 gold, x6-x9 magenta, x10+ cycling rainbow.
/// Raising it punches the frame, fires a ring of light and a burst of sparkles.
/// Everything except the badge sorts under the symbol art (tile background is order -2, art 2).
/// </summary>
public class CellModifierFrame : MonoBehaviour
{
    private const int BulbCount = 12;

    // Sorting relative to the Symbol prefab: background -2, Foreground art 2, overlays 4.
    private const int PlateOrder = -1;
    private const int FrameOrder = 1;
    private const int BadgeOrder = 7;

    private static readonly Color[] TierColors =
    {
        new Color(0.3f, 0.85f, 1f),   // x2
        new Color(0.4f, 1f, 0.5f),    // x3
        new Color(1f, 0.8f, 0.25f),   // x4-x5
        new Color(1f, 0.35f, 0.85f),  // x6-x9
        Color.white                   // x10+ (rainbow, set per frame)
    };

    private static ParticleSystem sparkles;

    public int Multiplier { get; private set; } = 1;

    private SpriteRenderer plate, glow, ring, badgeBack;
    private readonly SpriteRenderer[] bulbs = new SpriteRenderer[BulbCount];
    private TextMeshPro badge;
    private Transform body;
    private float cell = 1f;
    private float seed;
    private float payFlash;
    private int layerId;

    // ---------------------------------------------------------------- building

    /// <summary>Builds a frame centred on `worldPos`, one board cell (`cellWorld`) across, on the
    /// symbols' sorting layer, and parents it under `parent` (the board) keeping its world placement.</summary>
    public static CellModifierFrame Create(Transform parent, Vector3 worldPos, float cellWorld, int sortingLayerId, int multiplier)
    {
        var go = new GameObject("HotSpotFrame");
        go.transform.position = worldPos;
        var f = go.AddComponent<CellModifierFrame>();
        f.cell = cellWorld;
        f.layerId = sortingLayerId;
        f.seed = Random.value * 10f;
        f.Build();
        if (parent != null) go.transform.SetParent(parent, true);

        f.SetMultiplier(multiplier, upgrade: false);
        f.body.localScale = Vector3.zero;
        f.body.DOScale(1f, 0.45f).SetEase(Ease.OutBack, 2.2f).SetLink(go);
        f.Burst(14);
        return f;
    }

    private void Build()
    {
        body = new GameObject("Body").transform;
        body.SetParent(transform, false);

        plate = Sliced("Plate", PowerupFamilyStyle.RoundedFill, cell * 0.92f, PlateOrder, true);
        glow = Sliced("Glow", PowerupFamilyStyle.RoundedRing, cell * 1.04f, PlateOrder, true);
        ring = Sliced("Ring", PowerupFamilyStyle.RoundedRing, cell * 0.94f, FrameOrder, false);

        // Marquee bulbs: 4 corners + 2 along each side, clockwise from top-left.
        float h = cell * 0.47f;
        float[] t = { -1f, -1f / 3f, 1f / 3f };
        int i = 0;
        foreach (var side in new[] { 0, 1, 2, 3 })
            foreach (var u in t)
            {
                Vector2 p = side switch
                {
                    0 => new Vector2(u, 1f),    // top, left -> right
                    1 => new Vector2(1f, -u),   // right, top -> bottom
                    2 => new Vector2(-u, -1f),  // bottom, right -> left
                    _ => new Vector2(-1f, u),   // left, bottom -> top
                };
                var b = KifloVFXKit.MakeSprite(body, "Bulb" + i, KifloVFXKit.Bulb, Color.white,
                    new Vector3(p.x * h, p.y * h, 0f), Vector2.one * cell * 0.11f, "Default", FrameOrder + 1, true);
                b.sortingLayerID = layerId;
                bulbs[i++] = b;
            }

        // Badge: a small pill in the bottom-right corner with the multiplier on it.
        // Built at 2x and scaled down so the sliced corners stay round on such a small pill.
        badgeBack = Sliced("BadgeBack", PowerupFamilyStyle.RoundedFill, cell * 0.72f, BadgeOrder, false);
        badgeBack.size = new Vector2(cell * 0.88f, cell * 0.52f);
        badgeBack.transform.localScale = Vector3.one * 0.5f;
        badgeBack.transform.localPosition = new Vector3(cell * 0.3f, -cell * 0.33f, 0f);

        var textGo = new GameObject("Badge");
        textGo.transform.SetParent(badgeBack.transform, false);
        badge = textGo.AddComponent<TextMeshPro>();
        badge.alignment = TextAlignmentOptions.Center;
        badge.fontStyle = FontStyles.Bold;
        badge.textWrappingMode = TextWrappingModes.NoWrap;
        badge.color = Color.white;
        badge.outlineWidth = 0.25f;
        badge.outlineColor = new Color32(30, 8, 40, 255);
        badge.sortingLayerID = layerId;
        badge.sortingOrder = BadgeOrder + 1;
        badge.rectTransform.sizeDelta = new Vector2(4f, 1.5f);
    }

    private SpriteRenderer Sliced(string name, Sprite sprite, float size, int order, bool additive)
    {
        var sr = KifloVFXKit.MakeSprite(body, name, sprite, Color.white, Vector3.zero, Vector2.one, "Default", order, additive);
        sr.sortingLayerID = layerId;
        sr.drawMode = SpriteDrawMode.Sliced;
        sr.size = new Vector2(size, size);
        return sr;
    }

    // ---------------------------------------------------------------- state

    /// <summary>Sets the multiplier; with `upgrade`, plays the raise flourish.</summary>
    public void SetMultiplier(int value, bool upgrade)
    {
        Multiplier = Mathf.Max(1, value);
        badge.text = "x" + Multiplier;
        FitBadgeText();

        if (!upgrade) return;
        body.DOKill();
        body.localScale = Vector3.one;
        body.DOPunchScale(Vector3.one * 0.22f, 0.4f, 7, 0.7f).SetLink(gameObject);
        badgeBack.transform.DOKill();
        badgeBack.transform.localScale = Vector3.one * 0.5f;
        badgeBack.transform.DOPunchScale(Vector3.one * 0.3f, 0.45f, 6, 0.6f).SetLink(gameObject);
        RingFlash(1.9f);
        Burst(18 + Tier * 6);
        payFlash = 1f;
    }

    /// <summary>The cell just paid out its multiplier - a quick brighten.</summary>
    public void Pay() => payFlash = Mathf.Max(payFlash, 0.7f);

    /// <summary>Fades out and destroys itself (stage end).</summary>
    public void Remove()
    {
        body.DOKill();
        body.DOScale(0f, 0.25f).SetEase(Ease.InBack).SetLink(gameObject).OnComplete(() => Destroy(gameObject));
    }

    private int Tier => Multiplier <= 2 ? 0 : Multiplier == 3 ? 1 : Multiplier <= 5 ? 2 : Multiplier <= 9 ? 3 : 4;

    private Color TierColor(float t) => Tier >= 4
        ? Color.HSVToRGB(Mathf.Repeat(t * 0.35f + seed, 1f), 0.7f, 1f)
        : TierColors[Tier];

    private void FitBadgeText()
    {
        // Size the text to the pill in world units, whatever the font's point scale is.
        badge.fontSize = 10f;
        badge.transform.localScale = Vector3.one;
        badge.ForceMeshUpdate();
        float textH = badge.textBounds.size.y;
        float target = cell * 0.17f;
        float parentScale = Mathf.Max(0.0001f, badgeBack.transform.localScale.y);
        if (textH > 0.0001f) badge.transform.localScale = Vector3.one * (target / textH) / parentScale;
    }

    // ---------------------------------------------------------------- animation

    private void Update()
    {
        float t = Time.time;
        int tier = Tier;
        payFlash = Mathf.Max(0f, payFlash - Time.deltaTime * 2.5f);

        float speed = 1.4f + tier * 0.7f;
        float pulse = 0.5f + 0.5f * Mathf.Sin((t * speed + seed) * Mathf.PI * 2f);
        var c = TierColor(t);

        var pc = c; pc.a = Mathf.Clamp01((0.16f + 0.06f * tier) * (0.75f + 0.25f * pulse) + payFlash * 0.4f);
        plate.color = pc;
        var gc = c; gc.a = Mathf.Clamp01((0.35f + 0.1f * tier) * (0.6f + 0.4f * pulse) + payFlash * 0.5f);
        glow.color = gc;
        var rc = Color.Lerp(c, Color.white, 0.25f + 0.35f * payFlash); rc.a = 0.85f + 0.15f * pulse;
        ring.color = rc;
        var bc = Color.Lerp(c, Color.white, 0.15f); bc.a = 1f;
        badgeBack.color = bc;

        UpdateBulbs(t, tier, c);
    }

    /// <summary>Marquee lights: slow alternate blink at x2, chases that speed up per tier, and all
    /// lit and twinkling at the top tiers.</summary>
    private void UpdateBulbs(float t, int tier, Color c)
    {
        float stepsPerSec = tier == 0 ? 2f : 4f + tier * 3f;
        int step = Mathf.FloorToInt((t + seed) * stepsPerSec);
        for (int i = 0; i < BulbCount; i++)
        {
            bool lit = tier switch
            {
                0 => (i + step) % 2 == 0,          // alternate blink
                1 => (i + step) % 3 == 0,          // chase, every 3rd
                2 => (i + step) % 2 == 0,          // faster chase, every 2nd
                _ => true                          // all on
            };
            float tw = tier >= 3 ? 0.75f + 0.25f * Mathf.Sin(t * 20f + i * 1.7f) : 1f;
            var col = lit ? Color.Lerp(c, Color.white, 0.45f) : c * 0.35f;
            col.a = (lit ? tw : 0.45f) + payFlash * 0.3f;
            bulbs[i].color = col;
            bulbs[i].transform.localScale = Vector3.one * cell * (lit ? 0.12f : 0.08f);
        }
    }

    // ---------------------------------------------------------------- flourishes

    private void RingFlash(float scale)
    {
        var flash = KifloVFXKit.MakeSprite(transform, "RaiseRing", KifloVFXKit.Ring, TierColor(Time.time), Vector3.zero,
            Vector2.one * cell * 0.8f, "Default", BadgeOrder, true);
        flash.sortingLayerID = layerId;
        var seq = DOTween.Sequence().SetLink(flash.gameObject);
        seq.Append(flash.transform.DOScale(cell * scale, 0.4f).SetEase(Ease.OutCubic));
        seq.Join(flash.DOFade(0f, 0.4f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(flash.gameObject));
    }

    private void Burst(int count)
    {
        if (sparkles == null)
        {
            var root = new GameObject("HotSpotSparkles").transform;
            sparkles = KifloVFXKit.MakeParticles(root, "Sparkles", KifloVFXKit.Star(4, 0.12f, 10f), true, "Default", BadgeOrder + 2);
            sparkles.GetComponent<ParticleSystemRenderer>().sortingLayerID = layerId;
            sparkles.Play();
        }
        KifloVFXKit.Burst(sparkles, transform.position, count, Color.Lerp(TierColor(Time.time), Color.white, 0.3f),
            new Vector2(1f, 3f) * cell, new Vector2(0.08f, 0.18f) * cell, new Vector2(0.3f, 0.6f));
    }
}
