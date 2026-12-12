using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Flow + juice for the Cookie Smash screen (sits on CookiePanel, next to CookieFortunePanel and
/// FeatureSplashFX):
///  - PLAY: the cookie sits centre-screen with a row of tap pips and a pulsing "TAP TAP TAP!";
///    every tap punches the cookie, sprays crumbs and lights a pip.
///  - BREAK: a big crumb explosion.
///  - REVEAL: the title becomes "YOUR FORTUNE", a cream fortune slip and the gold reward card pop in,
///    and the COLLECT! button appears (it was never switched on before, so the fortune couldn't be
///    dismissed). COLLECT! is CookieFortunePanel's own dismiss button.
/// Driven by CookieSmashManager's events. Set up by Kiflo > Feature HUDs.
/// </summary>
[DisallowMultipleComponent]
public class CookieSmashFX : MonoBehaviour
{
    [SerializeField] private CookieSmashManager manager;
    [SerializeField] private RectTransform cookie;
    [SerializeField] private TMP_Text title;
    [SerializeField] private RectTransform pipsRoot;
    [SerializeField] private TMP_Text hint;
    [SerializeField] private RectTransform fortuneSlip;
    [SerializeField] private RectTransform rewardCard;
    [SerializeField] private Button collectButton;

    [Header("Look")]
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private Sprite starSprite;
    [SerializeField] private Color crumb = new Color(0.85f, 0.6f, 0.3f);
    [SerializeField] private Color gold = new Color(1f, 0.82f, 0.3f);
    [SerializeField] private string playTitle = "SMASH THE COOKIE!";
    [SerializeField] private string revealTitle = "YOUR FORTUNE";
    [Tooltip("Seconds after the break before the fortune shows (the manager's break fade is 0.35s).")]
    [SerializeField] private float revealDelay = 0.55f;

    private RectTransform root;
    private UIStarBurst crumbs, stars;
    private readonly System.Collections.Generic.List<Image> pips = new System.Collections.Generic.List<Image>();
    private bool revealed;
    private Tween revealCall;

    private void Awake()
    {
        root = (RectTransform)transform;
        if (manager == null) manager = FindAnyObjectByType<CookieSmashManager>();
        int layer = gameObject.layer;
        if (bulbSprite != null) crumbs = new UIStarBurst(root, bulbSprite, layer) { Gravity = -3200f };
        if (starSprite != null) stars = new UIStarBurst(root, starSprite, layer);
    }

    private void OnEnable()
    {
        revealed = false;
        EventBus.Subscribe<CookieSmashProgressEvent>(OnTaps);
        if (manager != null) manager.OnCookieBroken.AddListener(OnBroken);

        if (fortuneSlip != null) fortuneSlip.gameObject.SetActive(false);
        if (rewardCard != null) rewardCard.gameObject.SetActive(false);
        if (collectButton != null) collectButton.gameObject.SetActive(false);
        if (pipsRoot != null) pipsRoot.gameObject.SetActive(true);
        if (hint != null) { hint.gameObject.SetActive(true); hint.alpha = 1f; }
        if (title != null && !string.IsNullOrEmpty(playTitle)) title.text = playTitle;
        if (collectButton != null) collectButton.transform.DOKill();
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<CookieSmashProgressEvent>(OnTaps);
        if (manager != null) manager.OnCookieBroken.RemoveListener(OnBroken);
        revealCall?.Kill();
        crumbs?.Clear();
        stars?.Clear();
    }

    private void OnTaps(CookieSmashProgressEvent e)
    {
        BuildPips(e.TapsRequired);
        for (int i = 0; i < pips.Count; i++)
            pips[i].color = i < e.TapsLanded ? Color.Lerp(gold, Color.white, 0.35f) : new Color(0.3f, 0.14f, 0.08f, 0.9f);
        if (e.TapsLanded <= 0) return;

        if (e.TapsLanded - 1 < pips.Count)
            pips[e.TapsLanded - 1].rectTransform.DOPunchScale(Vector3.one * 0.7f, 0.3f, 6).SetUpdate(true);
        if (cookie != null && e.TapsLanded < e.TapsRequired)
        {
            cookie.DOKill(true);
            cookie.DOPunchScale(Vector3.one * 0.08f, 0.22f, 8).SetUpdate(true);
            cookie.DOPunchRotation(new Vector3(0f, 0f, Random.Range(-6f, 6f)), 0.25f, 8).SetUpdate(true);
            Vector2 at = (Vector2)root.InverseTransformPoint(cookie.position) +
                         Random.insideUnitCircle * cookie.rect.width * 0.25f;
            crumbs?.Burst(at, 7, new[] { crumb, Color.Lerp(crumb, Color.black, 0.3f), Color.Lerp(crumb, Color.white, 0.4f) }, 700f, 22f);
        }
    }

    private void OnBroken()
    {
        if (cookie != null)
        {
            cookie.DOKill(true);
            Vector2 at = root.InverseTransformPoint(cookie.position);
            crumbs?.Burst(at, 40, new[] { crumb, Color.Lerp(crumb, Color.black, 0.3f), Color.Lerp(crumb, Color.white, 0.4f) }, 1600f, 34f);
            stars?.Burst(at, 24, new[] { gold, Color.white }, 1300f, 70f);
        }
        if (pipsRoot != null) pipsRoot.gameObject.SetActive(false);
        if (hint != null) hint.gameObject.SetActive(false);
        revealCall?.Kill();
        revealCall = DOVirtual.DelayedCall(revealDelay, Reveal, true);
    }

    private void Reveal()
    {
        if (revealed || !isActiveAndEnabled) return;
        revealed = true;
        if (title != null)
        {
            title.text = revealTitle;
            title.rectTransform.DOKill(true);
            title.rectTransform.DOPunchScale(Vector3.one * 0.2f, 0.4f, 6).SetUpdate(true);
        }
        Pop(fortuneSlip, 0f, true);
        // The reward card is CookieFortunePanel's powerup section - it switched it on only if a
        // powerup was actually granted, so just animate whatever is showing.
        if (rewardCard != null && rewardCard.gameObject.activeSelf) Pop(rewardCard, 0.15f, false);
        if (collectButton != null)
        {
            Pop((RectTransform)collectButton.transform, 0.35f, true);
            ((RectTransform)collectButton.transform).DOScale(1.06f, 0.5f).SetDelay(0.8f)
                .SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo).SetUpdate(true);
        }
    }

    private static void Pop(RectTransform rt, float delay, bool activate)
    {
        if (rt == null) return;
        if (activate) rt.gameObject.SetActive(true);
        rt.DOKill(true);
        rt.localScale = Vector3.zero;
        rt.DOScale(1f, 0.45f).SetDelay(delay).SetEase(Ease.OutBack, 1.8f).SetUpdate(true);
    }

    private void BuildPips(int total)
    {
        if (pipsRoot == null || bulbSprite == null) return;
        while (pips.Count < total)
            pips.Add(FeatureFXKit.NewImage("Pip", pipsRoot, bulbSprite, 30f, Color.white, gameObject.layer));
        for (int i = 0; i < pips.Count; i++)
        {
            pips[i].gameObject.SetActive(i < total);
            pips[i].rectTransform.anchoredPosition = new Vector2((i - (total - 1) * 0.5f) * 48f, 0f);
        }
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        crumbs?.Update(dt);
        stars?.Update(dt);
        if (hint != null && hint.gameObject.activeSelf)
        {
            float s = 1f + 0.08f * Mathf.Sin(Time.unscaledTime * 7f);
            hint.rectTransform.localScale = new Vector3(s, s, 1f);
        }
    }
}
