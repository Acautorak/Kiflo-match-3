using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slot-style juice for the Madness meter bar (sits on HUD_Bottom/MadnessBar, drives its Fill):
///
/// - Gain: a glowing orb flies from the Oddball that caused it to the bar's tip with a sparkling
///   trail. On arrival the bar punches, a white "ghost" jumps ahead and the coloured fill sweeps
///   up to it, and the tip bursts into sparks.
/// - Always: a shine band sweeps across the fill, the tip glows and twinkles, segment ticks show
///   each chunk. Colour runs purple -> magenta -> gold as it fills.
/// - Hot (nearly full): the bar breathes a glow and the tip throws sparks.
/// - Full: white flash, shockwave ring, spark shower along the whole bar and a big title slam,
///   then the bar drains back down in a trail of sparks (MadnessFeatureTrigger empties the
///   meter the same frame it fills; the drain waits until the celebration has played).
///
/// Everything runs on unscaled time so it still plays during popups' slow-mo. Builds its own
/// child objects at runtime; nothing needs wiring except the sprites (Kiflo > Set Up Oddballs).
/// </summary>
[DisallowMultipleComponent]
public class MadnessMeterFX : MonoBehaviour
{
    [SerializeField] private RectTransform fill;

    [Header("Sprites")]
    [SerializeField] private Sprite glowSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Sprite shineSprite;

    [Header("Full-meter title")]
    [SerializeField] private string fullText = "MADNESS!";
    [SerializeField] private TMP_FontAsset titleFont;
    [SerializeField] private Material titleMaterial;
    [Tooltip("Where the title slams in, as a fraction of the screen (0 = bottom, 1 = top).")]
    [SerializeField, Range(0f, 1f)] private float titleScreenHeight = 0.5f;

    [Header("Colours")]
    [SerializeField] private Gradient fillGradient = DefaultGradient();
    [SerializeField] private Color orbColor = new Color(1f, 0.42f, 0.95f);
    [SerializeField] private Color goldColor = new Color(1f, 0.8f, 0.28f);

    [Header("Feel")]
    [SerializeField] private float orbFlightTime = 0.6f;
    [Tooltip("How fast the coloured fill catches up to the ghost after an orb lands.")]
    [SerializeField] private float fillCatchUp = 7f;
    [SerializeField] private float drainTime = 0.8f;
    [SerializeField] private float shinePeriod = 2.4f;
    [Tooltip("Above this fill level the bar glows and throws sparks.")]
    [SerializeField, Range(0f, 1f)] private float hotThreshold = 0.65f;
    [Tooltip("Draws a tick between each chunk when the meter max is this or less.")]
    [SerializeField] private int maxSegmentTicks = 12;
    [Tooltip("Scales every particle count (lower for weaker phones).")]
    [SerializeField, Range(0f, 2f)] private float density = 1f;

    // --- parts
    private RectTransform bar, ghost, shine, tip, fxLayer, glowRt;
    private Image fillImage, ghostImage, glowImage, shineImage, tipGlow, tipStar;
    private readonly List<RectTransform> ticks = new List<RectTransform>();
    private Canvas rootCanvas;
    private Board board;
    private Camera cam;

    // --- state
    private float logical, target, shown, ghostLevel;
    private int pendingLaunches, orbsInFlight;
    private bool celebrating, drainPending, built;
    private float glowFlash, whiteFlash, shinePhase, emitTimer;
    private int tickCount = -1;
    private Vector2Int lastOddball;
    private int lastOddballFrame = -100;
    private bool lastWasSpawn;

    // --- tiny UI particle system
    private class Particle
    {
        public Image img;
        public Vector2 vel;
        public float life, maxLife, size0, size1, spin, gravity, drag;
        public Color color;
    }
    private readonly List<Particle> particles = new List<Particle>();
    private readonly Stack<Image> pool = new Stack<Image>();

