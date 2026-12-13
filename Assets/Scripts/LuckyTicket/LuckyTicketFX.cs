using System;
using System.Collections.Generic;
using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

/// <summary>
/// Casino flow + juice for the Lucky Ticket (sits on LuckyTicketPanel, next to FeatureSplashFX):
///  - the golden ticket swings in and wears a ring of chasing marquee bulbs,
///  - each window shows a pulsing "SCRATCH!" hint until it's touched; scratching throws foil flakes,
///  - a reveal bursts gold stars and floats its reward up ("+10000", "+2 HP"); a damage reveal
///    flashes red, shakes the ticket and floats "-1 HP" in red,
///  - progress pips light up, and a timer bar shows when the rest will auto-reveal,
///  - at half way the bottom button pops in as CASH OUT,
///  - when the ticket is decided, a results line lists everything won and the same button becomes
///    COLLECT (the ticket closes on COLLECT, or by itself after a few seconds).
/// Everything is driven by LuckyScratchTicketManager's events; nothing calls this. Built and wired by
/// Kiflo > Lucky Ticket Makeover.
/// </summary>
[DisallowMultipleComponent]
public class LuckyTicketFX : MonoBehaviour
{
    [SerializeField] private LuckyScratchTicketManager manager;

    [Header("Ticket parts (built by the makeover)")]
    [SerializeField] private RectTransform ticket;
    [SerializeField] private TMP_Text statusText;
    [SerializeField] private RectTransform pipsRoot;
    [SerializeField] private GameObject timerRoot;
    [SerializeField] private RectTransform timerFill;
    [SerializeField] private TMP_Text resultsTitle;
    [SerializeField] private TMP_Text resultsText;
    [SerializeField] private Button actionButton;

    [Header("Look")]
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private Sprite starSprite;
    [Tooltip("Neon material for the floating reward labels and the results title.")]
    [SerializeField] private Material labelMaterial;
    [SerializeField] private Color theme = new Color(0.25f, 1f, 0.45f);
    [SerializeField] private Color gold = new Color(1f, 0.82f, 0.25f);
    [SerializeField] private Color bad = new Color(1f, 0.25f, 0.2f);
    [SerializeField] private Color foil = new Color(1f, 0.86f, 0.45f);

    [Header("Copy")]
    [SerializeField] private string scratchPrompt = "Scratch all {0} windows!";
    [SerializeField] private string togoPrompt = "{0} more to go!";
    [SerializeField] private string cashOutPrompt = "Cash out now - or keep scratching?";
    [SerializeField] private string cashOutLabel = "CASH OUT";
    [SerializeField] private string collectLabel = "COLLECT!";
    [SerializeField] private string wonTitle = "TICKET COMPLETE!";
    [SerializeField] private string cashedTitle = "CASHED OUT!";
    [SerializeField] private string lostTitle = "OUCH!";

    private readonly List<LuckyScratchPanel> panels = new List<LuckyScratchPanel>();
    private readonly List<TMP_Text> hints = new List<TMP_Text>();
    private readonly List<Action<Vector2>> scratchHandlers = new List<Action<Vector2>>();
    private readonly List<ScratchRewardDefinition> won = new List<ScratchRewardDefinition>();
    private readonly List<Image> pips = new List<Image>();
    private readonly List<TextMeshProUGUI> labelPool = new List<TextMeshProUGUI>();

    private RectTransform root;
    private MarqueeRing ring;
    private UIStarBurst stars, flakes;
    private TMP_Text actionLabel;
    private Sequence entranceSeq, buttonSeq, resultsSeq;
    private Vector2 ticketRest;
    private bool collectArmed, ending;
    private float nextFlake;

