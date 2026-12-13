using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Core visuals for the Ignite and Combine procs, in the same slot-machine style as the other
/// powerup visualizers:
/// - Ignite: a licking flame column (Kiflo/FX Energy flame mode) bursts up from the tile with a
///   fiery starburst, a heat ring and embers floating upwards.
/// - Combine: a warm gold glow gathers behind the surviving tile, then blooms out and fades;
///   bigger merges make a bigger glow.
/// MatchFX adds this component automatically if the scene doesn't already have one.
/// </summary>
public class IgniteCombineVisualizer : MonoBehaviour
{
    [Header("Ignite")]
    [SerializeField] private Color fireColor = new Color(1f, 0.45f, 0.1f, 1f);
    [SerializeField] private Color fireHot = new Color(1f, 0.85f, 0.3f, 1f);
    [Min(0.1f)] [SerializeField] private float flameSize = 1.1f;

    [Header("Combine")]
    [SerializeField] private Color gold = new Color(1f, 0.8f, 0.25f, 1f);
    [Min(0.1f)] [SerializeField] private float glowSize = 1.8f;


    [Header("Sorting")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Symbols";
    [SerializeField] private int sortingOrder = 100;
    [Tooltip("Order for the Combine glow: above the tile backgrounds, below the symbol art.")]
    [SerializeField] private int behindSortingOrder = -1;

    private Board board;
    private ParticleSystem embers;

    private Material Flame => KifloVFXKit.Energy(EnergyMode.Flame, 3.5f, new Vector2(3f, 3f), 2.5f, 0.08f, 2.6f, new Color(1f, 0.95f, 0.6f));
    private Material GoldShimmer => KifloVFXKit.Energy(EnergyMode.Shimmer, 4f, new Vector2(4f, 4f), 2f, 0f, 2.2f, new Color(1f, 1f, 0.85f));

    private void Awake()
    {
        board = FindAnyObjectByType<Board>();
    }

    private void EnsureParticles()
    {
        if (embers == null) embers = KifloVFXKit.MakeParticles(transform, "IgniteEmbers", KifloVFXKit.Bulb, true, sortingLayerName, sortingOrder + 6, gravity: -0.35f);
    }

    private void OnEnable()
    {
        EventBus.Subscribe<TileIgnitedEvent>(OnIgnited);
        EventBus.Subscribe<CombineTriggeredEvent>(OnCombine);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<TileIgnitedEvent>(OnIgnited);
        EventBus.Unsubscribe<CombineTriggeredEvent>(OnCombine);
    }

    private Vector3 Cell(Vector2Int p)
    {
        if (board == null) board = FindAnyObjectByType<Board>();
        return board != null ? board.GridToWorldPosition(p.x, p.y) : new Vector3(p.x, p.y, 0f);
    }

    // ------------------------------------------------------------------ Ignite

    private void OnIgnited(TileIgnitedEvent evt)
    {
        EnsureParticles();
        var p = Cell(evt.Position);
        var root = new GameObject("IgniteFX").transform;
        root.SetParent(transform, false);
        root.position = p;
        float s = flameSize;
        string L = sortingLayerName;

        // Painted flame flipbook when available, otherwise the shader flame on a glow.
        var flameFrames = KifloVFXKit.Sheet("flame_sheet", 4, 4);
        bool painted = flameFrames != null;
        var column = painted
            ? KifloVFXKit.MakeSprite(root, "Flame", flameFrames[0], Color.white, new Vector3(0f, 0.3f * s, 0f), Vector2.zero, L, sortingOrder + 3, false)
            : KifloVFXKit.MakeSprite(root, "Flame", KifloVFXKit.Glow, fireColor, new Vector3(0f, 0.25f * s, 0f), Vector2.zero, L, sortingOrder + 3, true, Flame);
        if (painted) StartCoroutine(KifloVFXKit.Flipbook(column, flameFrames, 0.6f, false));
        var flareArt = KifloVFXKit.Art("flare");
        var burst = flareArt != null
            ? KifloVFXKit.MakeSprite(root, "Burst", flareArt, fireHot, Vector3.zero, Vector2.zero, L, sortingOrder + 4, true)
            : KifloVFXKit.MakeSprite(root, "Burst", KifloVFXKit.Star(8, 0.5f), fireHot, Vector3.zero, Vector2.zero, L, sortingOrder + 4, true, Flame);
        var ring = KifloVFXKit.MakeSprite(root, "Heat", KifloVFXKit.Ring, fireColor, Vector3.zero, Vector2.one * s * 0.4f, L, sortingOrder + 2, true);
        burst.transform.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 360f));

