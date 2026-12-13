using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Tension Spin as a slot "anticipation reel". While a row/column spins, it gets a glowing
/// gold backdrop with speed streaks racing along it, framed by a casino marquee of chasing
/// bulbs that speed up and pulse harder the longer the spin lasts (the classic slot "will it
/// land?" build-up). When it lands, every bulb flashes white, the frame punches out and a gold
/// flash sweeps the line before it all fades. Listens to TensionSpinStartedEvent /
/// TensionSpinLandedEvent over EventBus.
/// </summary>
public class TensionSpinVisualizer : MonoBehaviour
{
    [Header("Backdrop (behind the symbols)")]
    [SerializeField] private Color backdropColor = new Color(1f, 0.55f, 0.15f, 0.55f);
    [SerializeField] private Color streakColor = new Color(1f, 0.9f, 0.5f, 0.7f);
    [Min(0)] [SerializeField] private int streakCount = 6;

    [Header("Marquee frame (in front of the symbols)")]
    [SerializeField] private Color frameColor = new Color(1f, 0.78f, 0.25f, 1f);
    [SerializeField] private Color bulbOn = new Color(1f, 0.95f, 0.6f, 1f);
    [SerializeField] private Color bulbOff = new Color(1f, 0.45f, 0.2f, 0.35f);
    [Min(0.1f)] [SerializeField] private float bulbSpacing = 0.36f;
    [Tooltip("Chase steps per second at the start and at the end of the spin.")]
    [SerializeField] private Vector2 chaseSpeed = new Vector2(10f, 26f);
    [SerializeField] private int frameSortingOrder = 30;

    [Header("Particles & shake")]
    [Tooltip("Sparks per second sprayed off the frame at the start and at the end of the spin.")]
    [SerializeField] private Vector2 sparkRate = new Vector2(10f, 60f);
    [Tooltip("Frame shake (world units) during the last stretch of the spin.")]
    [Min(0f)] [SerializeField] private float tensionShake = 0.035f;

    [Header("Safety")]
    [Min(0.1f)] [SerializeField] private float maxLifetime = 6f;