    private void Awake()
    {
        root = (RectTransform)transform;
        if (manager == null) manager = FindAnyObjectByType<LuckyScratchTicketManager>();
        if (ticket != null) ticketRest = ticket.anchoredPosition;
        int layer = gameObject.layer;
        if (bulbSprite != null) ring = new MarqueeRing(bulbSprite, layer)
        {
            Count = 34, BulbSize = 18f, ChaseSpeed = 10f,
            On = Color.Lerp(gold, Color.white, 0.4f), Off = new Color(0.45f, 0.26f, 0.08f),
            Halo = FeatureFXKit.WithAlpha(theme, 0.6f)
        };
        if (starSprite != null) stars = new UIStarBurst(root, starSprite, layer);
        if (bulbSprite != null) flakes = new UIStarBurst(root, bulbSprite, layer) { Gravity = -2600f };
        if (actionButton != null)
        {
            actionLabel = actionButton.GetComponentInChildren<TMP_Text>(true);
            actionButton.onClick.AddListener(OnActionClicked);
        }
    }

    private void OnEnable()
    {
        ending = false;
        collectArmed = false;
        won.Clear();

        if (manager != null)
        {
            manager.TicketWindingDown += OnWindingDown;
            manager.OnEarlyExitUnlocked.AddListener(OnCashOutUnlocked);
        }
        EventBus.Subscribe<LuckyScratchProgressEvent>(OnProgress);
        HookPanels();

        if (actionButton != null) actionButton.gameObject.SetActive(false);
        SetResultsVisible(false);
        SetPlayHudVisible(true);
        BuildPips();
        UpdatePrompt(0);
        PlayEntrance();
    }

    private void OnDisable()
    {
        if (manager != null)
        {
            manager.TicketWindingDown -= OnWindingDown;
            manager.OnEarlyExitUnlocked.RemoveListener(OnCashOutUnlocked);
        }
        EventBus.Unsubscribe<LuckyScratchProgressEvent>(OnProgress);
        UnhookPanels();
        entranceSeq?.Kill();
        buttonSeq?.Kill();
        resultsSeq?.Kill();
        stars?.Clear();
        flakes?.Clear();
        foreach (var l in labelPool) if (l != null) l.gameObject.SetActive(false);
        if (ticket != null) { ticket.anchoredPosition = ticketRest; ticket.localScale = Vector3.one; ticket.localRotation = Quaternion.identity; }
    }

    // ------------------------------------------------------------------ panels

    private void HookPanels()
    {
        UnhookPanels();
        if (manager == null || manager.Panels == null) return;
        foreach (var p in manager.Panels)
        {
            if (p == null) continue;
            panels.Add(p);
            p.OnRevealed += OnPanelRevealed;
            var panel = p;
            Action<Vector2> h = local => OnScratched(panel, local);
            scratchHandlers.Add(h);
            p.Surface.OnScratched += h;

            var cg = GetGroup(p);
            cg.alpha = 1f;

            var hintT = p.transform.Find("SkretchTexture/Hint");
            var hint = hintT != null ? hintT.GetComponent<TMP_Text>() : null;
            hints.Add(hint);
            if (hint != null) hint.alpha = 1f;
        }
    }

    private void UnhookPanels()
    {
        for (int i = 0; i < panels.Count; i++)
        {
            if (panels[i] == null) continue;
            panels[i].OnRevealed -= OnPanelRevealed;
            if (i < scratchHandlers.Count) panels[i].Surface.OnScratched -= scratchHandlers[i];
        }
        panels.Clear();
        scratchHandlers.Clear();
        hints.Clear();
    }

    private static CanvasGroup GetGroup(Component c)
    {
        var cg = c.GetComponent<CanvasGroup>();
        if (cg == null) cg = c.gameObject.AddComponent<CanvasGroup>();
        return cg;
    }

    private Vector2 ToRoot(Transform t, Vector2 local) =>
        root.InverseTransformPoint(t.TransformPoint(local));

    private void OnScratched(LuckyScratchPanel panel, Vector2 local)
    {
        if (flakes == null || Time.unscaledTime < nextFlake) return;
        nextFlake = Time.unscaledTime + 0.03f;
        flakes.Burst(ToRoot(panel.transform, local), 2,
            new[] { foil, Color.Lerp(foil, Color.white, 0.5f), Color.Lerp(foil, Color.black, 0.25f) }, 380f, 18f);
    }

