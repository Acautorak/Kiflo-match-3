using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Casino dressing for the whole screen while a madness feature runs, driven purely by
/// FeatureModeStartedEvent / FeatureModeEndedEvent (nothing calls this):
///  - START: a neon tube in the feature's colour lights up around the screen edge, ringed with
///    chasing marquee bulbs, and a gold banner with the feature's name drops in under the top HUD.
///  - END: frame and banner go away and a big neon stamp ("KEBABS SMASHED!", "SPINS COMPLETE!", ...)
///    slams onto the screen with a star burst, holds a beat, then floats off.
/// Never blocks input (no raycast targets). Unscaled time. Sits on a full-screen child of the
/// Canvas; set up by Kiflo > Feature Neon Makeover.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class FeatureModeFrame : MonoBehaviour
{
    [SerializeField] private FeatureTheme[] themes = new FeatureTheme[0];

    [Header("Sprites / materials (set by the makeover)")]
    [SerializeField] private Sprite edgeSprite;
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private Sprite cardSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Sprite ringSprite;
    [SerializeField] private Material shinyMaterial;

    [Header("Frame")]
    [SerializeField] private float edgeInset = 6f;
    [SerializeField] private float bulbSpacing = 64f;
    [SerializeField] private float bulbSize = 16f;
    [SerializeField] private float chaseSpeed = 8f;

    [Header("Banner")]
    [Tooltip("Banner hangs from this point (anchor, 0-1 of the screen) - by default just under the top HUD band.")]
    [SerializeField] private Vector2 bannerAnchor = new Vector2(0.5f, 0.893f);
    [SerializeField] private Vector2 bannerOffset = new Vector2(0f, -8f);
    [SerializeField] private Vector2 bannerPadding = new Vector2(60f, 18f);
    [SerializeField] private float bannerFontSize = 54f;

    [Header("Outro stamp")]
    [SerializeField] private float stampFontSize = 120f;
    [SerializeField] private float stampHold = 1.1f;

    private RectTransform rt;
    private CanvasGroup frameGroup;
    private RectTransform frameRoot, bulbRoot, banner;
    private Image edge;
    private TextMeshProUGUI bannerText, stampText, stampSub;
    private static readonly Dictionary<string, string> results = new Dictionary<string, string>();

    /// <summary>A feature's HUD reports its result line ("12 kebabs smashed", "TOTAL WIN 1,250")
    /// right as it ends; it's shown under that feature's outro stamp.</summary>
    public static void ReportResult(string featureId, string line)
    {
        if (!string.IsNullOrEmpty(featureId)) results[featureId] = line;
    }

    private static string TakeResult(string featureId)
    {
        if (featureId == null || !results.TryGetValue(featureId, out var line)) return string.Empty;
        results.Remove(featureId);
        return line ?? string.Empty;
    }
    private RectTransform stampRing;
    private CanvasGroup stampGroup;
    private readonly List<(Image core, Image halo)> bulbs = new List<(Image, Image)>();
    private Vector2 bulbsFor;
    private UIStarBurst stars;
    private FeatureTheme active;
    private Sequence frameSeq, stampSeq;

    private void Awake()
    {
        rt = (RectTransform)transform;
        var cg = GetComponent<CanvasGroup>();
        if (cg == null) cg = gameObject.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;
        Build();
        frameRoot.gameObject.SetActive(false);
        stampText.gameObject.SetActive(false);
        stampRing.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        EventBus.Subscribe<FeatureModeStartedEvent>(OnStarted);
        EventBus.Subscribe<FeatureModeEndedEvent>(OnEnded);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<FeatureModeStartedEvent>(OnStarted);
        EventBus.Unsubscribe<FeatureModeEndedEvent>(OnEnded);
        frameSeq?.Kill();
        stampSeq?.Kill();
    }

    private FeatureTheme Find(string id)
    {
        foreach (var th in themes) if (th != null && th.featureId == id) return th;
        return null;
    }

    // ------------------------------------------------------------------ events

    private void OnStarted(FeatureModeStartedEvent e)
    {
        var th = Find(e.FeatureId);
        if (th == null) return;
        active = th;
        transform.SetAsLastSibling(); // above the feature panels that just opened
        ApplyTheme(th);

        frameSeq?.Kill();
        frameRoot.gameObject.SetActive(true);
        frameGroup.alpha = 0f;
        Vector2 bannerRest = bannerOffset;
        banner.anchoredPosition = bannerRest + new Vector2(0f, 260f);
        banner.localScale = Vector3.one;
        frameSeq = DOTween.Sequence().SetUpdate(true)
            .Append(frameGroup.DOFade(1f, 0.35f))
            .Join(banner.DOAnchorPos(bannerRest, 0.55f).SetEase(Ease.OutBack, 1.4f))
            .Append(banner.DOPunchScale(Vector3.one * 0.08f, 0.3f, 6));
    }

    private void OnEnded(FeatureModeEndedEvent e)
    {
        var th = Find(e.FeatureId) ?? active;
        if (th == null) return;
        if (active == th || active == null) HideFrame();
        PlayStamp(th, e.Survived ? th.outroWin : th.outroLose, e.FeatureId);
    }

    private void HideFrame()
    {
        active = null;
        frameSeq?.Kill();
        frameSeq = DOTween.Sequence().SetUpdate(true)
            .Append(frameGroup.DOFade(0f, 0.3f))
            .Join(banner.DOAnchorPos(bannerOffset + new Vector2(0f, 260f), 0.3f).SetEase(Ease.InBack))
            .OnComplete(() => frameRoot.gameObject.SetActive(false));
    }

    private void PlayStamp(FeatureTheme th, string text, string featureId)
    {
        if (string.IsNullOrEmpty(text)) return;
        stampSub.text = string.Empty;
        transform.SetAsLastSibling();
        stampSeq?.Kill();

        stampText.text = text;
        if (th.titleMaterial != null) stampText.fontSharedMaterial = th.titleMaterial;
        stampText.color = Color.white;
        stampText.gameObject.SetActive(true);
        var st = stampText.rectTransform;
        st.anchoredPosition = Vector2.zero;
        st.localScale = Vector3.one * 3f;
        st.localRotation = Quaternion.Euler(0f, 0f, -8f);
        stampGroup.alpha = 0f;

        var ringImg = stampRing.GetComponent<Image>();
        ringImg.color = FeatureFXKit.WithAlpha(th.primary, 0f);
        stampRing.gameObject.SetActive(ringSprite != null);
        stampRing.localScale = Vector3.one * 0.2f;

        stampSeq = DOTween.Sequence().SetUpdate(true);
        // The HUD's result line arrives on the same Ended event - read it a moment later so the
        // order the two handlers run in doesn't matter.
        stampSeq.InsertCallback(0.05f, () => { stampSub.text = TakeResult(featureId); });
        stampSeq.Append(stampGroup.DOFade(1f, 0.12f));
        stampSeq.Join(st.DOScale(1f, 0.38f).SetEase(Ease.OutBack, 2.2f));
        stampSeq.Join(st.DOLocalRotate(new Vector3(0f, 0f, -3f), 0.38f).SetEase(Ease.OutBack));
        stampSeq.AppendCallback(() =>
        {
            stars?.Burst(Vector2.zero, 30, new[] { th.primary, th.secondary, th.highlight, Color.white }, 1300f, 70f);
            ringImg.color = FeatureFXKit.WithAlpha(Color.Lerp(th.primary, Color.white, 0.3f), 0.9f);
        });
        stampSeq.Append(stampRing.DOScale(9f, 0.6f).SetEase(Ease.OutCubic));
        stampSeq.Join(ringImg.DOFade(0f, 0.6f));
        stampSeq.Join(st.DOPunchScale(Vector3.one * 0.12f, 0.4f, 6));
        stampSeq.AppendInterval(Mathf.Max(0f, stampHold - 0.6f));
        stampSeq.Append(st.DOAnchorPos(new Vector2(0f, 220f), 0.45f).SetEase(Ease.InCubic));
        stampSeq.Join(stampGroup.DOFade(0f, 0.45f));
        stampSeq.OnComplete(() =>
        {
            stampText.gameObject.SetActive(false);
            stampRing.gameObject.SetActive(false);
        });
    }

    // ------------------------------------------------------------------ per frame

    private void Update()
    {
        float dt = Time.unscaledDeltaTime, t = Time.unscaledTime;
        stars?.Update(dt);
        if (active == null || !frameRoot.gameObject.activeSelf) return;

        // neon tube breathes
        float a = 0.7f + 0.3f * Mathf.Sin(t * 2.6f * Mathf.PI);
        edge.color = FeatureFXKit.WithAlpha(active.primary, a);

        // border bulbs chase
        Vector2 size = rt.rect.size;
        if ((size - bulbsFor).sqrMagnitude > 4f) BuildBulbs(size);
        int step = Mathf.FloorToInt(t * chaseSpeed);
        Color on = Color.Lerp(active.highlight, Color.white, 0.35f);
        Color off = Color.Lerp(active.secondary, Color.black, 0.55f);
        for (int i = 0; i < bulbs.Count; i++)
        {
            bool lit = (i + step) % 3 == 0;
            bulbs[i].core.color = lit ? on : off;
            bulbs[i].halo.enabled = lit;
        }

        // banner hugs its text
        if (bannerText != null)
        {
            Vector2 s = bannerText.GetPreferredValues(bannerText.text) + bannerPadding * 2f;
            banner.sizeDelta = new Vector2(Mathf.Max(360f, s.x), Mathf.Max(96f, s.y));
        }
    }

    // ------------------------------------------------------------------ building

    private void ApplyTheme(FeatureTheme th)
    {
        bannerText.text = th.bannerTitle;
        banner.gameObject.SetActive(!string.IsNullOrEmpty(th.bannerTitle)); // full-screen features have their own title
        if (th.titleMaterial != null) bannerText.fontSharedMaterial = th.titleMaterial;
        var halo = FeatureFXKit.WithAlpha(th.primary, 0.65f);
        foreach (var b in bulbs) b.halo.color = halo;
    }

    private void Build()
    {
        int layer = gameObject.layer;

        // Frame root: edge tube + bulbs + banner, faded as one.
        var fgo = new GameObject("Frame", typeof(RectTransform)) { layer = layer };
        frameRoot = (RectTransform)fgo.transform;
        frameRoot.SetParent(rt, false);
        Stretch(frameRoot, Vector2.zero);
        frameGroup = fgo.AddComponent<CanvasGroup>();
        frameGroup.blocksRaycasts = false;
        frameGroup.interactable = false;

        var ego = new GameObject("NeonEdge", typeof(RectTransform)) { layer = layer };
        var ert = (RectTransform)ego.transform;
        ert.SetParent(frameRoot, false);
        Stretch(ert, new Vector2(edgeInset, edgeInset));
        edge = ego.AddComponent<Image>();
        edge.sprite = edgeSprite;
        edge.type = Image.Type.Sliced;
        edge.fillCenter = false;
        edge.raycastTarget = false;
        edge.pixelsPerUnitMultiplier = 0.7f;
        edge.enabled = edgeSprite != null; // never a plain white rectangle

        var bgo = new GameObject("Bulbs", typeof(RectTransform)) { layer = layer };
        bulbRoot = (RectTransform)bgo.transform;
        bulbRoot.SetParent(frameRoot, false);
        Stretch(bulbRoot, new Vector2(edgeInset + 22f, edgeInset + 22f));

        // Banner: gold card with the feature name in its neon.
        var ngo = new GameObject("Banner", typeof(RectTransform)) { layer = layer };
        banner = (RectTransform)ngo.transform;
        banner.SetParent(frameRoot, false);
        banner.anchorMin = banner.anchorMax = bannerAnchor;
        banner.pivot = new Vector2(0.5f, 1f);
        banner.anchoredPosition = bannerOffset;
        banner.sizeDelta = new Vector2(520f, 110f);
        var card = ngo.AddComponent<Image>();
        card.sprite = cardSprite;
        card.type = Image.Type.Sliced;
        card.material = shinyMaterial;
        card.raycastTarget = false;
        card.enabled = cardSprite != null;

        var tgo = new GameObject("Title", typeof(RectTransform)) { layer = layer };
        var trt = (RectTransform)tgo.transform;
        trt.SetParent(banner, false);
        Stretch(trt, new Vector2(16f, 6f));
        bannerText = tgo.AddComponent<TextMeshProUGUI>();
        bannerText.alignment = TextAlignmentOptions.Center;
        bannerText.fontSize = bannerFontSize;
        bannerText.fontStyle = FontStyles.Bold;
        bannerText.textWrappingMode = TextWrappingModes.NoWrap;
        bannerText.raycastTarget = false;
        bannerText.color = Color.white;

        // Outro stamp (outside the frame group, so it outlives the frame fading away).
        var sgo = new GameObject("Stamp", typeof(RectTransform)) { layer = layer };
        var srt = (RectTransform)sgo.transform;
        srt.SetParent(rt, false);
        Stretch(srt, Vector2.zero);
        stampGroup = sgo.AddComponent<CanvasGroup>();
        stampGroup.blocksRaycasts = false;
        stampGroup.interactable = false;

        stampRing = FeatureFXKit.NewImage("Ring", srt, ringSprite, 220f, Color.clear, layer).rectTransform;

        var xgo = new GameObject("StampText", typeof(RectTransform)) { layer = layer };
        var xrt = (RectTransform)xgo.transform;
        xrt.SetParent(srt, false);
        xrt.anchorMin = xrt.anchorMax = xrt.pivot = new Vector2(0.5f, 0.5f);
        xrt.sizeDelta = new Vector2(1000f, 400f);
        stampText = xgo.AddComponent<TextMeshProUGUI>();
        stampText.alignment = TextAlignmentOptions.Center;
        stampText.fontSize = stampFontSize;
        stampText.enableAutoSizing = true;
        stampText.fontSizeMin = 60f;
        stampText.fontSizeMax = stampFontSize;
        stampText.fontStyle = FontStyles.Bold;
        stampText.raycastTarget = false;

        var ugo = new GameObject("StampSub", typeof(RectTransform)) { layer = layer };
        var urt = (RectTransform)ugo.transform;
        urt.SetParent(xrt, false);
        urt.anchorMin = new Vector2(0f, 0f); urt.anchorMax = new Vector2(1f, 0f);
        urt.pivot = new Vector2(0.5f, 1f);
        urt.anchoredPosition = new Vector2(0f, 60f);
        urt.sizeDelta = new Vector2(0f, 80f);
        stampSub = ugo.AddComponent<TextMeshProUGUI>();
        stampSub.alignment = TextAlignmentOptions.Center;
        stampSub.fontStyle = FontStyles.Bold;
        stampSub.enableAutoSizing = true;
        stampSub.fontSizeMin = 30f;
        stampSub.fontSizeMax = 54f;
        stampSub.color = new Color(1f, 0.9f, 0.55f);
        stampSub.raycastTarget = false;

        stars = new UIStarBurst(srt, starSprite, layer);
    }

    private void BuildBulbs(Vector2 screen)
    {
        bulbsFor = screen;
        foreach (var b in bulbs) if (b.core != null) Destroy(b.core.transform.parent.gameObject);
        bulbs.Clear();
        if (bulbSprite == null) return;

        float inset = (edgeInset + 22f) * 2f;
        float w = Mathf.Max(1f, screen.x - inset), h = Mathf.Max(1f, screen.y - inset);
        int count = Mathf.Clamp(Mathf.RoundToInt(2f * (w + h) / Mathf.Max(8f, bulbSpacing)), 8, 160);
        float per = 2f * (w + h);
        var halo = FeatureFXKit.WithAlpha(active != null ? active.primary : Color.white, 0.65f);
        for (int i = 0; i < count; i++)
        {
            float s = (i + 0.5f) / count * per;
            Vector2 p;
            if (s < w) p = new Vector2(-w / 2f + s, h / 2f);
            else if ((s -= w) < h) p = new Vector2(w / 2f, h / 2f - s);
            else if ((s -= h) < w) p = new Vector2(w / 2f - s, -h / 2f);
            else { s -= w; p = new Vector2(-w / 2f, -h / 2f + s); }

            var go = new GameObject("Bulb", typeof(RectTransform)) { layer = gameObject.layer };
            var brt = (RectTransform)go.transform;
            brt.SetParent(bulbRoot, false);
            brt.anchorMin = brt.anchorMax = new Vector2(0.5f, 0.5f);
            brt.anchoredPosition = p;
            brt.sizeDelta = Vector2.one * bulbSize;
            var h1 = FeatureFXKit.NewImage("Halo", brt, bulbSprite, bulbSize * 2.4f, halo, gameObject.layer);
            var c1 = FeatureFXKit.NewImage("Core", brt, bulbSprite, bulbSize, Color.white, gameObject.layer);
            bulbs.Add((c1, h1));
        }
        banner.SetAsLastSibling(); // banner above the top row of bulbs
    }

    private static void Stretch(RectTransform r, Vector2 inset)
    {
        r.anchorMin = Vector2.zero;
        r.anchorMax = Vector2.one;
        r.pivot = new Vector2(0.5f, 0.5f);
        r.offsetMin = inset;
        r.offsetMax = -inset;
    }
}
