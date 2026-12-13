using System.Collections;
using UnityEngine;

/// <summary>
/// Slot-machine style particle effects, driven entirely by game events (nothing calls this):
///  - every matched tile bursts into a glow + sparks in its own colour
///  - a new special tile twinkles; setting one off fires a shockwave ring, a star burst and a
///    small screen shake (rainbow stars for a "Wonky" proc)
///  - 3+ chain combos fire confetti cannons from the bottom corners (bigger chains = more, + shake)
///  - clearing a Madness Symbol bursts purple
///  - coins earned sparkle at the coin counter; hearts lost/gained flash at the hearts (+ shake)
///  - a completed bonus objective throws gold stars
///  - clearing a stage rains confetti from the top and fountains coins from the board
///
/// The particle systems are built in code on Awake (no prefabs) and reused for every burst.
/// Everything runs on real time, so effects keep moving during popup slow-mo.
/// Added and wired by Kiflo > Make It Pop.
/// </summary>
public partial class MatchFX : MonoBehaviour
{
    [Header("Materials (created by Kiflo > Make It Pop)")]
    [SerializeField] private Material glowMaterial;
    [SerializeField] private Material starMaterial;
    [SerializeField] private Material ringMaterial;
    [SerializeField] private Material confettiMaterial;
    [SerializeField] private Material coinMaterial;

    [Header("References (auto-found if empty)")]
    [SerializeField] private Board board;
    [SerializeField] private Camera cam;
    [Tooltip("HUD coin counter - coin sparkles appear here.")]
    [SerializeField] private RectTransform coinAnchor;
    [Tooltip("HUD hearts - damage/heal flashes appear here.")]
    [SerializeField] private RectTransform heartsAnchor;
    [Tooltip("HUD bonus objectives - completion stars appear here.")]
    [SerializeField] private RectTransform objectivesAnchor;

    [Header("Tile colours (Red, Blue, Green, Yellow, Purple)")]
    [SerializeField] private Color[] symbolColors =
    {
        new Color(1f, 0.36f, 0.30f), new Color(0.40f, 0.76f, 1f), new Color(0.56f, 1f, 0.36f),
        new Color(1f, 0.86f, 0.30f), new Color(0.82f, 0.46f, 1f)
    };
    [SerializeField] private Color[] confettiColors =
    {
        new Color(1f, 0.3f, 0.35f), new Color(1f, 0.82f, 0.2f), new Color(0.3f, 0.85f, 1f),
        new Color(0.5f, 1f, 0.4f), new Color(0.9f, 0.45f, 1f), Color.white
    };

    [Header("Move hint")]
    [SerializeField] private Color hintColor = new Color(1f, 0.85f, 0.35f);
    [Tooltip("Seconds per hint pulse - keep equal to the Symbol prefab's Hint Pulse Cycle Duration so the glow breathes with the tiles.")]
    [Min(0.1f)] [SerializeField] private float hintCycle = 0.6f;
    [Tooltip("Little lights that travel between the two tiles, showing the swap direction.")]
    [Min(0)] [SerializeField] private int hintStreakDots = 3;

    [Header("Amounts")]
    [Tooltip("Scales every particle count. Lower it on weak phones.")]
    [Range(0f, 2f)] [SerializeField] private float density = 1f;
    [Tooltip("Scales every screen shake. 0 = no shake.")]
    [Range(0f, 2f)] [SerializeField] private float shakeStrength = 1f;
    [Tooltip("Smallest chain that fires confetti.")]
    [Min(2)] [SerializeField] private int confettiChain = 3;

    private ParticleSystem glow, sparks, rings, confetti, coins;
    private int sortingLayerId;
    private int sortingOrder = 50;
    private Coroutine shakeRoutine;
    private Vector3 camRest;
    private float shakeAmp;
    private float shakeEnd;
    private float shakeLength;
    private int lastHealth = -1;
    private Coroutine hintRoutine;
    private static readonly Color Gold = new Color(1f, 0.84f, 0.3f);