    private void OnPanelRevealed(LuckyScratchPanel panel)
    {
        if (ending) return; // revealed by the wind-down (e.g. timeout after a loss) - no celebration
        var reward = panel.AssignedReward;
        bool harmful = reward != null && reward.IsHarmful;
        if (reward != null) won.Add(reward);

        Vector2 at = ToRoot(panel.transform, Vector2.zero);
        // Good reveals burst and float in the reward's family color (see ScratchRewardDefinition.Family).
        Color main = harmful ? bad : reward != null ? PowerupFamilyStyle.ColorOf(reward.Family) : gold;
        stars?.Burst(at, harmful ? 14 : 20, harmful
            ? new[] { bad, new Color(1f, 0.5f, 0.3f), Color.white }
            : new[] { main, gold, Color.white }, harmful ? 700f : 950f, 60f);

        if (reward != null) FloatLabel(reward.BuildDisplayText(), at, main);

        if (harmful && ticket != null)
        {
            ticket.DOKill(true);
            ticket.DOShakeAnchorPos(0.45f, 26f, 22).SetUpdate(true)
                .OnComplete(() => { if (ticket != null) ticket.anchoredPosition = ticketRest; });
            var back = panel.transform.Find("Back")?.GetComponent<Image>();
            if (back != null)
            {
                var baseCol = back.color;
                back.DOKill(true);
                back.color = Color.Lerp(baseCol, bad, 0.85f);
                back.DOColor(baseCol, 0.6f).SetUpdate(true);
            }
        }
    }

