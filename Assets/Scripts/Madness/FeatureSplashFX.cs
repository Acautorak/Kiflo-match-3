using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// NetEnt-style "FEATURE WON!" splash for a madness feature panel (Kebab Karnage, Free Spins,
/// Tile Collector, Disco, Cookie Smash, Lucky Ticket). Sits on the panel itself. Every time the
/// panel is switched on:
///  - the backdrop (the panel's own Image, using Kiflo/UI/FeatureSplash) spins its sunburst and
///    flashes a shockwave when the title lands,
///  - the title slams in from huge with an overshoot, then rides a ring of chasing marquee bulbs,
///  - stars burst out from the title in the feature's colours.
/// Everything runs on unscaled time, because the intro popups pause the game (timeScale 0).
/// Set up by Kiflo > Feature Neon Makeover - nothing to wire by hand.
/// </summary>
[DisallowMultipleComponent]
public class FeatureSplashFX : MonoBehaviour
{
    [SerializeField] private TMP_Text title;
    [Tooltip("The panel's background Image. Gets its own copy of its Kiflo/UI/FeatureSplash material.")]
    [SerializeField] private Image backdrop;

    [Header("Theme (set by the makeover)")]
    [SerializeField] private Color primary = new Color(1f, 0.42f, 0.08f);
    [SerializeField] private Color secondary = new Color(1f, 0.12f, 0.08f);
    [SerializeField] private Color highlight = new Color(1f, 0.85f, 0.3f);

    [Header("Sprites")]
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private Sprite starSprite;

    [Header("Title slam")]
    [SerializeField] private float slamDelay = 0.12f;
    [SerializeField] private float slamFrom = 2.4f;
    [Min(0.05f)] [SerializeField] private float slamDuration = 0.42f;
    [Min(0.05f)] [SerializeField] private float burstDuration = 0.9f;
    [SerializeField] private int starCount = 22;

    [Header("Marquee")]
    [SerializeField] private bool marquee = true;
    [SerializeField] private Vector2 marqueePadding = new Vector2(46f, 26f);
    [SerializeField] private int bulbCount = 24;

    [Header("Title text")]
    [Tooltip("Put the title's original text back every time the panel opens. For panels that reuse " +
             "their title for something else later (Cookie Smash writes the fortune into it).")]
    [SerializeField] private bool restoreTitleOnEnable;

    private static readonly int TimeId = Shader.PropertyToID("_UnscaledTime");
    private static readonly int AspectId = Shader.PropertyToID("_Aspect");
    private static readonly int BurstId = Shader.PropertyToID("_Burst");

    private Material backdropMat;
    private string originalTitle;
    private Sequence seq;
    private MarqueeRing ring;
    private UIStarBurst stars;
    private bool landed;

    private void Awake()
    {
        if (title != null) originalTitle = title.text;
        if (backdrop != null && backdrop.material != null && backdrop.material.HasProperty(TimeId))
        {
            // own copy, so this panel's burst/aspect don't leak into the shared asset
            backdropMat = new Material(backdrop.material) { name = backdrop.material.name + " (panel)" };
            backdrop.material = backdropMat;
        }
        int layer = gameObject.layer;
        if (bulbSprite != null) ring = new MarqueeRing(bulbSprite, layer)
        {
            Count = bulbCount,
            On = Color.Lerp(highlight, Color.white, 0.35f),
            Off = Color.Lerp(secondary, Color.black, 0.55f),
            Halo = FeatureFXKit.WithAlpha(primary, 0.7f)
        };
        if (starSprite != null) stars = new UIStarBurst((RectTransform)transform, starSprite, layer);
    }

    private void OnDestroy()
    {
        if (backdropMat != null) Destroy(backdropMat);
    }

    private void OnEnable()
    {
        if (restoreTitleOnEnable && title != null && originalTitle != null) title.text = originalTitle;
        PlayIntro();
    }

    private void OnDisable()
    {
        seq?.Kill();
        seq = null;
        if (title != null) title.rectTransform.localScale = Vector3.one;
        if (backdropMat != null) backdropMat.SetFloat(BurstId, 0f);
        stars?.Clear();
        ring?.SetVisible(false);
    }

    private void PlayIntro()
    {
        seq?.Kill();
        landed = false;
        ring?.SetVisible(false);
        if (backdropMat != null) backdropMat.SetFloat(BurstId, 0f);
        if (title == null) return;

        var tr = title.rectTransform;
        tr.localScale = Vector3.one * slamFrom;
        var mat = backdropMat;

        seq = DOTween.Sequence().SetUpdate(true);
        seq.AppendInterval(slamDelay);
        seq.Append(tr.DOScale(1f, slamDuration).SetEase(Ease.OutBack, 1.9f));
        seq.AppendCallback(Land);
        seq.Append(DOVirtual.Float(1f, 0f, burstDuration, v => { if (mat != null) mat.SetFloat(BurstId, v); })
            .SetEase(Ease.OutCubic));
    }

    private void Land()
    {
        landed = true;
        if (backdropMat != null) backdropMat.SetFloat(BurstId, 1f);
        if (stars != null && title != null)
        {
            Vector2 origin = ((RectTransform)transform).InverseTransformPoint(title.rectTransform.position);
            stars.Burst(origin, starCount, new[] { primary, secondary, highlight, Color.white });
        }
        if (title != null) title.rectTransform.DOPunchRotation(new Vector3(0f, 0f, 4f), 0.35f, 8).SetUpdate(true);
    }

    private void Update()
    {
        float t = Time.unscaledTime;
        if (backdropMat != null)
        {
            backdropMat.SetFloat(TimeId, t);
            var r = backdrop.rectTransform.rect;
            if (r.height > 1f) backdropMat.SetFloat(AspectId, r.width / r.height);
        }

        if (marquee && landed && ring != null && title != null)
        {
            ring.SetVisible(true);
            ring.Update(title.rectTransform, FeatureFXKit.TextSize(title) + marqueePadding * 2f, t);
        }
        stars?.Update(Time.unscaledDeltaTime);
    }
}
