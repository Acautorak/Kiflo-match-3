using UnityEngine;

/// <summary>
/// Slot-style highlight behind special tiles (Row/Column clear, Bomb, Colour clear) and Oddballs
/// (Madness Symbols): a soft glow, spinning light rays that spill onto the neighbouring tiles, a
/// coloured plate and a bevelled frame with corner studs - all drawn between the tile's own
/// background and its art, so the art stays on top.
///
/// - Specials: gold frame, plate + rays in the special's own colour (so you can tell which colour
///   a special carries). Bomb flickers like fire, Colour clear's rays cycle through the rainbow.
/// - Oddballs: neon pink frame on a deep purple plate. Boss-only ones (name contains "Boss") use a
///   red danger look with a faster pulse.
/// - Pops in when a tile becomes special/Oddball; follows the tile's fades and squashes.
///
/// - Oddballs: their icon (the Madness overlay) is fitted inside the plate, and while Oddballs
///   are wildcards the plain symbol underneath is hidden - it used to peek out behind the icon.
/// - Sorting: a highlighted tile's art is lifted one order above normal tiles' art, so a special
///   or Oddball always draws over a normal neighbour when they overlap (falling, swapping, merging)
///   instead of flickering. Its own layers each get a separate order + a tiny depth step, so the
///   glow and rays never fight either.
/// Lives on the Symbol prefab root. Watches the Symbol's state each frame (cheap) instead of being
/// called by it, so pooling, spawning, conversion and save-resume all just work.
/// </summary>
[DisallowMultipleComponent]
public class SymbolHighlight : MonoBehaviour
{
    [SerializeField] private Symbol symbol;
    [Tooltip("The tile's main art renderer (the 'Foreground' child). Layers sort just below it and fade with it.")]
    [SerializeField] private SpriteRenderer art;

    [Header("Sprites")]
    [SerializeField] private Sprite glowSprite;
    [SerializeField] private Sprite raysSprite;
    [SerializeField] private Sprite plateSprite;
    [SerializeField] private Sprite frameSprite;
    [Tooltip("Optional additive material for the glow (Kiflo/FX Additive). Empty = normal blending.")]
    [SerializeField] private Material glowMaterial;

    [Tooltip("The Madness icon renderer (the 'MadnessOverlay' child). Found automatically if empty.")]
    [SerializeField] private SpriteRenderer madnessIcon;

    [Header("Oddball icon")]
    [Tooltip("Oddball icon size in cells (fits inside the plate).")]
    [SerializeField] private float oddballIconSize = 0.76f;
    [Tooltip("Hide the plain symbol under an Oddball's icon while Oddballs match as wildcards (its colour doesn't matter then).")]
    [SerializeField] private bool hideBaseUnderOddball = true;

    [Header("What gets highlighted")]
    [SerializeField] private bool highlightSpecials = true;
    [SerializeField] private bool highlightOddballs = true;

    [Header("Sizes (in cells)")]
    [SerializeField] private float plateSize = 0.94f;
    [SerializeField] private float frameSize = 0.98f;
    [SerializeField] private float raysSize = 1.7f;
    [SerializeField] private float glowSize = 1.9f;

    [Header("Colours")]
    [Tooltip("Plate + ray colour per SymbolType: Red, Blue, Green, Yellow, Purple.")]
    [SerializeField] private Color[] typeColors =
    {
        new Color(1f, 0.27f, 0.22f), new Color(0.25f, 0.55f, 1f), new Color(0.3f, 0.9f, 0.35f),
        new Color(1f, 0.82f, 0.2f), new Color(0.75f, 0.35f, 1f)
    };
    [SerializeField] private Color specialFrame = new Color(1f, 0.78f, 0.3f);
    [SerializeField] private Color bombRays = new Color(1f, 0.55f, 0.15f);
    [SerializeField] private Color oddballPlate = new Color(0.55f, 0.18f, 0.75f);
    [SerializeField] private Color oddballFrame = new Color(1f, 0.5f, 0.95f);
    [SerializeField] private Color oddballRays = new Color(1f, 0.3f, 0.9f);
    [SerializeField] private Color bossPlate = new Color(0.6f, 0.08f, 0.08f);
    [SerializeField] private Color bossFrame = new Color(1f, 0.35f, 0.25f);
    [SerializeField] private Color bossRays = new Color(1f, 0.2f, 0.1f);