    private void FloatLabel(string text, Vector2 at, Color color)
    {
        TextMeshProUGUI l = null;
        foreach (var p in labelPool) if (p != null && !p.gameObject.activeSelf) { l = p; break; }
        if (l == null)
        {
            var go = new GameObject("RewardLabel", typeof(RectTransform)) { layer = gameObject.layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.sizeDelta = new Vector2(520f, 120f);
            l = go.AddComponent<TextMeshProUGUI>();
            l.alignment = TextAlignmentOptions.Center;
            l.fontStyle = FontStyles.Bold;
            l.enableAutoSizing = true;
            l.fontSizeMin = 40f;
            l.fontSizeMax = 72f;
            l.raycastTarget = false;
            if (labelMaterial != null) l.fontSharedMaterial = labelMaterial;
            go.AddComponent<LayoutElement>().ignoreLayout = true;
            labelPool.Add(l);
        }
        l.gameObject.SetActive(true);
        l.transform.SetAsLastSibling();
        l.text = text;
        l.color = color;
        l.alpha = 1f;
        var lrt = l.rectTransform;
        lrt.anchoredPosition = at;
        lrt.localScale = Vector3.one * 0.3f;
        var label = l;
        DOTween.Sequence().SetUpdate(true)
            .Append(lrt.DOScale(1.15f, 0.22f).SetEase(Ease.OutBack, 2.5f))
            .Append(lrt.DOScale(1f, 0.1f))
            .Join(lrt.DOAnchorPos(at + new Vector2(0f, 190f), 1.1f).SetEase(Ease.OutCubic))
            .Insert(0.75f, DOVirtual.Float(1f, 0f, 0.45f, a => { if (label != null) label.alpha = a; }))
            .OnComplete(() => { if (label != null) label.gameObject.SetActive(false); });
    }

    // ------------------------------------------------------------------ progress / prompts

    private void OnProgress(LuckyScratchProgressEvent e)
    {
        for (int i = 0; i < pips.Count; i++)
        {
            bool lit = i < e.PanelsRevealed;
            pips[i].color = lit ? Color.Lerp(gold, Color.white, 0.3f) : new Color(0.3f, 0.12f, 0.2f, 0.9f);
            if (lit && i == e.PanelsRevealed - 1)
                pips[i].rectTransform.DOPunchScale(Vector3.one * 0.6f, 0.35f, 6).SetUpdate(true);
        }
        if (!ending) UpdatePrompt(e.PanelsRevealed);
    }

    private void UpdatePrompt(int revealed)
    {
        if (statusText == null) return;
        int total = manager != null && manager.Panels != null ? manager.Panels.Length : 0;
        if (manager != null && manager.CanExitEarly) statusText.text = cashOutPrompt;
        else if (revealed == 0) statusText.text = string.Format(scratchPrompt, total);
        else statusText.text = string.Format(togoPrompt, Mathf.Max(0, total - revealed));
    }

    private void BuildPips()
    {
        if (pipsRoot == null || bulbSprite == null) return;
        int total = manager != null && manager.Panels != null ? manager.Panels.Length : 0;
        while (pips.Count < total)
        {
            var img = FeatureFXKit.NewImage("Pip", pipsRoot, bulbSprite, 30f, Color.white, gameObject.layer);
            pips.Add(img);
        }
        for (int i = 0; i < pips.Count; i++)
        {
            pips[i].gameObject.SetActive(i < total);
            pips[i].rectTransform.anchoredPosition = new Vector2((i - (total - 1) * 0.5f) * 48f, 0f);
            pips[i].rectTransform.localScale = Vector3.one;
            pips[i].color = new Color(0.3f, 0.12f, 0.2f, 0.9f);
        }
    }

    private void OnCashOutUnlocked()
    {
        if (ending) return;
        UpdatePrompt(manager != null ? manager.PanelsRevealed : 0);
        ShowButton(cashOutLabel, theme, armCollect: false);
    }

    private void OnActionClicked()
    {
        if (manager == null) return;
        if (collectArmed) { collectArmed = false; manager.Collect(); }
        else manager.ExitEarly(); // no-op if the button's own persistent ExitEarly already ran
    }

    private void ShowButton(string label, Color tint, bool armCollect)
    {
        if (actionButton == null) return;
        if (actionLabel != null) actionLabel.text = label;
        actionButton.gameObject.SetActive(true);
        var rt = (RectTransform)actionButton.transform;
        buttonSeq?.Kill();
        rt.localScale = Vector3.zero;
        buttonSeq = DOTween.Sequence().SetUpdate(true)
            .Append(rt.DOScale(1f, 0.4f).SetEase(Ease.OutBack, 2f))
            .AppendCallback(() => collectArmed = armCollect)
            .Append(rt.DOScale(1.06f, 0.5f).SetEase(Ease.InOutSine).SetLoops(-1, LoopType.Yoyo));
    }

    // ------------------------------------------------------------------ wind-down / results

    private void OnWindingDown(bool survived, bool cashedOut)
    {
        ending = true;
        collectArmed = false;
        SetPlayHudVisible(false);

        // Cash-out: the windows left unscratched grey out.
        if (cashedOut)
            foreach (var p in panels)
                if (p != null && !p.IsRevealed) GetGroup(p).DOFade(0.35f, 0.3f).SetUpdate(true);

        if (resultsTitle != null)
        {
            resultsTitle.text = !survived ? lostTitle : cashedOut ? cashedTitle : wonTitle;
            resultsTitle.color = survived ? Color.white : Color.Lerp(bad, Color.white, 0.2f);
        }
        if (resultsText != null) resultsText.text = BuildResults();
        SetResultsVisible(true);

        resultsSeq?.Kill();
        resultsSeq = DOTween.Sequence().SetUpdate(true);
        if (resultsTitle != null)
        {
            var rt = resultsTitle.rectTransform;
            rt.localScale = Vector3.one * 2.2f;
            resultsSeq.Append(rt.DOScale(1f, 0.38f).SetEase(Ease.OutBack, 2f));
        }
        resultsSeq.AppendCallback(() =>
        {
            if (survived && ticket != null)
                stars?.Burst(ToRoot(ticket, Vector2.zero), 34, new[] { gold, theme, Color.white }, 1300f, 70f);
        });

        if (survived && manager != null && manager.WaitsForCollect)
            DOVirtual.DelayedCall(0.7f, () => { if (ending && isActiveAndEnabled) ShowButton(collectLabel, gold, armCollect: true); }, true);
    }

    private string BuildResults()
    {
        if (won.Count == 0) return "Nothing scratched this time";
        var sb = new StringBuilder();
        string goodHex = ColorUtility.ToHtmlStringRGB(gold), badHex = ColorUtility.ToHtmlStringRGB(bad);
        for (int i = 0; i < won.Count; i++)
        {
            if (i > 0) sb.Append("   <color=#FFFFFF80>•</color>   ");
            var r = won[i];
            sb.Append("<color=#").Append(r.IsHarmful ? badHex : goodHex).Append('>')
              .Append(r.BuildDisplayText()).Append("</color>");
        }
        return sb.ToString();
    }

    private void SetPlayHudVisible(bool on)
    {
        if (statusText != null) statusText.gameObject.SetActive(on);
        if (pipsRoot != null) pipsRoot.gameObject.SetActive(on);
        if (timerRoot != null) timerRoot.SetActive(on);
    }

    private void SetResultsVisible(bool on)
    {
        if (resultsTitle != null) resultsTitle.gameObject.SetActive(on);
        if (resultsText != null) resultsText.gameObject.SetActive(on);
    }

    // ------------------------------------------------------------------ entrance / per frame

    private void PlayEntrance()
    {
        if (ticket == null) return;
        entranceSeq?.Kill();
        ticket.localScale = Vector3.one * 0.6f;
        ticket.localRotation = Quaternion.Euler(0f, 0f, -8f);
        entranceSeq = DOTween.Sequence().SetUpdate(true)
            .AppendInterval(0.15f)
            .Append(ticket.DOScale(1f, 0.5f).SetEase(Ease.OutBack, 1.6f))
            .Join(ticket.DOLocalRotate(Vector3.zero, 0.5f).SetEase(Ease.OutBack, 1.6f));
    }

    private void Update()
    {
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        stars?.Update(dt);
        flakes?.Update(dt);

        if (ring != null && ticket != null) ring.Update(ticket, ticket.rect.size + new Vector2(10f, 10f), t);

        // "SCRATCH!" hints pulse until their window is touched, then fade out.
        for (int i = 0; i < hints.Count && i < panels.Count; i++)
        {
            var h = hints[i];
            if (h == null || panels[i] == null) continue;
            bool touched = panels[i].Surface.RevealedFraction > 0f || panels[i].IsRevealed;
            h.alpha = Mathf.MoveTowards(h.alpha, touched ? 0f : 1f, dt * 4f);
            float s = 1f + 0.07f * Mathf.Sin(t * 5f + i * 1.3f);
            h.rectTransform.localScale = new Vector3(s, s, 1f);
        }

        // Auto-reveal timer bar.
        if (timerRoot != null && timerFill != null && manager != null && !ending)
        {
            float rem = manager.AutoRevealRemaining;
            bool show = rem >= 0f && manager.AutoRevealTimeout > 0f;
            if (timerRoot.activeSelf != show) timerRoot.SetActive(show);
            if (show)
            {
                float k = Mathf.Clamp01(rem / manager.AutoRevealTimeout);
                timerFill.anchorMax = new Vector2(k, 1f);
                var img = timerFill.GetComponent<Image>();
                if (img != null)
                {
                    Color c = Color.Lerp(bad, theme, Mathf.Clamp01((rem - 3f) / 5f));
                    if (rem < 5f) c = Color.Lerp(c, Color.white, 0.5f + 0.5f * Mathf.Sin(t * 14f));
                    img.color = c;
                }
            }
        }
    }
}
