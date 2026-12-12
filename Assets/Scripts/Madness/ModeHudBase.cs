using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Base for a madness feature's in-play HUD: a gold casino plaque (shiny gold card, neon tube in the
/// feature's colour, chasing marquee bulbs) with the feature's name, a big live value, a small
/// sub-line, a progress/timer bar and optional pips. It lives INSIDE one of the HUD bands - it copies
/// the band's anchors every frame, and ScreenFit pins those bands to the board's top/bottom edge - so
/// it never covers the board, on any screen shape. The band itself hides while this shows (the
/// content object is listed in that band's HudAutoHide), so nothing underneath peeks through.
///
/// Shows on FeatureModeStartedEvent for its featureId and hides on FeatureModeEndedEvent; subclasses
/// only fill in the numbers. The visuals are built at runtime into `content` (an empty child, off by
/// default). Unscaled time throughout. Set up by Kiflo > Feature HUDs.
/// </summary>
public abstract class ModeHudBase : MonoBehaviour
{
    [SerializeField] protected string featureId;
    [Tooltip("Empty child that holds the plaque - switched on only while the feature runs. Listed in " +
             "the band's HudAutoHide so the normal HUD steps aside.")]
    [SerializeField] protected RectTransform content;
    [Tooltip("HUD band to live in (HUD_Top / HUD_Bottom) - its anchors are copied every frame.")]
    [SerializeField] protected RectTransform band;
    [Tooltip("Part of the band to use, as a fraction of its height (x = bottom, y = top).")]
    [SerializeField] protected Vector2 bandRegion = new Vector2(0.06f, 0.94f);
    [SerializeField] protected float plaqueWidth = 940f;

    [Header("Theme")]
    [SerializeField] protected Color primary = new Color(1f, 0.42f, 0.08f);
    [SerializeField] protected Color secondary = new Color(1f, 0.12f, 0.08f);
    [SerializeField] protected Color highlight = new Color(1f, 0.85f, 0.3f);
    [SerializeField] protected string title = "FEATURE";

    [Header("Look (set by the makeover)")]
    [SerializeField] protected Sprite cardSprite;
    [SerializeField] protected Sprite edgeSprite;
    [SerializeField] protected Sprite bulbSprite;
    [SerializeField] protected Sprite starSprite;
    [SerializeField] protected Material shinyMaterial;
    [SerializeField] protected Material titleMaterial;
    [SerializeField] protected Material valueMaterial;

    protected RectTransform plaque;
    protected TextMeshProUGUI titleText, valueText, subText;
    protected RectTransform barFill;
    protected Image barFillImage;
    protected RectTransform pipsRoot;
    protected bool IsShowing { get; private set; }

    private CanvasGroup group;
    private Image edge;
    private MarqueeRing ring;
    private UIStarBurst stars;
    private Tween showTween;
    private readonly System.Collections.Generic.List<Image> pips = new System.Collections.Generic.List<Image>();

    protected virtual void Awake()
    {
        if (content == null) return;
        Build();
        content.gameObject.SetActive(false);
    }

    protected virtual void OnEnable()
    {
        EventBus.Subscribe<FeatureModeStartedEvent>(HandleStarted);
        EventBus.Subscribe<FeatureModeEndedEvent>(HandleEnded);
    }

    protected virtual void OnDisable()
    {
        EventBus.Unsubscribe<FeatureModeStartedEvent>(HandleStarted);
        EventBus.Unsubscribe<FeatureModeEndedEvent>(HandleEnded);
        showTween?.Kill();
    }

    private void HandleStarted(FeatureModeStartedEvent e)
    {
        if (e.FeatureId != featureId || content == null) return;
        IsShowing = true;
        content.gameObject.SetActive(true);
        FollowBand();
        OnShow();
        showTween?.Kill();
        group.alpha = 0f;
        plaque.localScale = Vector3.one * 0.6f;
        showTween = DOTween.Sequence().SetUpdate(true)
            .Append(group.DOFade(1f, 0.25f))
            .Join(plaque.DOScale(1f, 0.45f).SetEase(Ease.OutBack, 1.8f));
    }

    private void HandleEnded(FeatureModeEndedEvent e)
    {
        if (e.FeatureId != featureId || !IsShowing) return;
        IsShowing = false;
        OnHide(e.Survived);
        showTween?.Kill();
        showTween = DOTween.Sequence().SetUpdate(true)
            .Append(group.DOFade(0f, 0.3f))
            .Join(plaque.DOScale(0.85f, 0.3f).SetEase(Ease.InBack))
            .OnComplete(() => { if (content != null) content.gameObject.SetActive(false); });
    }