    [Header("Motion")]
    [SerializeField, Range(0f, 1f)] private float raysAlpha = 0.6f;
    [SerializeField, Range(0f, 1f)] private float glowAlpha = 0.5f;
    [Tooltip("Degrees per second.")]
    [SerializeField] private float raySpeed = 35f;
    [Tooltip("Glow/ray breathing, cycles per second.")]
    [SerializeField] private float pulseSpeed = 1.6f;
    [SerializeField] private float popInTime = 0.4f;

    private enum Mode { None, Special, Oddball }

    private Transform root;
    private SpriteRenderer glow, rays, plate, frame;
    private Mode mode = Mode.None;
    private SpecialType shownSpecial;
    private SymbolType shownType;
    private MadnessSymbolDefinition shownDef;
    private bool isBoss;
    private float appear = 1f;
    private float seed;
    private float rayAngle;
    private int artBaseOrder;
    private bool artLifted;
    private bool artHidden;
    private Vector3 iconBaseScale = Vector3.one;
    private bool iconFitted;

    private void Awake()
    {
        if (symbol == null) symbol = GetComponent<Symbol>();
        if (art == null)
        {
            var fg = transform.Find("Foreground");
            if (fg != null) art = fg.GetComponent<SpriteRenderer>();
        }
        if (art != null) artBaseOrder = art.sortingOrder;
        if (madnessIcon == null)
        {
            var mo = transform.Find("MadnessOverlay");
            if (mo != null) madnessIcon = mo.GetComponent<SpriteRenderer>();
        }
        if (madnessIcon != null) iconBaseScale = madnessIcon.transform.localScale;
        seed = Random.value * 10f;
        rayAngle = Random.value * 360f;
    }

    private void OnDisable()
    {
        // Pooled: come back clean.
        mode = Mode.None;
        LiftArt(false);
        OddballArt(false);
        if (root != null) root.gameObject.SetActive(false);
    }

    /// <summary>Oddball look: icon fitted inside the plate, plain symbol underneath hidden (wildcards).</summary>
    private void OddballArt(bool on)
    {
        bool fit = on && madnessIcon != null && madnessIcon.sprite != null;
        if (fit)
        {
            Vector3 size = madnessIcon.sprite.bounds.size;
            float max = Mathf.Max(size.x, size.y);
            if (max > 0.0001f) madnessIcon.transform.localScale = Vector3.one * (oddballIconSize / max);
            iconFitted = true;
        }
        else if (iconFitted && madnessIcon != null)
        {
            madnessIcon.transform.localScale = iconBaseScale;
            iconFitted = false;
        }

        bool wildcards = Board.Instance == null || Board.Instance.TreatMadnessSymbolsAsWildcards;
        bool hide = fit && hideBaseUnderOddball && wildcards;
        if (art != null && hide != artHidden)
        {
            art.enabled = !hide;
            artHidden = hide;
        }
    }

    /// <summary>Highlighted tiles' art sits one order above normal tiles' art.</summary>
    private void LiftArt(bool lift)
    {
        if (art == null || artLifted == lift) return;
        artLifted = lift;
        art.sortingOrder = artBaseOrder + (lift ? 1 : 0);
    }

    private void LateUpdate()
    {
        if (symbol == null) return;

        Mode want = Mode.None;
        if (highlightSpecials && symbol.Special != SpecialType.None) want = Mode.Special;
        else if (highlightOddballs && symbol.IsMadness) want = Mode.Oddball;

        if (want != mode || symbol.Special != shownSpecial || symbol.Type != shownType || symbol.MadnessDefinition != shownDef)
            Restyle(want);

        if (mode == Mode.None) return;
        Animate(Time.deltaTime);
    }

    private void Restyle(Mode want)
    {
        bool wasOff = mode == Mode.None;
        mode = want;
        shownSpecial = symbol.Special;
        shownType = symbol.Type;
        shownDef = symbol.MadnessDefinition;
        isBoss = shownDef != null && shownDef.name.Contains("Boss");

        LiftArt(mode != Mode.None);
        OddballArt(mode == Mode.Oddball);
        if (mode == Mode.None)
        {
            if (root != null) root.gameObject.SetActive(false);
            return;
        }

        Build();
        root.gameObject.SetActive(true);
        if (wasOff) appear = 0f;

        Color plateCol, frameCol;
        if (mode == Mode.Special)
        {
            plateCol = TypeColor(shownType) * 0.9f;
            frameCol = specialFrame;
        }
        else if (isBoss)
        {
            plateCol = bossPlate;
            frameCol = bossFrame;
        }
        else
        {
            plateCol = oddballPlate;
            frameCol = oddballFrame;
        }
        plateCol.a = 1f;
        frameCol.a = 1f;
        plate.color = plateCol;
        frame.color = frameCol;
    }

