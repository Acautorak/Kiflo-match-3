using UnityEngine;

/// <summary>Disco plaque (bottom band, in place of the bonus-objectives line, which fades out while
/// it shows): the score multiplier, a rainbow countdown bar and the points scored during the party.
/// Score and goal stay visible - Disco is played on the normal board.</summary>
public class DiscoHud : ModeHudBase
{
    [SerializeField] private DiscoDanceDiscoManager manager;
    [Tooltip("Faded out while the plaque shows (e.g. HUD_Bottom/ObjectivesText).")]
    [SerializeField] private CanvasGroup[] fadeWhileShown = new CanvasGroup[0];

    private int points;

    protected override void Awake()
    {
        base.Awake();
        if (manager == null) manager = FindAnyObjectByType<DiscoDanceDiscoManager>();
    }

    protected override void OnEnable() { base.OnEnable(); EventBus.Subscribe<ScoreChangedEvent>(OnScore); }
    protected override void OnDisable() { base.OnDisable(); EventBus.Unsubscribe<ScoreChangedEvent>(OnScore); Fade(1f); }

    protected override void OnShow()
    {
        points = 0;
        float m = manager != null ? manager.ScoreMultiplier : 2f;
        SetValue("x" + (Mathf.Approximately(m, Mathf.Round(m)) ? Mathf.RoundToInt(m).ToString() : m.ToString("0.#")), true);
        SetSub("Every match scores more!");
        SetPips(0, 0);
        Fade(0f);
    }

    protected override void OnHide(bool survived)
    {
        Fade(1f);
        FeatureModeFrame.ReportResult(featureId, "+" + points.ToString("N0") + " party points");
    }

    private void OnScore(ScoreChangedEvent e)
    {
        if (!IsShowing || e.Delta <= 0) return;
        points += e.Delta;
        SetSub("+" + points.ToString("N0") + " points");
    }

    protected override void Tick(float t, float dt)
    {
        float k = 1f;
        if (manager != null && manager.Duration > 0f) k = manager.RemainingTime / manager.Duration;
        Color rainbow = Color.HSVToRGB(Mathf.Repeat(t * 0.35f, 1f), 0.75f, 1f);
        SetBar(k, rainbow);
        if (titleText != null) titleText.color = Color.Lerp(Color.white, rainbow, 0.35f);
    }

    private void Fade(float a)
    {
        foreach (var g in fadeWhileShown) if (g != null) g.alpha = a;
    }
}