    /// <summary>Feature started - reset the numbers.</summary>
    protected abstract void OnShow();
    /// <summary>Feature ended - report a result line for the outro stamp if there is one.</summary>
    protected virtual void OnHide(bool survived) { }
    /// <summary>Per-frame update while showing (unscaled time).</summary>
    protected virtual void Tick(float t, float dt) { }

    protected virtual void LateUpdate()
    {
        if (content == null || !content.gameObject.activeSelf) return;
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        FollowBand();
        if (edge != null) edge.color = FeatureFXKit.WithAlpha(primary, 0.7f + 0.3f * Mathf.Sin(t * 2.6f * Mathf.PI));
        ring?.Update(plaque, plaque.rect.size + new Vector2(6f, 6f), t);
        stars?.Update(dt);
        if (IsShowing) Tick(t, dt);
    }

    private void FollowBand()
    {
        if (band == null) return;
        // Same anchors as the band (ScreenFit pins them to the board), but not its HudAutoHide slide.
        float h = band.anchorMax.y - band.anchorMin.y;
        content.anchorMin = new Vector2(band.anchorMin.x, band.anchorMin.y + h * bandRegion.x);
        content.anchorMax = new Vector2(band.anchorMax.x, band.anchorMin.y + h * bandRegion.y);
        content.offsetMin = content.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------ helpers for subclasses

    protected void SetValue(string text, bool pop)
    {
        if (valueText == null) return;
        if (valueText.text == text) return;
        valueText.text = text;
        if (pop)
        {
            valueText.rectTransform.DOKill(true);
            valueText.rectTransform.DOPunchScale(Vector3.one * 0.25f, 0.3f, 6).SetUpdate(true);
        }
    }

    protected void SetSub(string text)
    {
        if (subText != null && subText.text != text) subText.text = text;
    }

    protected void SetBar(float k, Color color)
    {
        if (barFill == null) return;
        barFill.anchorMax = new Vector2(Mathf.Clamp01(k), 1f);
        barFillImage.color = color;
    }

    protected void SetPips(int lit, int total)
    {
        if (pipsRoot == null || bulbSprite == null) return;
        while (pips.Count < total)
            pips.Add(FeatureFXKit.NewImage("Pip", pipsRoot, bulbSprite, 26f, Color.white, gameObject.layer));
        for (int i = 0; i < pips.Count; i++)
        {
            bool used = i < total;
            pips[i].gameObject.SetActive(used);
            if (!used) continue;
            pips[i].rectTransform.anchoredPosition = new Vector2((i - (total - 1) * 0.5f) * 36f, 0f);
            pips[i].color = i < lit ? Color.Lerp(highlight, Color.white, 0.35f) : new Color(0.3f, 0.12f, 0.2f, 0.9f);
        }
    }

    /// <summary>Star burst from the value (e.g. on every kebab smashed).</summary>
    protected void BurstAtValue(int count = 10)
    {
        if (stars == null || valueText == null) return;
        Vector2 at = content.InverseTransformPoint(valueText.rectTransform.position);
        stars.Burst(at, count, new[] { primary, highlight, Color.white }, 600f, 40f);
    }

    protected static string Seconds(float s) => Mathf.CeilToInt(Mathf.Max(0f, s)) + "s";

    // ------------------------------------------------------------------ building

    private void Build()
    {
        int layer = gameObject.layer;
        group = content.GetComponent<CanvasGroup>();
        if (group == null) group = content.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;

        var pgo = new GameObject("Plaque", typeof(RectTransform)) { layer = layer };
        plaque = (RectTransform)pgo.transform;
        plaque.SetParent(content, false);
        plaque.anchorMin = new Vector2(0.5f, 0f);
        plaque.anchorMax = new Vector2(0.5f, 1f);
        plaque.pivot = new Vector2(0.5f, 0.5f);
        plaque.offsetMin = new Vector2(-plaqueWidth / 2f, 4f);
        plaque.offsetMax = new Vector2(plaqueWidth / 2f, -4f);
        var card = pgo.AddComponent<Image>();
        card.sprite = cardSprite;
        card.type = Image.Type.Sliced;
        card.material = shinyMaterial;
        card.raycastTarget = false;
        card.enabled = cardSprite != null;

        if (edgeSprite != null)
        {
            var ego = new GameObject("NeonEdge", typeof(RectTransform)) { layer = layer };
            var ert = (RectTransform)ego.transform;
            ert.SetParent(plaque, false);
            ert.anchorMin = Vector2.zero; ert.anchorMax = Vector2.one;
            ert.offsetMin = new Vector2(-16f, -16f); ert.offsetMax = new Vector2(16f, 16f);
            edge = ego.AddComponent<Image>();
            edge.sprite = edgeSprite;
            edge.type = Image.Type.Sliced;
            edge.fillCenter = false;
            edge.raycastTarget = false;
            edge.pixelsPerUnitMultiplier = 1.2f;
        }

        // Inner dark window so the text reads on the gold.
        var igo = new GameObject("Inner", typeof(RectTransform)) { layer = layer };
        var irt = (RectTransform)igo.transform;
        irt.SetParent(plaque, false);
        irt.anchorMin = Vector2.zero; irt.anchorMax = Vector2.one;
        irt.offsetMin = new Vector2(18f, 14f); irt.offsetMax = new Vector2(-18f, -14f);
        var inner = igo.AddComponent<Image>();
        inner.color = new Color(0.14f, 0.03f, 0.09f, 0.92f);
        inner.raycastTarget = false;

        titleText = NewText("Title", irt, new Vector2(0.03f, 0.42f), new Vector2(0.62f, 0.98f), TextAlignmentOptions.Left, titleMaterial, 30f, 54f);
        titleText.text = title;
        subText = NewText("Sub", irt, new Vector2(0.03f, 0.2f), new Vector2(0.62f, 0.46f), TextAlignmentOptions.Left, null, 20f, 32f);
        subText.color = new Color(1f, 0.9f, 0.95f);
        valueText = NewText("Value", irt, new Vector2(0.6f, 0.2f), new Vector2(0.97f, 0.98f), TextAlignmentOptions.Right, valueMaterial, 36f, 72f);

        var bgo = new GameObject("Bar", typeof(RectTransform)) { layer = layer };
        var brt = (RectTransform)bgo.transform;
        brt.SetParent(irt, false);
        brt.anchorMin = new Vector2(0.03f, 0.05f); brt.anchorMax = new Vector2(0.97f, 0.15f);
        brt.offsetMin = brt.offsetMax = Vector2.zero;
        var bimg = bgo.AddComponent<Image>();
        bimg.color = new Color(0.05f, 0.01f, 0.03f, 0.95f);
        bimg.raycastTarget = false;
        var fgo = new GameObject("Fill", typeof(RectTransform)) { layer = layer };
        barFill = (RectTransform)fgo.transform;
        barFill.SetParent(brt, false);
        barFill.anchorMin = Vector2.zero; barFill.anchorMax = Vector2.one;
        barFill.offsetMin = barFill.offsetMax = Vector2.zero;
        barFillImage = fgo.AddComponent<Image>();
        barFillImage.color = primary;
        barFillImage.raycastTarget = false;

        var pgo2 = new GameObject("Pips", typeof(RectTransform)) { layer = layer };
        pipsRoot = (RectTransform)pgo2.transform;
        pipsRoot.SetParent(irt, false);
        pipsRoot.anchorMin = pipsRoot.anchorMax = new Vector2(0.33f, 0.31f);
        pipsRoot.sizeDelta = new Vector2(300f, 30f);

        if (bulbSprite != null) ring = new MarqueeRing(bulbSprite, layer)
        {
            Count = 30, BulbSize = 14f, ChaseSpeed = 9f,
            On = Color.Lerp(highlight, Color.white, 0.35f),
            Off = Color.Lerp(secondary, Color.black, 0.6f),
            Halo = FeatureFXKit.WithAlpha(primary, 0.6f)
        };
        if (starSprite != null) stars = new UIStarBurst(content, starSprite, layer);
    }

    private TextMeshProUGUI NewText(string name, RectTransform parent, Vector2 min, Vector2 max,
                                    TextAlignmentOptions align, Material mat, float minSize, float maxSize)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = gameObject.layer };
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = min; rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        var t = go.AddComponent<TextMeshProUGUI>();
        if (mat != null) t.fontSharedMaterial = mat;
        t.alignment = align;
        t.fontStyle = FontStyles.Bold;
        t.enableAutoSizing = true;
        t.fontSizeMin = minSize;
        t.fontSizeMax = maxSize;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.raycastTarget = false;
        t.color = Color.white;
        return t;
    }
}
