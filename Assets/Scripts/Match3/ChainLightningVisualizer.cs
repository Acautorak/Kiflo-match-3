using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Chain Lightning, slot-machine style. On the proc a charge orb crackles up on the origin tile;
/// every hop then strikes a fat three-layer bolt (wide blue glow, electric body, white-hot core)
/// that zips out from the source, re-jitters every few frames so it flickers like a live wire,
/// throws off small forks, and slams into the target with a spinning starburst and a shockwave
/// ring. The last hop of a proc hits harder. Listens to ChainLightningStartedEvent /
/// ChainLightningArcEvent over EventBus; nothing references this class directly.
/// </summary>
public class ChainLightningVisualizer : MonoBehaviour
{
    [Header("Bolt")]
    [SerializeField] private Color electricColor = new Color(0.45f, 0.82f, 1f, 1f);
    [SerializeField] private Color glowTint = new Color(0.25f, 0.45f, 1f, 0.75f);
    [Min(0.01f)] [SerializeField] private float coreWidth = 0.09f;
    [Min(0.01f)] [SerializeField] private float bodyWidth = 0.22f;
    [Min(0.01f)] [SerializeField] private float glowWidth = 0.75f;
    [Tooltip("How long each bolt stays on screen (game time, so it follows the proc's slow-mo).")]
    [Min(0.05f)] [SerializeField] private float strikeLifetime = 0.3f;
    [Tooltip("Time for the bolt to zip from source to target.")]
    [Min(0f)] [SerializeField] private float zipTime = 0.045f;
    [Min(2)] [SerializeField] private int boltSegments = 8;
    [Min(0f)] [SerializeField] private float boltJitter = 0.3f;
    [Tooltip("Real seconds between re-jitters - the live-wire flicker.")]
    [Min(0.01f)] [SerializeField] private float flickerInterval = 0.04f;
    [Min(0)] [SerializeField] private int forksPerBolt = 2;

    [Header("Impact")]
    [Min(0.1f)] [SerializeField] private float impactSize = 1.25f;
    [Min(0.1f)] [SerializeField] private float finalHitMultiplier = 1.5f;

    [Header("Particles")]
    [Min(0)] [SerializeField] private int impactSparks = 18;

    [Header("Sorting")]
    [Tooltip("Order for the glow behind struck tiles: above the tile backgrounds, below the symbol art.")]
    [SerializeField] private int behindSortingOrder = -1;
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 100;

    private ParticleSystem sparks;

    private ParticleSystem Sparks => sparks != null ? sparks :
        sparks = KifloVFXKit.MakeParticles(transform, "LightningSparks", KifloVFXKit.Bulb, true, sortingLayerName, sortingOrder + 6, gravity: 0.7f, unscaled: true);

    // Plasma streaming along the bolt.
    private Material PlasmaGlow => KifloVFXKit.EnergyLine(EnergyMode.Flow, 9f, new Vector2(7f, 1.5f), 2.5f, 0.1f, 2f);
    private Material PlasmaBody => KifloVFXKit.EnergyLine(EnergyMode.Flow, 12f, new Vector2(10f, 2f), 2f, 0.05f, 2.2f);

    private void OnEnable()
    {
        EventBus.Subscribe<ChainLightningStartedEvent>(OnStarted);
        EventBus.Subscribe<ChainLightningArcEvent>(OnArc);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<ChainLightningStartedEvent>(OnStarted);
        EventBus.Unsubscribe<ChainLightningArcEvent>(OnArc);
    }

    // ------------------------------------------------------------------ charge orb

    private void OnStarted(ChainLightningStartedEvent evt)
    {
        var board = FindAnyObjectByType<Board>();
        Vector3 p = board != null ? board.GridToWorldPosition(evt.Origin.x, evt.Origin.y) : new Vector3(evt.Origin.x, evt.Origin.y, 0f);
        BehindGlow(p, 1.5f, 0.45f);
    }

    // ------------------------------------------------------------------ bolts