    // ---------- Setup ----------

    private void Awake()
    {
        if (board == null) board = FindAnyObjectByType<Board>();
        if (cam == null) cam = Camera.main;
        ResolveSorting();
        // Core Ignite/Combine visuals live in their own component; make sure one exists.
        if (FindAnyObjectByType<IgniteCombineVisualizer>() == null) gameObject.AddComponent<IgniteCombineVisualizer>();

        glow = Make("FX Glow", glowMaterial, 0f, Curve(0.6f, 1f, 1f, 1.15f), true, false, sortingOrder);
        sparks = Make("FX Sparks", starMaterial, 0.6f, Curve(1f, 0.9f, 0.6f, 0f), true, true, sortingOrder + 1);
        rings = Make("FX Rings", ringMaterial, 0f, Curve(0.15f, 0.7f, 0.95f, 1.1f), true, false, sortingOrder + 1);
        confetti = Make("FX Confetti", confettiMaterial, 0.9f, null, true, true, sortingOrder + 2);
        coins = Make("FX Coins", coinMaterial, 1.6f, null, true, true, sortingOrder + 2);
    }

    /// <summary>Draw above the tiles: same sorting layer as the symbol sprites, higher order.</summary>
    private void ResolveSorting()
    {
        var symbol = FindAnyObjectByType<Symbol>();
        var sr = symbol != null ? symbol.GetComponentInChildren<SpriteRenderer>() : null;
        if (sr != null)
        {
            sortingLayerId = sr.sortingLayerID;
            sortingOrder = sr.sortingOrder + 40;
            return;
        }
        foreach (var layer in SortingLayer.layers)
            if (layer.name == "Symbols") sortingLayerId = layer.id;
    }

    private static AnimationCurve Curve(float a, float b, float c, float d) =>
        new AnimationCurve(new Keyframe(0f, a), new Keyframe(0.3f, b), new Keyframe(0.7f, c), new Keyframe(1f, d));

    private ParticleSystem Make(string name, Material mat, float gravity, AnimationCurve size, bool fade, bool spin, int order)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true;
        main.maxParticles = 2000;
        main.gravityModifier = gravity;
        main.startSpeed = 0f;
        main.startLifetime = 0.6f;
        main.startSize = 0.3f;

        var emission = ps.emission;
        emission.enabled = false; // every particle is emitted by hand (Burst)
        var shape = ps.shape;
        shape.enabled = false;

        if (size != null)
        {
            var sol = ps.sizeOverLifetime;
            sol.enabled = true;
            sol.size = new ParticleSystem.MinMaxCurve(1f, size);
        }
        if (fade)
        {
            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }
        if (spin)
        {
            var limit = ps.limitVelocityOverLifetime;
            limit.enabled = true;
            limit.dampen = 0.08f;
            limit.limit = 6f;
        }

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = mat;
        r.sortingLayerID = sortingLayerId;
        r.sortingOrder = order;