    [Header("Sorting")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [Tooltip("Order of the backdrop. Keep it just above the tile backgrounds and below the symbol art.")]
    [SerializeField] private int sortingOrder = -1;

    private class Reel
    {
        public Transform root;
        public SpriteRenderer backdrop;
        public SpriteRenderer gold;
        public LineRenderer frame;
        public SpriteRenderer[] bulbs;
        public SpriteRenderer[] streaks;
        public Coroutine routine;
        public bool landed;
        public float halfW, halfH;
        public bool isColumn;
        public Vector3 center;
    }

    private ParticleSystem sparks, glints;
    private ParticleSystem Sparks => sparks != null ? sparks :
        sparks = KifloVFXKit.MakeParticles(transform, "ReelSparks", KifloVFXKit.Spark, true, sortingLayerName, frameSortingOrder + 2, gravity: 0.5f);
    private ParticleSystem Glints => glints != null ? glints :
        glints = KifloVFXKit.MakeParticles(transform, "ReelGlints", KifloVFXKit.Spark, true, sortingLayerName, frameSortingOrder + 3);

    private static Material StripeMaterial(bool isColumn, float lengthCells)
    {
        float n = Mathf.Round(lengthCells * 0.9f);
        // Diagonal stripes travelling along the reel: down a column, sideways along a row.
        return isColumn
            ? KifloVFXKit.Energy(EnergyMode.Stripes, -1.8f, new Vector2(0.9f, n), 3f, 0f, 1.35f, new Color(1f, 0.82f, 0.4f))
            : KifloVFXKit.Energy(EnergyMode.Stripes, 1.8f, new Vector2(n, 0.9f), 3f, 0f, 1.35f, new Color(1f, 0.82f, 0.4f));
    }
    private static Material FrameShimmer => KifloVFXKit.EnergyLine(EnergyMode.Shimmer, 2.5f, new Vector2(6f, 1f), 1.5f, 0f, 2.2f);
    private static Material SweepShimmer => KifloVFXKit.Energy(EnergyMode.Shimmer, 4f, new Vector2(3f, 1f), 1.5f, 0f, 2.5f);

    private readonly Dictionary<(bool, int), Reel> reels = new Dictionary<(bool, int), Reel>();

    private void OnEnable()
    {
        EventBus.Subscribe<TensionSpinStartedEvent>(OnStarted);
        EventBus.Subscribe<TensionSpinLandedEvent>(OnLanded);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<TensionSpinStartedEvent>(OnStarted);
        EventBus.Unsubscribe<TensionSpinLandedEvent>(OnLanded);
        foreach (var r in reels.Values) if (r.root != null) Destroy(r.root.gameObject);
        reels.Clear();
    }

    // ------------------------------------------------------------------ start

    private void OnStarted(TensionSpinStartedEvent evt)
    {
        var key = (evt.IsColumn, evt.Index);
        if (reels.TryGetValue(key, out var old) && old.root != null) Destroy(old.root.gameObject);

        float cell = KifloVFXKit.CellSize();
        float length = Vector3.Distance(evt.FromWorld, evt.ToWorld) + cell;
        float w = evt.IsColumn ? cell : length, h = evt.IsColumn ? length : cell;
        Vector3 mid = Vector3.Lerp(evt.FromWorld, evt.ToWorld, 0.5f);

        var reel = new Reel();
        reel.root = new GameObject($"TensionReel {(evt.IsColumn ? "col" : "row")} {evt.Index}").transform;
        reel.root.SetParent(transform, false);
        reel.root.position = mid;

        string L = sortingLayerName;
        reel.backdrop = KifloVFXKit.MakeSprite(reel.root, "Backdrop", KifloVFXKit.SoftRect, backdropColor, Vector3.zero, new Vector2(w * 1.08f, h * 1.08f), L, sortingOrder, true, StripeMaterial(evt.IsColumn, length / cell));

        reel.streaks = new SpriteRenderer[streakCount];
        for (int i = 0; i < streakCount; i++)
        {
            var sr = KifloVFXKit.MakeSprite(reel.root, "Streak", KifloVFXKit.Streak, streakColor, Vector3.zero, Vector2.one, L, sortingOrder, true);
            if (evt.IsColumn) sr.transform.localRotation = Quaternion.Euler(0, 0, 90f);
            reel.streaks[i] = sr;
        }

        // Frame: a gold rectangle line with marquee bulbs around it.
        float fw = w * 0.5f + 0.03f, fh = h * 0.5f + 0.03f;
        reel.frame = KifloVFXKit.MakeLine(reel.root, "Frame", frameColor, 0.16f, L, frameSortingOrder, FrameShimmer);
        reel.halfW = fw;
        reel.halfH = fh;
        reel.isColumn = evt.IsColumn;
        reel.center = mid;

        // Painted gold reel frame (9-sliced so it fits any row/column); the shimmer line becomes a light sweep over it.
        var goldArt = KifloVFXKit.Sliced("gold_frame", 48f, 240f);
        if (goldArt != null)
        {
            reel.gold = KifloVFXKit.MakeSprite(reel.root, "GoldFrame", goldArt, Color.white, Vector3.zero, Vector2.one, L, frameSortingOrder, false);
            reel.gold.drawMode = SpriteDrawMode.Sliced;
            const float ringInset = 20f / 240f; // ring centre sits 20px in from the texture edge
            reel.gold.size = new Vector2(2f * (fw + ringInset), 2f * (fh + ringInset));
            reel.frame.sortingOrder = frameSortingOrder + 1;
            reel.frame.startWidth = reel.frame.endWidth = 0.08f;
            reel.frame.startColor = reel.frame.endColor = new Color(1f, 0.95f, 0.75f, 0.6f);
        }
        reel.frame.useWorldSpace = false; // follows the root's pop/punch scale
        reel.frame.loop = true;
        reel.frame.positionCount = 4;
        reel.frame.SetPositions(new[] { new Vector3(-fw, -fh), new Vector3(-fw, fh), new Vector3(fw, fh), new Vector3(fw, -fh) });

        var bulbPos = new List<Vector3>();
        AddEdge(bulbPos, new Vector3(-fw, -fh), new Vector3(-fw, fh));
        AddEdge(bulbPos, new Vector3(-fw, fh), new Vector3(fw, fh));
        AddEdge(bulbPos, new Vector3(fw, fh), new Vector3(fw, -fh));
        AddEdge(bulbPos, new Vector3(fw, -fh), new Vector3(-fw, -fh));
        reel.bulbs = new SpriteRenderer[bulbPos.Count];
        for (int i = 0; i < bulbPos.Count; i++)
            reel.bulbs[i] = KifloVFXKit.MakeSprite(reel.root, "Bulb", KifloVFXKit.Bulb, bulbOff, bulbPos[i], Vector2.one * 0.2f, L, frameSortingOrder + 2, true);

        reel.root.localScale = new Vector3(evt.IsColumn ? 0.6f : 1f, evt.IsColumn ? 1f : 0.6f, 1f);
        reel.root.DOScale(1f, 0.25f).SetEase(Ease.OutBack, 3f).SetLink(reel.root.gameObject);

        reels[key] = reel;
        reel.routine = StartCoroutine(Spin(reel, key, evt.IsColumn, w, h, Mathf.Max(0.1f, evt.Duration)));
    }

    private void AddEdge(List<Vector3> list, Vector3 a, Vector3 b)
    {
        int n = Mathf.Max(1, Mathf.RoundToInt(Vector3.Distance(a, b) / bulbSpacing));
        for (int i = 0; i < n; i++) list.Add(Vector3.Lerp(a, b, i / (float)n)); // corner included once
    }

    private IEnumerator Spin(Reel reel, (bool, int) key, bool isColumn, float w, float h, float duration)
    {
        float t = 0f, chase = 0f;
        float along = isColumn ? h : w, across = isColumn ? w : h;
        var offsets = new float[reel.streaks.Length];
        var speeds = new float[reel.streaks.Length];
        for (int i = 0; i < offsets.Length; i++)
        {
            offsets[i] = Random.value;
            speeds[i] = Random.Range(1.6f, 3f);
        }

        while (!reel.landed && t < maxLifetime && reel.root != null)
        {
            float k = Mathf.Clamp01(t / duration);

            // Chase speeds up as the tension builds.
            chase += Time.deltaTime * Mathf.Lerp(chaseSpeed.x, chaseSpeed.y, k);
            int step = Mathf.FloorToInt(chase);
            for (int i = 0; i < reel.bulbs.Length; i++)
            {
                bool lit = (i + step) % 3 == 0;
                reel.bulbs[i].color = lit ? bulbOn : bulbOff;
                reel.bulbs[i].transform.localScale = Vector3.one * (lit ? 0.26f : 0.17f);
            }

            // Sparks spraying off the frame, faster as the tension builds.
            float rate = Mathf.Lerp(sparkRate.x, sparkRate.y, k * k) * Time.deltaTime;
            for (; rate > 0f; rate -= 1f)
            {
                if (rate < 1f && Random.value > rate) break;
                var edge = RandomOnFrame(reel, out var outward);
                KifloVFXKit.EmitOne(Sparks, edge, outward * Random.Range(1.2f, 3f) + (Vector3)(Random.insideUnitCircle * 0.5f),
                    Random.value < 0.6f ? bulbOn : frameColor, Random.Range(0.08f, 0.18f), Random.Range(0.2f, 0.4f));
            }

            // Rattle in the final stretch - will it land?
            if (tensionShake > 0f && k > 0.65f)
                reel.root.position = reel.center + (Vector3)(Random.insideUnitCircle * tensionShake * (k - 0.65f) / 0.35f);

            float pulse = 0.5f + 0.5f * Mathf.Sin(t * Mathf.Lerp(8f, 24f, k));
            reel.backdrop.color = KifloVFXKit.WithAlpha(backdropColor, backdropColor.a * Mathf.Lerp(0.6f, 1f, pulse) * Mathf.Lerp(0.8f, 1.15f, k));
            reel.frame.widthMultiplier = 1f + 0.25f * pulse * k;

            // Streaks race along the line (downwards for a column, sideways for a row).
            for (int i = 0; i < reel.streaks.Length; i++)
            {
                offsets[i] = Mathf.Repeat(offsets[i] + Time.deltaTime * speeds[i] * Mathf.Lerp(1f, 2.2f, k), 1f);
                float pos = (offsets[i] - 0.5f) * along;
                float lane = ((i + 0.5f) / reel.streaks.Length - 0.5f) * across * 0.8f;
                var sr = reel.streaks[i];
                sr.transform.localPosition = isColumn ? new Vector3(lane, -pos, 0f) : new Vector3(pos, lane, 0f);
                sr.transform.localScale = new Vector3(Mathf.Lerp(0.5f, 1.1f, k) * 0.9f, 0.09f, 1f);
                sr.color = KifloVFXKit.WithAlpha(streakColor, streakColor.a * Mathf.Sin(offsets[i] * Mathf.PI));
            }

            t += Time.deltaTime;
            yield return null;
        }

        if (!reel.landed && reel.root != null) Destroy(reel.root.gameObject); // safety net
        if (reels.TryGetValue(key, out var cur) && cur == reel && !reel.landed) reels.Remove(key);
    }

    private static Vector3 RandomOnFrame(Reel r, out Vector3 outward)
    {
        float per = 2f * (r.halfW + r.halfH);
        float d = Random.value * per;
        Vector3 p;
        if (d < r.halfW * 2f) { p = new Vector3(-r.halfW + d, r.halfH); outward = Vector3.up; }
        else if ((d -= r.halfW * 2f) < r.halfH * 2f) { p = new Vector3(r.halfW, r.halfH - d); outward = Vector3.right; }
        else if ((d -= r.halfH * 2f) < r.halfW * 2f) { p = new Vector3(r.halfW - d, -r.halfH); outward = Vector3.down; }
        else { d -= r.halfW * 2f; p = new Vector3(-r.halfW, -r.halfH + d); outward = Vector3.left; }
        return r.center + p;
    }

    // ------------------------------------------------------------------ land

    private void OnLanded(TensionSpinLandedEvent evt)
    {
        var key = (evt.IsColumn, evt.Index);
        if (!reels.TryGetValue(key, out var reel)) return;
        reels.Remove(key);
        reel.landed = true;
        if (reel.root == null) return;

        foreach (var b in reel.bulbs) { b.color = Color.white; b.transform.localScale = Vector3.one * 0.3f; }
        reel.root.position = reel.center;
        WinSweep(reel);
        foreach (var s in reel.streaks) s.enabled = false;
        reel.frame.startColor = reel.frame.endColor = Color.white;
        if (reel.gold != null) reel.gold.color = new Color(1f, 1f, 0.85f, 1f);
        reel.backdrop.color = KifloVFXKit.WithAlpha(new Color(1f, 0.85f, 0.4f), 1f);

        var root = reel.root;
        var seq = DOTween.Sequence().SetLink(root.gameObject);
        seq.Append(root.DOPunchScale(Vector3.one * 0.1f, 0.22f, 7, 0.5f));
        seq.Join(reel.backdrop.DOFade(0f, 0.4f).SetEase(Ease.InQuad));
        if (reel.gold != null) seq.Insert(0.12f, reel.gold.DOFade(0f, 0.28f).SetEase(Ease.InQuad));
        seq.Insert(0.1f, DOTween.To(() => 1f, a =>
        {
            if (reel.frame == null) return;
            reel.frame.startColor = reel.frame.endColor = KifloVFXKit.WithAlpha(Color.Lerp(frameColor, Color.white, a), a);
            foreach (var b in reel.bulbs) if (b != null) b.color = KifloVFXKit.WithAlpha(Color.Lerp(bulbOn, Color.white, a), a);
        }, 0f, 0.3f));
        seq.OnComplete(() => { if (root != null) Destroy(root.gameObject); });
    }

    /// <summary>The "win line" moment: a bright bar sweeps along the reel, gold stars burst off
    /// every cell and a few big twinkles pop on top.</summary>
    private void WinSweep(Reel reel)
    {
        string L = sortingLayerName;
        float along = (reel.isColumn ? reel.halfH : reel.halfW) * 2f;
        float across = (reel.isColumn ? reel.halfW : reel.halfH) * 2f;
        Vector3 axis = reel.isColumn ? Vector3.down : Vector3.right;
        Vector3 start = reel.center - axis * along * 0.5f, end = reel.center + axis * along * 0.5f;

        var bar = KifloVFXKit.MakeSprite(transform, "WinSweep", KifloVFXKit.Streak, new Color(1f, 0.92f, 0.55f, 1f), start,
            new Vector2(across * 1.6f, across * 0.9f), L, frameSortingOrder - 1, true, SweepShimmer);
        bar.transform.position = start;
        bar.transform.localRotation = Quaternion.Euler(0, 0, reel.isColumn ? 0f : 90f); // streak lies across the reel
        var seq = DOTween.Sequence().SetLink(bar.gameObject);
        seq.Append(bar.transform.DOMove(end, 0.22f).SetEase(Ease.InOutQuad));
        seq.Join(bar.DOFade(0f, 0.22f).SetEase(Ease.InQuart));
        seq.OnComplete(() => Destroy(bar.gameObject));

        int cells = Mathf.Max(1, Mathf.RoundToInt(along / Mathf.Max(0.01f, across)));
        for (int i = 0; i < cells; i++)
        {
            var p = Vector3.Lerp(start, end, (i + 0.5f) / cells);
            KifloVFXKit.Burst(Sparks, p, 5, i % 2 == 0 ? bulbOn : frameColor, new Vector2(2f, 4.5f), new Vector2(0.1f, 0.22f), new Vector2(0.3f, 0.55f), new Vector2(0f, 0.4f));
            if (Random.value < 0.45f)
                KifloVFXKit.EmitOne(Glints, p + (Vector3)(Random.insideUnitCircle * 0.3f), Vector3.zero, Color.white, Random.Range(0.5f, 0.85f), Random.Range(0.3f, 0.45f), 90f);
        }
    }
}