    private static Gradient DefaultGradient()
    {
        var g = new Gradient();
        g.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(0.52f, 0.22f, 0.95f), 0f),
                new GradientColorKey(new Color(0.96f, 0.3f, 0.85f), 0.6f),
                new GradientColorKey(new Color(1f, 0.78f, 0.25f), 1f)
            },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 1f) });
        return g;
    }

    // ===================================================================== lifecycle

    private void Awake()
    {
        bar = (RectTransform)transform;
        if (fill == null) fill = transform.Find("Fill") as RectTransform;
        board = FindFirstObjectByType<Board>();
    }

    private void OnEnable()
    {
        EventBus.Subscribe<MadnessMeterChangedEvent>(HandleMeter);
        EventBus.Subscribe<MadnessSymbolSpawnedEvent>(HandleSpawned);
        EventBus.Subscribe<MadnessSymbolClearedEvent>(HandleCleared);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<MadnessMeterChangedEvent>(HandleMeter);
        EventBus.Unsubscribe<MadnessSymbolSpawnedEvent>(HandleSpawned);
        EventBus.Unsubscribe<MadnessSymbolClearedEvent>(HandleCleared);
        // Coroutines die with the object; don't leave the bookkeeping waiting on them.
        pendingLaunches = orbsInFlight = 0;
        celebrating = false;
        if (drainPending) { drainPending = false; target = ghostLevel = logical; }
    }

    private void Start()
    {
        Build();
        var meter = FindAnyObjectByType<MadnessMeter>();
        if (meter != null)
        {
            logical = target = shown = ghostLevel = meter.Normalized;
            EnsureTicks(meter.Max);
        }
        Apply(0f);
    }

    // ===================================================================== events

    private void HandleSpawned(MadnessSymbolSpawnedEvent evt) => RememberOddball(evt.Position, true);
    private void HandleCleared(MadnessSymbolClearedEvent evt) => RememberOddball(evt.Position, false);

    private void RememberOddball(Vector2Int pos, bool spawned)
    {
        lastOddball = pos;
        lastOddballFrame = Time.frameCount;
        lastWasSpawn = spawned;
    }

    private void HandleMeter(MadnessMeterChangedEvent evt)
    {
        float n = evt.Max > 0f ? Mathf.Clamp01(evt.Current / evt.Max) : 0f;
        EnsureTicks(evt.Max);

        if (n > logical + 0.0001f)
        {
            if (isActiveAndEnabled)
            {
                pendingLaunches++;
                StartCoroutine(LaunchGain(n));
            }
            else { target = n; ghostLevel = n; }
        }
        else if (n < logical - 0.0001f)
        {
            // Spent (feature triggered) or a new run: drain - but only after any orbs in flight
            // have landed and the full-meter celebration has played.
            if (pendingLaunches > 0 || orbsInFlight > 0 || celebrating) drainPending = true;
            else { target = n; ghostLevel = n; }
        }
        logical = n;
    }

    // The meter's change is published BEFORE the Oddball's own spawned/cleared event in the
    // same frame, so wait a frame to learn where it came from.
    private IEnumerator LaunchGain(float level)
    {
        yield return null;
        Build();

        Vector2 from;
        float delay = 0f;
        if (Time.frameCount - lastOddballFrame <= 2 && board != null && TryWorldToLayer(board.GridToWorldPosition(lastOddball.x, lastOddball.y), out from))
        {
            if (lastWasSpawn) delay = 0.22f; // let a falling Oddball land first
        }
        else
        {
            from = TipPosition() + new Vector2(0f, 320f);
        }

        orbsInFlight++;
        pendingLaunches--;
        yield return FlyOrb(from, delay, level);
        orbsInFlight--;

        if (!celebrating && orbsInFlight == 0 && pendingLaunches == 0 && drainPending) StartDrain();
    }

    // ===================================================================== orbs

    private IEnumerator FlyOrb(Vector2 from, float delay, float level)
    {
        if (delay > 0f) yield return new WaitForSecondsRealtime(delay);

        // Launch pop where the Oddball is.
        Burst(from, Count(6), orbColor, 260f, 26f, 0f, 0.35f);
        var orb = Spawn(glowSprite, orbColor, 110f);
        var core = Spawn(starSprite, Color.white, 60f);
        orb.rectTransform.anchoredPosition = core.rectTransform.anchoredPosition = from;

        Vector2 to0 = TipPosition();
        float side = Random.value < 0.5f ? -1f : 1f;
        float dist = Vector2.Distance(from, to0);
        Vector2 ctrlOffset = new Vector2(side * dist * 0.35f, dist * 0.2f);

        float t = 0f, trail = 0f;
        while (t < 1f)
        {
            float dt = Time.unscaledDeltaTime;
            t = Mathf.Min(1f, t + dt / Mathf.Max(0.05f, orbFlightTime));
            float e = t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;

            Vector2 to = TipPosition(); // the bar can slide (HudAutoHide), so track it live
            Vector2 ctrl = (from + to) * 0.5f + ctrlOffset;
            Vector2 p = Bezier(from, ctrl, to, e);

            float pop = Mathf.Min(1f, t * 8f);
            orb.rectTransform.anchoredPosition = core.rectTransform.anchoredPosition = p;
            orb.rectTransform.sizeDelta = Vector2.one * 110f * pop * (1f - 0.35f * e);
            core.rectTransform.sizeDelta = Vector2.one * 60f * pop;
            core.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -720f * t);

            trail += dt;
            while (trail > 0.018f)
            {
                trail -= 0.018f;
                AddParticle(glowSprite, p, Vector2.zero, Color.Lerp(orbColor, Color.white, 0.3f), 0.3f, 54f, 6f, 0f, 0f, 0f);
                if (Random.value < 0.45f)
                    AddParticle(starSprite, p, Random.insideUnitCircle * 90f, Color.white, 0.45f, 22f, 2f, Random.Range(-360f, 360f), 0f, 1.5f);
            }
            yield return null;
        }

        Release(orb);
        Release(core);
        Arrive(level);
    }

    private void Arrive(float level)
    {
        target = Mathf.Max(target, level);
        ghostLevel = Mathf.Max(ghostLevel, target);
        glowFlash = Mathf.Max(glowFlash, 1f);

        bar.DOComplete();
        bar.DOPunchScale(new Vector3(0.03f, 0.9f, 0f), 0.4f, 8, 0.5f).SetUpdate(true);
        if (tip != null)
        {
            tip.DOComplete();
            tip.DOPunchScale(Vector3.one * 1.1f, 0.4f, 6, 0.6f).SetUpdate(true);
        }

        Vector2 at = GhostTipPosition();
        Burst(at, Count(14), orbColor, 520f, 30f, 900f, 0.7f);
        Burst(at, Count(6), Color.white, 300f, 22f, 600f, 0.5f);
        AddParticle(ringSprite, at, Vector2.zero, orbColor, 0.4f, 40f, 220f, 0f, 0f, 0f);

        if (target >= 0.999f && !celebrating) StartCoroutine(Celebrate());
    }

    // ===================================================================== full meter

    private IEnumerator Celebrate()
    {
        celebrating = true;

        float wait = 0f;
        while (shown < 0.985f && wait < 0.6f) { wait += Time.unscaledDeltaTime; yield return null; }

        whiteFlash = 1f;
        glowFlash = 2.2f;
        Vector2 center = BarCenter();
        float width = bar.rect.width;

        AddParticle(ringSprite, center, Vector2.zero, goldColor, 0.7f, 80f, 1300f, 0f, 0f, 0f);
        AddParticle(ringSprite, center, Vector2.zero, Color.white, 0.5f, 60f, 800f, 0f, 0f, 0f);
        AddParticle(glowSprite, center, Vector2.zero, goldColor, 0.6f, 300f, 900f, 0f, 0f, 0f);

        int shower = Count(40);
        for (int i = 0; i < shower; i++)
        {
            var p = center + new Vector2(Random.Range(-0.5f, 0.5f) * width, 0f);
            var v = new Vector2(Random.Range(-160f, 160f), Random.Range(500f, 1300f));
            var c = Random.value < 0.5f ? goldColor : (Random.value < 0.5f ? orbColor : Color.white);
            AddParticle(starSprite, p, v, c, Random.Range(0.7f, 1.2f), Random.Range(26f, 48f), 4f, Random.Range(-540f, 540f), 1500f, 0.6f);
        }

        StartCoroutine(TitleSlam());
        yield return new WaitForSecondsRealtime(1.1f);

        celebrating = false;
        if (orbsInFlight == 0 && pendingLaunches == 0 && drainPending) StartDrain();
    }

    private IEnumerator TitleSlam()
    {
        if (string.IsNullOrEmpty(fullText)) yield break;

        var go = new GameObject("MeterTitle", typeof(RectTransform));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(fxLayer, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, titleScreenHeight);
        rt.sizeDelta = new Vector2(1000f, 220f);
        rt.anchoredPosition = Vector2.zero;

        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.font = titleFont != null ? titleFont : TMP_Settings.defaultFontAsset;
        if (titleMaterial != null) tmp.fontSharedMaterial = titleMaterial;
        tmp.text = fullText;
        tmp.fontSize = 150f;
        tmp.fontStyle = FontStyles.Bold;
        tmp.alignment = TextAlignmentOptions.Center;
        tmp.textWrappingMode = TextWrappingModes.NoWrap;
        tmp.raycastTarget = false;
        tmp.enableVertexGradient = true;
        tmp.colorGradient = new VertexGradient(Color.white, Color.white, goldColor, new Color(1f, 0.5f, 0.2f));

        Vector2 local = rt.anchoredPosition;
        // Sparkle bursts either side as it lands.
        var cg = go.AddComponent<CanvasGroup>();
        rt.localScale = Vector3.one * 2.8f;
        rt.localRotation = Quaternion.Euler(0f, 0f, -8f);
        var seq = DOTween.Sequence().SetUpdate(true);
        seq.Append(rt.DOScale(1f, 0.32f).SetEase(Ease.OutBack, 2.4f));
        seq.Join(rt.DOLocalRotate(Vector3.zero, 0.32f).SetEase(Ease.OutBack));
        seq.AppendCallback(() =>
        {
            Vector2 c = LayerPositionOf(rt);
            Burst(c + new Vector2(-380f, 0f), Count(12), goldColor, 600f, 34f, 700f, 0.7f);
            Burst(c + new Vector2(380f, 0f), Count(12), goldColor, 600f, 34f, 700f, 0.7f);
            AddParticle(ringSprite, c, Vector2.zero, Color.white, 0.45f, 120f, 1100f, 0f, 0f, 0f);
        });
        seq.Append(rt.DOPunchScale(Vector3.one * 0.08f, 0.5f, 6, 0.5f));
        seq.Append(rt.DOScale(1.35f, 0.25f).SetEase(Ease.InQuad));
        seq.Join(cg.DOFade(0f, 0.25f));
        yield return seq.WaitForCompletion();
        Destroy(go);
    }

    private void StartDrain()
    {
        drainPending = false;
        target = logical;
        ghostLevel = logical;
    }

    // ===================================================================== per-frame

    private void Update()
    {
        if (!built) return;
        float dt = Time.unscaledDeltaTime;

        // Fill: rises by catching up to the ghost, drains at a steady pace.
        if (shown < target)
            shown = Mathf.Min(target, shown + (target - shown) * (1f - Mathf.Exp(-fillCatchUp * dt)) + 0.05f * dt);
        else if (shown > target)
        {
            shown = Mathf.Max(target, shown - dt / Mathf.Max(0.05f, drainTime));
            emitTimer += dt;
            if (emitTimer > 0.03f && shown > 0.01f)
            {
                emitTimer = 0f;
                AddParticle(starSprite, TipPosition(), new Vector2(Random.Range(-80f, 80f), Random.Range(80f, 260f)),
                    fillGradient.Evaluate(shown), 0.5f, 26f, 4f, Random.Range(-360f, 360f), 500f, 0.5f);
            }
        }
        if (ghostLevel < shown) ghostLevel = shown;
        if (ghostLevel > target && shown >= target) ghostLevel = Mathf.Max(target, ghostLevel - dt * 2f);

        // Hot: sparks off the tip.
        if (shown >= hotThreshold && shown > target - 0.001f && !celebrating)
        {
            emitTimer += dt;
            if (emitTimer > 0.14f / Mathf.Max(0.2f, density))
            {
                emitTimer = 0f;
                AddParticle(starSprite, TipPosition(), new Vector2(Random.Range(-70f, 70f), Random.Range(140f, 300f)),
                    Random.value < 0.5f ? goldColor : Color.white, 0.6f, 24f, 4f, Random.Range(-300f, 300f), 300f, 0.8f);
            }
        }

        glowFlash = Mathf.Max(0f, glowFlash - dt * 2.4f);
        whiteFlash = Mathf.Max(0f, whiteFlash - dt * 3f);
        Apply(dt);
        TickParticles(dt);
    }

    private void Apply(float dt)
    {
        if (!built || fill == null) return;

        fill.anchorMax = new Vector2(shown, fill.anchorMax.y);
        fill.gameObject.SetActive(shown > 0.001f);

        Color baseCol = fillGradient.Evaluate(shown);
        float hot = Mathf.InverseLerp(hotThreshold, 1f, shown);
        float flicker = hot > 0f ? 0.12f * hot * (0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 14f)) : 0f;
        if (fillImage != null) fillImage.color = Color.Lerp(baseCol, Color.white, Mathf.Max(flicker, whiteFlash));

        if (ghost != null)
        {
            ghost.anchorMax = new Vector2(Mathf.Max(ghostLevel, shown), ghost.anchorMax.y);
            float a = Mathf.Clamp01((ghostLevel - shown) * 25f) * 0.9f;
            ghostImage.color = new Color(1f, 1f, 1f, a);
            ghost.gameObject.SetActive(a > 0.01f);
        }

        if (glowImage != null)
        {
            float breathe = hot > 0f ? (0.22f + 0.22f * Mathf.Sin(Time.unscaledTime * 6f)) * hot : 0f;
            float a = Mathf.Clamp01(Mathf.Max(breathe, glowFlash * 0.8f));
            var gc = Color.Lerp(baseCol, goldColor, Mathf.Clamp01(glowFlash - 1f));
            gc.a = a;
            glowImage.color = gc;
            glowRt.localScale = new Vector3(1f, 1f + 0.6f * Mathf.Clamp01(glowFlash - 0.5f), 1f);
        }

        if (shine != null && fill.gameObject.activeSelf)
        {
            float w = fill.rect.width;
            float speedUp = 1f + 1.5f * shown;
            shinePhase += dt * speedUp / Mathf.Max(0.2f, shinePeriod);
            if (shinePhase > 1f) shinePhase -= 1f;
            float sweep = Mathf.Clamp01(shinePhase * 1.6f); // the rest of the cycle is a pause
            float bandW = Mathf.Max(30f, bar.rect.height * 4f);
            shine.sizeDelta = new Vector2(bandW, 0f);
            shine.anchoredPosition = new Vector2(Mathf.Lerp(-bandW, w + bandW, sweep), 0f);
        }

        if (tip != null)
        {
            bool on = shown > 0.01f;
            if (tip.gameObject.activeSelf != on) tip.gameObject.SetActive(on);
            tip.anchorMin = tip.anchorMax = new Vector2(Mathf.Max(ghostLevel, shown), 0.5f);
            float pulse = 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 7f) + 0.4f * hot;
            tipGlow.rectTransform.localScale = Vector3.one * pulse;
            tipGlow.color = new Color(baseCol.r, baseCol.g, baseCol.b, 0.85f);
            tipStar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -Time.unscaledTime * 120f);
            tipStar.rectTransform.localScale = Vector3.one * (0.8f + 0.25f * Mathf.Sin(Time.unscaledTime * 11f) + 0.3f * hot);
        }
    }

    // ===================================================================== building

    private void Build()
    {
        if (built) return;
        if (fill == null) return;
        rootCanvas = GetComponentInParent<Canvas>();
        if (rootCanvas != null) rootCanvas = rootCanvas.rootCanvas;
        if (rootCanvas == null) return;
        cam = Camera.main;

        fillImage = fill.GetComponent<Image>();

        // Glow behind the bar.
        glowRt = NewRect("MeterGlow", bar);
        glowRt.SetSiblingIndex(0);
        glowRt.anchorMin = Vector2.zero; glowRt.anchorMax = Vector2.one;
        glowRt.offsetMin = new Vector2(-70f, -48f); glowRt.offsetMax = new Vector2(70f, 48f);
        glowImage = NewImage(glowRt, glowSprite, new Color(1f, 1f, 1f, 0f));

        // White ghost just behind the fill.
        ghost = NewRect("Ghost", bar);
        ghost.SetSiblingIndex(fill.GetSiblingIndex());
        ghost.anchorMin = fill.anchorMin; ghost.anchorMax = fill.anchorMax;
        ghost.offsetMin = fill.offsetMin; ghost.offsetMax = fill.offsetMax;
        ghostImage = NewImage(ghost, fillImage != null ? fillImage.sprite : null, new Color(1f, 1f, 1f, 0f));
        if (fillImage != null)
        {
            ghostImage.type = fillImage.type;
            ghostImage.pixelsPerUnitMultiplier = fillImage.pixelsPerUnitMultiplier;
        }

        // Shine band clipped to the fill.
        if (fill.GetComponent<RectMask2D>() == null) fill.gameObject.AddComponent<RectMask2D>();
        shine = NewRect("Shine", fill);
        shine.anchorMin = new Vector2(0f, 0f); shine.anchorMax = new Vector2(0f, 1f);
        shine.pivot = new Vector2(0.5f, 0.5f);
        shineImage = NewImage(shine, shineSprite, new Color(1f, 1f, 1f, 0.6f));

        // Tip spark at the end of the fill.
        tip = NewRect("Tip", bar);
        tip.sizeDelta = new Vector2(70f, 70f);
        tipGlow = NewImage(NewRect("TipGlow", tip, 70f), glowSprite, Color.white);
        tipStar = NewImage(NewRect("TipStar", tip, 40f), starSprite, Color.white);

        // Overlay layer for orbs, sparks and the title - above the HUD and board, below popups.
        var layerGo = new GameObject("MeterFXLayer", typeof(RectTransform));
        layerGo.layer = gameObject.layer;
        fxLayer = (RectTransform)layerGo.transform;
        fxLayer.SetParent(rootCanvas.transform, false);
        fxLayer.anchorMin = Vector2.zero; fxLayer.anchorMax = Vector2.one;
        fxLayer.offsetMin = fxLayer.offsetMax = Vector2.zero;
        var c = layerGo.AddComponent<Canvas>();
        c.overrideSorting = true;
        c.sortingOrder = 60;
        var group = layerGo.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        built = true;
        if (tickCount > 0) { int n = tickCount; tickCount = -1; EnsureTicks(n); }
    }

    private void EnsureTicks(float max)
    {
        int n = Mathf.RoundToInt(max);
        if (n == tickCount && built) return;
        tickCount = n;
        if (!built) return;

        foreach (var t in ticks) if (t != null) Destroy(t.gameObject);
        ticks.Clear();
        if (n < 2 || n > maxSegmentTicks) return;

        for (int i = 1; i < n; i++)
        {
            var t = NewRect("Tick" + i, bar);
            t.anchorMin = new Vector2((float)i / n, 0.15f);
            t.anchorMax = new Vector2((float)i / n, 0.85f);
            t.sizeDelta = new Vector2(3f, 0f);
            NewImage(t, null, new Color(0.06f, 0.02f, 0.12f, 0.55f));
            ticks.Add(t);
        }
        if (tip != null) tip.SetAsLastSibling();
    }

    private RectTransform NewRect(string name, Transform parent, float size = -1f)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null) Destroy(existing.gameObject);
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        if (size > 0f)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(size, size);
        }
        return rt;
    }

    private static Image NewImage(RectTransform rt, Sprite sprite, Color color)
    {
        var img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ===================================================================== particles

    private int Count(int n) => Mathf.Max(1, Mathf.RoundToInt(n * density));

    private void Burst(Vector2 at, int count, Color color, float speed, float size, float gravity, float life)
    {
        for (int i = 0; i < count; i++)
        {
            var dir = Random.insideUnitCircle.normalized;
            if (gravity > 0f) dir.y = Mathf.Abs(dir.y) * 0.8f + 0.3f; // fountain upward when it falls back
            AddParticle(starSprite, at, dir * speed * Random.Range(0.5f, 1.1f), color,
                life * Random.Range(0.7f, 1.2f), size * Random.Range(0.6f, 1.2f), 2f, Random.Range(-540f, 540f), gravity, 1.2f);
        }
    }

    private void AddParticle(Sprite sprite, Vector2 pos, Vector2 vel, Color color, float life, float size0, float size1,
        float spin, float gravity, float drag)
    {
        if (fxLayer == null || sprite == null) return;
        var img = Spawn(sprite, color, size0);
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(0f, 360f));
        particles.Add(new Particle
        {
            img = img, vel = vel, life = 0f, maxLife = Mathf.Max(0.05f, life),
            size0 = size0, size1 = size1, spin = spin, gravity = gravity, drag = drag, color = color
        });
    }

    private void TickParticles(float dt)
    {
        for (int i = particles.Count - 1; i >= 0; i--)
        {
            var p = particles[i];
            p.life += dt;
            float t = p.life / p.maxLife;
            if (t >= 1f || p.img == null)
            {
                if (p.img != null) Release(p.img);
                particles.RemoveAt(i);
                continue;
            }
            p.vel.y -= p.gravity * dt;
            p.vel *= 1f / (1f + p.drag * dt);
            var rt = p.img.rectTransform;
            rt.anchoredPosition += p.vel * dt;
            rt.localRotation *= Quaternion.Euler(0f, 0f, p.spin * dt);
            float s = Mathf.Lerp(p.size0, p.size1, 1f - (1f - t) * (1f - t));
            rt.sizeDelta = new Vector2(s, s);
            var c = p.color;
            c.a *= 1f - t * t;
            p.img.color = c;
        }
    }

    private Image Spawn(Sprite sprite, Color color, float size)
    {
        Image img = null;
        while (pool.Count > 0 && img == null) img = pool.Pop();
        if (img == null)
        {
            var go = new GameObject("fx", typeof(RectTransform));
            go.layer = gameObject.layer;
            go.transform.SetParent(fxLayer, false);
            img = go.AddComponent<Image>();
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        }
        img.gameObject.SetActive(true);
        img.transform.SetAsLastSibling();
        img.sprite = sprite;
        img.color = color;
        img.rectTransform.sizeDelta = new Vector2(size, size);
        img.rectTransform.localRotation = Quaternion.identity;
        return img;
    }

    private void Release(Image img)
    {
        if (img == null) return;
        img.gameObject.SetActive(false);
        pool.Push(img);
    }

    // ===================================================================== positions (fxLayer space, centre-anchored)

    private Vector2 TipPosition() => BarPoint(Mathf.Max(shown, 0.001f));
    private Vector2 GhostTipPosition() => BarPoint(Mathf.Max(ghostLevel, shown, 0.001f));
    private Vector2 BarCenter() => BarPoint(0.5f);

    private Vector2 BarPoint(float x01)
    {
        if (fxLayer == null) return Vector2.zero;
        var r = bar.rect;
        var local = new Vector3(Mathf.Lerp(r.xMin, r.xMax, x01), r.center.y, 0f);
        Vector3 world = bar.TransformPoint(local);
        Vector3 inLayer = fxLayer.InverseTransformPoint(world);
        return (Vector2)inLayer - fxLayer.rect.center;
    }

    private Vector2 LayerPositionOf(RectTransform rt)
    {
        Vector3 inLayer = fxLayer.InverseTransformPoint(rt.TransformPoint(rt.rect.center));
        return (Vector2)inLayer - fxLayer.rect.center;
    }

    private bool TryWorldToLayer(Vector3 world, out Vector2 pos)
    {
        pos = Vector2.zero;
        if (cam == null) cam = Camera.main;
        if (cam == null || fxLayer == null) return false;
        Vector2 screen = cam.WorldToScreenPoint(world);
        var uiCam = rootCanvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : rootCanvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(fxLayer, screen, uiCam, out var local)) return false;
        pos = local - fxLayer.rect.center;
        return true;
    }

    private static Vector2 Bezier(Vector2 a, Vector2 b, Vector2 c, float t)
    {
        float u = 1f - t;
        return u * u * a + 2f * u * t * b + t * t * c;
    }
}