        var seq = DOTween.Sequence().SetLink(root.gameObject);
        seq.Append(column.transform.DOScale(painted ? new Vector3(s * 1.15f, s * 1.3f, 1f) : new Vector3(s * 0.95f, s * 1.6f, 1f), 0.14f).SetEase(Ease.OutBack, 2.5f));
        seq.Join(burst.transform.DOScale(s * (flareArt != null ? 1.6f : 1.05f), 0.1f).SetEase(Ease.OutBack, 3.5f));
        seq.Join(burst.transform.DORotate(new Vector3(0, 0, 60f), 0.4f, RotateMode.LocalAxisAdd));
        seq.Join(ring.transform.DOScale(s * 1.7f, 0.35f).SetEase(Ease.OutCubic));
        seq.Join(ring.DOFade(0f, 0.35f));
        seq.Insert(0.12f, burst.transform.DOScale(0f, 0.18f).SetEase(Ease.InBack));
        seq.Insert(0.25f, column.transform.DOScale(painted ? new Vector3(s * 0.7f, s * 1.7f, 1f) : new Vector3(s * 0.5f, s * 2f, 1f), 0.35f).SetEase(Ease.InQuad));
        seq.Insert(0.25f, column.DOFade(0f, 0.35f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(root.gameObject));

        KifloVFXKit.Burst(embers, p, 14, fireColor, new Vector2(0.8f, 2.5f), new Vector2(0.07f, 0.18f), new Vector2(0.4f, 0.8f), new Vector2(0f, 1.1f));
        KifloVFXKit.Burst(embers, p, 8, fireHot, new Vector2(0.5f, 2f), new Vector2(0.06f, 0.14f), new Vector2(0.3f, 0.6f), new Vector2(0f, 1.3f));
    }

    // ------------------------------------------------------------------ Combine

    private void OnCombine(CombineTriggeredEvent evt)
    {
        // Just a warm gold glow behind the surviving tile: it gathers, then blooms out and fades.
        var p = Cell(evt.SurvivorPosition);
        float power = Mathf.Clamp(0.85f + evt.CellsCombined * 0.06f, 0.9f, 1.6f);
        var root = new GameObject("CombineGlow").transform;
        root.SetParent(transform, false);
        root.position = p;
        string L = sortingLayerName;
        float size = glowSize * power;

        var bloom = KifloVFXKit.MakeSprite(root, "Bloom", KifloVFXKit.Glow, gold, Vector3.zero, Vector2.one * size * 1.6f, L, behindSortingOrder, true, GoldShimmer);
        var core = KifloVFXKit.MakeSprite(root, "Core", KifloVFXKit.Glow, Color.Lerp(gold, Color.white, 0.55f), Vector3.zero, Vector2.zero, L, behindSortingOrder, true);
        bloom.color = KifloVFXKit.WithAlpha(gold, 0f);

        var seq = DOTween.Sequence().SetLink(root.gameObject);
        // Gather: the bloom closes in and brightens while the tiles merge.
        seq.Append(bloom.transform.DOScale(size * 0.7f, 0.26f).SetEase(Ease.InCubic));
        seq.Join(bloom.DOFade(0.9f, 0.26f));
        // Bloom: a hot core pops behind the tile and the glow swells out, then everything fades.
        seq.Append(core.transform.DOScale(size * 0.75f, 0.12f).SetEase(Ease.OutBack, 2f));
        seq.Join(bloom.transform.DOScale(size * 1.25f, 0.3f).SetEase(Ease.OutCubic));
        seq.Append(bloom.DOFade(0f, 0.35f).SetEase(Ease.InQuad));
        seq.Join(core.DOFade(0f, 0.28f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(root.gameObject));
    }
}