    private void OnArc(ChainLightningArcEvent evt)
    {
        bool last = evt.HopIndex >= evt.TotalPlannedHits - 1;
        StartCoroutine(Strike(evt.FromWorld, evt.ToWorld, last));
    }

    private IEnumerator Strike(Vector3 from, Vector3 to, bool last)
    {
        float power = last ? finalHitMultiplier : 1f;
        var root = new GameObject("LightningStrike").transform;
        root.SetParent(transform, false);

        var glowLine = KifloVFXKit.MakeLine(root, "Glow", glowTint, glowWidth * power, sortingLayerName, sortingOrder, PlasmaGlow);
        var bodyLine = KifloVFXKit.MakeLine(root, "Body", electricColor, bodyWidth * power, sortingLayerName, sortingOrder + 1, PlasmaBody);
        var coreLine = KifloVFXKit.MakeLine(root, "Core", Color.white, coreWidth * power, sortingLayerName, sortingOrder + 2);
        var forks = new LineRenderer[forksPerBolt];
        for (int i = 0; i < forks.Length; i++)
            forks[i] = KifloVFXKit.MakeLine(root, "Fork", electricColor, bodyWidth * 0.55f, sortingLayerName, sortingOrder + 1);

        // Hot white glints on the bolt's kinks.
        var glints = new SpriteRenderer[boltSegments];
        for (int i = 0; i < glints.Length; i++)
            glints[i] = KifloVFXKit.MakeSprite(root, "Glint", KifloVFXKit.Bulb, Color.white, Vector3.zero, Vector2.zero, sortingLayerName, sortingOrder + 3, true);

        var points = new Vector3[boltSegments + 2];
        float elapsed = 0f, nextFlicker = 0f, realClock = 0f;
        bool impacted = false;

        while (elapsed < strikeLifetime)
        {
            float reach = zipTime > 0f ? Mathf.Clamp01(elapsed / zipTime) : 1f;
            if (realClock >= nextFlicker || reach < 1f)
            {
                nextFlicker = realClock + flickerInterval;
                BuildBolt(points, from, Vector3.Lerp(from, to, reach), boltJitter * power);
                SetLine(glowLine, points);
                SetLine(bodyLine, points);
                SetLine(coreLine, points);
                for (int i = 0; i < forks.Length; i++) BuildFork(forks[i], points, power);
                // Stray sparks fizzing off a random kink.
                var kink = points[Random.Range(1, points.Length - 1)];
                KifloVFXKit.Burst(Sparks, kink, 1, Random.value < 0.5f ? Color.white : electricColor, new Vector2(1f, 2.5f), new Vector2(0.05f, 0.1f), new Vector2(0.15f, 0.3f));
                for (int i = 0; i < glints.Length; i++)
                {
                    var g = glints[i].transform;
                    g.position = points[i + 1];
                    g.localRotation = Quaternion.Euler(0, 0, Random.Range(0f, 90f));
                    g.localScale = Vector3.one * (Random.value < 0.45f ? Random.Range(0.1f, 0.18f) * power : 0f);
                }
            }

            if (!impacted && reach >= 1f)
            {
                impacted = true;
                Impact(to, power);
            }

            // Fat on arrival, thinning out; random flicker in brightness.
            float k = elapsed / strikeLifetime;
            float width = Mathf.Lerp(1.35f, 0.25f, k * k);
            float flicker = Random.Range(0.65f, 1f) * (1f - k * k);
            glowLine.widthMultiplier = width;
            bodyLine.widthMultiplier = width;
            coreLine.widthMultiplier = width;
            Tint(glowLine, glowTint, flicker);
            Tint(bodyLine, electricColor, flicker);
            Tint(coreLine, Color.white, flicker);
            foreach (var f in forks) Tint(f, electricColor, flicker * 0.8f);
            foreach (var g in glints) g.color = KifloVFXKit.WithAlpha(Color.white, flicker);

            elapsed += Time.deltaTime;
            realClock += Time.unscaledDeltaTime;
            yield return null;
        }

        if (!impacted) Impact(to, power);
        Destroy(root.gameObject);
    }