    private void Animate(float dt)
    {
        float t = Time.time;
        appear = Mathf.Min(1f, appear + dt / Mathf.Max(0.01f, popInTime));
        float pop = EaseOutBack(appear);
        float artAlpha = art != null ? art.color.a : 1f;

        // Keep just under the art, even if something re-sorts the tile (e.g. a swap).
        if (art != null)
        {
            int baseOrder = art.sortingOrder;
            int layer = art.sortingLayerID;
            // One order each (glow and rays used to share one and flickered against each other).
            Sort(frame, layer, baseOrder - 1);
            Sort(plate, layer, baseOrder - 2);
            Sort(rays, layer, baseOrder - 3);
            Sort(glow, layer, baseOrder - 4);
        }

        float speed = isBoss ? pulseSpeed * 2.2f : pulseSpeed;
        float pulse = 0.5f + 0.5f * Mathf.Sin((t * speed + seed) * Mathf.PI * 2f);

        Color rayCol;
        float glowMul = 1f;
        if (mode == Mode.Oddball) rayCol = isBoss ? bossRays : oddballRays;
        else
        {
            switch (shownSpecial)
            {
                case SpecialType.Bomb:
                    rayCol = bombRays;
                    glowMul = 0.75f + 0.5f * Mathf.PerlinNoise(t * 7f, seed); // fire flicker
                    break;
                case SpecialType.ColorClear:
                    rayCol = Color.HSVToRGB(Mathf.Repeat(t * 0.3f + seed, 1f), 0.75f, 1f); // disco
                    break;
                default:
                    rayCol = TypeColor(shownType);
                    break;
            }
        }

        // Rays spin (Oddballs the other way, slower) and breathe.
        float dir = mode == Mode.Oddball ? -0.6f : 1f;
        rayAngle += raySpeed * dir * dt;
        rays.transform.localRotation = Quaternion.Euler(0f, 0f, rayAngle);
        rays.transform.localScale = Vector3.one * raysSize * pop * (0.95f + 0.08f * pulse);
        rayCol.a = raysAlpha * (0.75f + 0.25f * pulse) * artAlpha * Mathf.Clamp01(appear * 2f);
        rays.color = rayCol;

        // Glow breathes, flashes bright as it pops in.
        var g = rayCol;
        g.a = Mathf.Clamp01(glowAlpha * (0.7f + 0.3f * pulse) * glowMul + (1f - appear) * 0.6f) * artAlpha;
        glow.color = g;
        glow.transform.localScale = Vector3.one * glowSize * (1f + 0.06f * pulse) * Mathf.Lerp(1.4f, 1f, appear);

        // Plate + frame pop in with an overshoot.
        plate.transform.localScale = Vector3.one * plateSize * pop;
        frame.transform.localScale = Vector3.one * frameSize * pop * (1f + 0.015f * pulse);
        var pc = plate.color; pc.a = artAlpha; plate.color = pc;
        var fc = frame.color; fc.a = artAlpha; frame.color = fc;
    }

    private void Build()
    {
        if (root != null) return;
        root = new GameObject("Highlight").transform;
        root.SetParent(transform, false);
        glow = NewLayer("Glow", glowSprite);
        if (glowMaterial != null) glow.sharedMaterial = glowMaterial;
        rays = NewLayer("Rays", raysSprite);
        plate = NewLayer("Plate", plateSprite);
        frame = NewLayer("Frame", frameSprite);
    }

    private SpriteRenderer NewLayer(string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(root, false);
        // Tiny depth step per layer (further back = drawn first) as a tie-breaker against other tiles.
        go.transform.localPosition = new Vector3(0f, 0f, 0.0005f * (5 - root.childCount));
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        // Sprites are imported at 1 unit across; sizes above are in cells.
        return sr;
    }

    private static void Sort(SpriteRenderer sr, int layer, int order)
    {
        if (sr.sortingLayerID != layer) sr.sortingLayerID = layer;
        if (sr.sortingOrder != order) sr.sortingOrder = order;
    }

    private Color TypeColor(SymbolType type)
    {
        int i = (int)type;
        return typeColors != null && i >= 0 && i < typeColors.Length ? typeColors[i] : Color.white;
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.9f, c3 = c1 + 1f;
        float k = x - 1f;
        return 1f + c3 * k * k * k + c1 * k * k;
    }
}