        if (mat == null) Debug.LogWarning($"[MatchFX] '{name}' has no material - run Kiflo > Make It Pop.");
        ps.Play();
        return ps;
    }

    // ---------- Events ----------

    private void OnEnable()
    {
        EventBus.Subscribe<SymbolMatchedEvent>(OnSymbolMatched);
        EventBus.Subscribe<SpecialSymbolCreatedEvent>(OnSpecialCreated);
        EventBus.Subscribe<SpecialSymbolMatchedEvent>(OnSpecialMatched);
        EventBus.Subscribe<ChainMatchedEvent>(OnChain);
        EventBus.Subscribe<MadnessSymbolClearedEvent>(OnMadnessCleared);
        EventBus.Subscribe<CurrencyChangedEvent>(OnCurrency);
        EventBus.Subscribe<HealthChangedEvent>(OnHealth);
        EventBus.Subscribe<BonusObjectiveCompletedEvent>(OnObjective);
        EventBus.Subscribe<GameStateChangedEvent>(OnState);
        EventBus.Subscribe<HintShownEvent>(OnHintShown);
        EventBus.Subscribe<HintClearedEvent>(OnHintCleared);
        EnablePowerupFX();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<SymbolMatchedEvent>(OnSymbolMatched);
        EventBus.Unsubscribe<SpecialSymbolCreatedEvent>(OnSpecialCreated);
        EventBus.Unsubscribe<SpecialSymbolMatchedEvent>(OnSpecialMatched);
        EventBus.Unsubscribe<ChainMatchedEvent>(OnChain);
        EventBus.Unsubscribe<MadnessSymbolClearedEvent>(OnMadnessCleared);
        EventBus.Unsubscribe<CurrencyChangedEvent>(OnCurrency);
        EventBus.Unsubscribe<HealthChangedEvent>(OnHealth);
        EventBus.Unsubscribe<BonusObjectiveCompletedEvent>(OnObjective);
        EventBus.Unsubscribe<GameStateChangedEvent>(OnState);
        EventBus.Unsubscribe<HintShownEvent>(OnHintShown);
        EventBus.Unsubscribe<HintClearedEvent>(OnHintCleared);
        DisablePowerupFX();
        StopHint();
        StopShake();
    }

    private void OnSymbolMatched(SymbolMatchedEvent evt)
    {
        Vector3 p = Cell(evt.Position);
        Color c = ColorFor(evt.Type);
        Emit(glow, p, 1, c, 0f, 0f, 1.1f, 1.4f, 0.3f, 0.4f);
        Emit(sparks, p, 6, Color.Lerp(c, Color.white, 0.35f), 2f, 4.5f, 0.15f, 0.3f, 0.35f, 0.6f);
    }

    private void OnSpecialCreated(SpecialSymbolCreatedEvent evt)
    {
        Vector3 p = Cell(evt.Position);
        Emit(rings, p, 1, Gold, 0f, 0f, 1.6f, 1.6f, 0.45f, 0.45f);
        Emit(sparks, p, 10, Gold, 0.6f, 1.8f, 0.2f, 0.4f, 0.6f, 0.9f);
    }

    private void OnSpecialMatched(SpecialSymbolMatchedEvent evt)
    {
        Vector3 p = Cell(evt.Position);
        bool wonky = evt.IsWonkyProc;
        Emit(rings, p, 1, wonky ? new Color(0.7f, 0.5f, 1f) : Color.white, 0f, 0f, 4.5f, 4.5f, 0.5f, 0.5f);
        Emit(glow, p, 1, Gold, 0f, 0f, 3f, 3f, 0.35f, 0.35f);
        for (int i = 0; i < 24 * density; i++)
            EmitOne(sparks, p, wonky ? Color.HSVToRGB(Random.value, 0.6f, 1f) : Gold, 3f, 7f, 0.25f, 0.5f, 0.5f, 0.9f);

        if (evt.AffectedCells != null)
            foreach (var cell in evt.AffectedCells)
                Emit(sparks, Cell(cell), 2, Color.white, 1f, 2.5f, 0.15f, 0.25f, 0.3f, 0.5f);
        Shake(0.18f, 0.12f);
    }

    private void OnChain(ChainMatchedEvent evt)
    {
        if (evt.ChainCount < confettiChain || cam == null) return;
        int count = Mathf.Min(90, 12 * evt.ChainCount);
        ConfettiCannons(count);
        if (evt.ChainCount >= confettiChain + 2) Shake(0.22f, 0.1f);
    }

    private void OnMadnessCleared(MadnessSymbolClearedEvent evt)
    {
        Vector3 p = Cell(evt.Position);
        var purple = new Color(0.8f, 0.35f, 1f);
        Emit(rings, p, 1, purple, 0f, 0f, 2.6f, 2.6f, 0.45f, 0.45f);
        Emit(glow, p, 1, purple, 0f, 0f, 2f, 2f, 0.4f, 0.4f);
        Emit(sparks, p, 16, new Color(0.9f, 0.6f, 1f), 2f, 5f, 0.2f, 0.4f, 0.5f, 0.8f);
    }

    private void OnCurrency(CurrencyChangedEvent evt)
    {
        if (evt.Delta <= 0 || evt.Reason == "init" || evt.Reason == "new run" || coinAnchor == null) return;
        if (!coinAnchor.gameObject.activeInHierarchy) return;
        Vector3 p = UiToWorld(coinAnchor, 0.9f); // coins are right-aligned
        int n = Mathf.Clamp(3 + evt.Delta / 4, 3, 14);
        Emit(coins, p, n, Color.white, 2f, 4f, 0.22f, 0.32f, 0.6f, 0.9f, new Vector2(0f, 1.2f));
        Emit(sparks, p, 5, Gold, 1f, 2.5f, 0.15f, 0.25f, 0.4f, 0.6f);
    }

    private void OnHealth(HealthChangedEvent evt)
    {
        int last = lastHealth;
        lastHealth = evt.CurrentHealth;
        if (last < 0 || evt.CurrentHealth == last || heartsAnchor == null) return;

        Vector3 p = UiToWorld(heartsAnchor, 0.12f); // hearts are left-aligned
        if (evt.CurrentHealth < last)
        {
            Emit(sparks, p, 14, new Color(1f, 0.25f, 0.3f), 2f, 5f, 0.2f, 0.35f, 0.4f, 0.7f);
            Emit(glow, p, 1, new Color(1f, 0.2f, 0.25f), 0f, 0f, 1.8f, 1.8f, 0.35f, 0.35f);
            Shake(0.3f, 0.2f);
        }
        else
        {
            Emit(sparks, p, 10, new Color(1f, 0.55f, 0.7f), 0.8f, 2f, 0.2f, 0.3f, 0.6f, 0.9f, new Vector2(0f, 1f));
        }
    }

    private void OnObjective(BonusObjectiveCompletedEvent evt)
    {
        if (objectivesAnchor == null || !objectivesAnchor.gameObject.activeInHierarchy) return;
        Vector3 p = UiToWorld(objectivesAnchor, 0.3f);
        Emit(sparks, p, 18, Gold, 1.5f, 4f, 0.25f, 0.45f, 0.6f, 1f, new Vector2(0f, 0.8f));
    }

    private void OnState(GameStateChangedEvent evt)
    {
        // Stage won: confetti rain + coin fountain while the board is still on screen.
        if (evt.Current != GameManager.GameplayState.StageClearing || evt.Previous == GameManager.GameplayState.Popup) return;
        var health = FindAnyObjectByType<PlayerHealth>();
        if (health != null && health.CurrentHealth <= 0) return; // StageClearing is also the game-over lockout
        ConfettiRain(70);
        if (board != null)
        {
            Vector3 center = Cell(new Vector2Int(board.Width / 2, board.Height / 2));
            Emit(coins, center, 26, Color.white, 4f, 8f, 0.3f, 0.45f, 1.2f, 1.6f, new Vector2(0f, 1.6f));
            Emit(rings, center, 1, Gold, 0f, 0f, 7f, 7f, 0.6f, 0.6f);
        }
    }

    // ---------- Move hint ----------

    private void OnHintShown(HintShownEvent evt)
    {
        StopHint();
        hintRoutine = StartCoroutine(HintRoutine(Cell(evt.From), Cell(evt.To), Mathf.Max(1, evt.Loops)));
    }

    private void OnHintCleared(HintClearedEvent evt) => StopHint();

    private void StopHint()
    {
        if (hintRoutine != null) StopCoroutine(hintRoutine);
        hintRoutine = null;
    }

    /// <summary>
    /// One burst per tile pulse: a soft gold glow breathes under both tiles, a ring ripples out
    /// from each, small lights travel between them in both directions (the swap to make), and a
    /// couple of twinkles sparkle on the edge they share. Particles only - the tiles themselves
    /// are never moved, so this can't interfere with the player's swipe.
    /// </summary>
    private IEnumerator HintRoutine(Vector3 a, Vector3 b, int loops)
    {
        Vector3 mid = (a + b) * 0.5f;
        Vector3 along = b - a;
        Vector3 across = new Vector3(-along.y, along.x, 0f).normalized;
        float travel = hintCycle * 0.8f;

        for (int i = 0; i < loops; i++)
        {
            EmitOne(glow, a, hintColor, 0f, 0f, 1.45f, 1.45f, hintCycle, hintCycle);
            EmitOne(glow, b, hintColor, 0f, 0f, 1.45f, 1.45f, hintCycle, hintCycle);
            EmitOne(rings, a, new Color(hintColor.r, hintColor.g, hintColor.b, 0.7f), 0f, 0f, 1.5f, 1.5f, hintCycle, hintCycle);
            EmitOne(rings, b, new Color(hintColor.r, hintColor.g, hintColor.b, 0.7f), 0f, 0f, 1.5f, 1.5f, hintCycle, hintCycle);

            for (int k = 0; k < hintStreakDots; k++)
            {
                float lead = k / (float)Mathf.Max(1, hintStreakDots) * 0.35f; // staggered along the path
                float life = travel * (1f - lead);
                StreakDot(a + along * lead, b, life);
                StreakDot(b - along * lead, a, life);
            }

            for (int k = 0; k < 2; k++)
                EmitOne(sparks, mid + across * Random.Range(-0.45f, 0.45f), Color.white, 0.2f, 0.6f, 0.18f, 0.28f, 0.4f, 0.6f);

            float t = 0f;
            while (t < hintCycle)
            {
                t += Time.unscaledDeltaTime;
                yield return null;
            }
        }
        hintRoutine = null;
    }

    private void StreakDot(Vector3 from, Vector3 to, float life)
    {
        if (glow == null || life <= 0.01f) return;
        var ep = new ParticleSystem.EmitParams
        {
            position = from,
            velocity = (to - from) / life,
            startColor = Color.Lerp(hintColor, Color.white, 0.4f),
            startSize = 0.28f,
            startLifetime = life
        };
        glow.Emit(ep, 1);
    }

    // ---------- Effects ----------

    private void ConfettiCannons(int count)
    {
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        Vector3 left = new Vector3(c.x - w * 0.95f, c.y - h * 0.85f, 0f);
        Vector3 right = new Vector3(c.x + w * 0.95f, c.y - h * 0.85f, 0f);
        int each = Mathf.RoundToInt(count * density * 0.5f);
        for (int i = 0; i < each; i++)
        {
            EmitConfetti(left, new Vector2(Random.Range(0.25f, 0.7f), 1f).normalized * Random.Range(7f, 12f));
            EmitConfetti(right, new Vector2(Random.Range(-0.7f, -0.25f), 1f).normalized * Random.Range(7f, 12f));
        }
    }

    private void ConfettiRain(int count)
    {
        if (cam == null) return;
        float h = cam.orthographicSize, w = h * cam.aspect;
        Vector3 c = cam.transform.position;
        int n = Mathf.RoundToInt(count * density);
        for (int i = 0; i < n; i++)
        {
            var p = new Vector3(c.x + Random.Range(-w, w), c.y + h + Random.Range(0f, 2f), 0f);
            EmitConfetti(p, new Vector2(Random.Range(-1f, 1f), Random.Range(-3f, -1f)));
        }
    }

    private void EmitConfetti(Vector3 pos, Vector2 velocity)
    {
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = velocity,
            startColor = confettiColors[Random.Range(0, confettiColors.Length)],
            startSize = Random.Range(0.22f, 0.36f),
            startLifetime = Random.Range(2.2f, 3.2f),
            rotation = Random.Range(0f, 360f),
            angularVelocity = Random.Range(-540f, 540f)
        };
        confetti.Emit(ep, 1);
    }

    private void Emit(ParticleSystem ps, Vector3 pos, int count, Color color, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float lifeMin, float lifeMax, Vector2 bias = default)
    {
        int n = count <= 1 ? count : Mathf.Max(1, Mathf.RoundToInt(count * density));
        for (int i = 0; i < n; i++) EmitOne(ps, pos, color, speedMin, speedMax, sizeMin, sizeMax, lifeMin, lifeMax, bias);
    }

    private void EmitOne(ParticleSystem ps, Vector3 pos, Color color, float speedMin, float speedMax,
        float sizeMin, float sizeMax, float lifeMin, float lifeMax, Vector2 bias = default)
    {
        if (ps == null) return;
        float a = Random.Range(0f, Mathf.PI * 2f);
        Vector2 dir = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) + bias;
        var ep = new ParticleSystem.EmitParams
        {
            position = pos,
            velocity = (Vector3)(dir * Random.Range(speedMin, speedMax)),
            startColor = color,
            startSize = Random.Range(sizeMin, sizeMax),
            startLifetime = Random.Range(lifeMin, lifeMax),
            rotation = Random.Range(0f, 360f),
            angularVelocity = Random.Range(-200f, 200f)
        };
        ps.Emit(ep, 1);
    }

    // ---------- Screen shake ----------

    private void Shake(float duration, float amplitude)
    {
        if (cam == null || shakeStrength <= 0f) return;
        shakeAmp = Mathf.Max(shakeRoutine != null ? shakeAmp : 0f, amplitude * shakeStrength);
        shakeLength = duration;
        shakeEnd = Time.unscaledTime + duration;
        if (shakeRoutine == null)
        {
            camRest = cam.transform.localPosition;
            shakeRoutine = StartCoroutine(ShakeRoutine());
        }
    }

    private IEnumerator ShakeRoutine()
    {
        while (Time.unscaledTime < shakeEnd && cam != null)
        {
            float k = Mathf.Clamp01((shakeEnd - Time.unscaledTime) / Mathf.Max(0.01f, shakeLength));
            Vector2 o = Random.insideUnitCircle * shakeAmp * k;
            cam.transform.localPosition = camRest + new Vector3(o.x, o.y, 0f);
            yield return null;
        }
        StopShake();
    }

    private void StopShake()
    {
        if (shakeRoutine != null) StopCoroutine(shakeRoutine);
        if (shakeRoutine != null && cam != null) cam.transform.localPosition = camRest;
        shakeRoutine = null;
        shakeAmp = 0f;
    }

    // ---------- Helpers ----------

    private Vector3 Cell(Vector2Int p) => board != null ? board.GridToWorldPosition(p.x, p.y) : new Vector3(p.x, p.y, 0f);

    private Color ColorFor(SymbolType type)
    {
        int i = (int)type;
        return symbolColors != null && i >= 0 && i < symbolColors.Length ? symbolColors[i] : Color.white;
    }

    private readonly Vector3[] corners = new Vector3[4];

    /// <summary>World point (z = 0) under a Screen Space - Overlay UI element, at `xFraction`
    /// across its width (0 = left edge, 1 = right edge), vertically centred.</summary>
    private Vector3 UiToWorld(RectTransform rt, float xFraction)
    {
        if (cam == null) return Vector3.zero;
        rt.GetWorldCorners(corners); // overlay canvas: these are screen pixels
        Vector3 screen = Vector3.Lerp(corners[0], corners[2], 0.5f);
        screen.x = Mathf.Lerp(corners[0].x, corners[2].x, xFraction);
        var world = cam.ScreenToWorldPoint(new Vector3(screen.x, screen.y, -cam.transform.position.z));
        world.z = 0f;
        return world;
    }
}