    private void BuildBolt(Vector3[] pts, Vector3 a, Vector3 b, float jitter)
    {
        Vector3 dir = b - a;
        Vector3 perp = dir.sqrMagnitude > 0.0001f ? Vector3.Cross(dir.normalized, Vector3.forward) : Vector3.up;
        int n = pts.Length - 1;
        for (int i = 0; i <= n; i++)
        {
            float t = i / (float)n;
            float envelope = Mathf.Sin(t * Mathf.PI); // pinned at both ends, wildest in the middle
            float off = (i == 0 || i == n) ? 0f : Random.Range(-1f, 1f) * jitter * (0.35f + envelope);
            pts[i] = Vector3.Lerp(a, b, t) + perp * off;
        }
    }

    private void BuildFork(LineRenderer fork, Vector3[] main, float power)
    {
        int at = Random.Range(1, main.Length - 1);
        Vector3 start = main[at];
        Vector3 along = (main[Mathf.Min(main.Length - 1, at + 1)] - start).normalized;
        Vector3 perp = Vector3.Cross(along, Vector3.forward) * (Random.value < 0.5f ? -1f : 1f);
        float len = Random.Range(0.3f, 0.6f) * power;
        Vector3 end = start + (along * 0.5f + perp).normalized * len;
        fork.positionCount = 3;
        fork.SetPosition(0, start);
        fork.SetPosition(1, Vector3.Lerp(start, end, 0.5f) + perp * Random.Range(-0.12f, 0.12f));
        fork.SetPosition(2, end);
    }

    private static void SetLine(LineRenderer lr, Vector3[] pts)
    {
        lr.positionCount = pts.Length;
        lr.SetPositions(pts);
    }

    private static void Tint(LineRenderer lr, Color c, float alphaMul)
    {
        c.a *= alphaMul;
        lr.startColor = lr.endColor = c;
    }

    // ------------------------------------------------------------------ impact

    private void Impact(Vector3 p, float power)
    {
        // A glow that flares up behind the struck tile - no crosses or starbursts in front of the art.
        BehindGlow(p, impactSize * power * 1.5f, 0.38f);
        KifloVFXKit.Burst(Sparks, p, Mathf.RoundToInt(impactSparks * 0.6f * power), electricColor, new Vector2(2f, 5f * power), new Vector2(0.06f, 0.13f), new Vector2(0.2f, 0.4f), new Vector2(0f, 0.3f));
    }

    /// <summary>Soft electric glow behind the symbols (sorted under the symbol art): a white-hot core
    /// inside a blue bloom that swells up and fades.</summary>
    private void BehindGlow(Vector3 p, float size, float duration)
    {
        var root = new GameObject("LightningGlow").transform;
        root.SetParent(transform, false);
        root.position = p;
        var bloom = KifloVFXKit.MakeSprite(root, "Bloom", KifloVFXKit.Glow, glowTint, Vector3.zero, Vector2.zero, sortingLayerName, behindSortingOrder, true);
        var core = KifloVFXKit.MakeSprite(root, "Core", KifloVFXKit.Glow, Color.Lerp(electricColor, Color.white, 0.6f), Vector3.zero, Vector2.zero, sortingLayerName, behindSortingOrder, true);
        var seq = DOTween.Sequence().SetUpdate(true).SetLink(root.gameObject);
        seq.Append(bloom.transform.DOScale(size, duration * 0.3f).SetEase(Ease.OutCubic));
        seq.Join(core.transform.DOScale(size * 0.55f, duration * 0.22f).SetEase(Ease.OutBack, 2f));
        seq.Append(bloom.DOFade(0f, duration * 0.7f).SetEase(Ease.InQuad));
        seq.Join(core.DOFade(0f, duration * 0.5f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(root.gameObject));
    }
}
