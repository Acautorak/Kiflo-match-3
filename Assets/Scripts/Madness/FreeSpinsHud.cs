using UnityEngine;

/// <summary>Free Spins plaque (top band): TOTAL WIN counting up from everything scored during the
/// spins, plus a pip per spin (lit = used). The SPIN bar keeps the bottom band.</summary>
public class FreeSpinsHud : ModeHudBase
{
    [SerializeField] private FreeSpinsManager manager;

    private int total, shownWin, win;

    protected override void Awake()
    {
        base.Awake();
        if (manager == null) manager = FindAnyObjectByType<FreeSpinsManager>();
    }

    protected override void OnEnable()
    {
        base.OnEnable();
        EventBus.Subscribe<ScoreChangedEvent>(OnScore);
        if (manager != null) manager.OnSpinsRemainingChanged.AddListener(OnSpinsLeft);
    }

    protected override void OnDisable()
    {
        base.OnDisable();
        EventBus.Unsubscribe<ScoreChangedEvent>(OnScore);
        if (manager != null) manager.OnSpinsRemainingChanged.RemoveListener(OnSpinsLeft);
    }

    protected override void OnShow()
    {
        win = shownWin = 0;
        total = manager != null ? Mathf.Max(1, manager.SpinsRemaining) : 1;
        SetValue("0", false);
        SetSub("TOTAL WIN");
        SetBar(0f, primary);
        SetPips(0, total);
    }

    private void OnSpinsLeft(int left)
    {
        if (!IsShowing) return;
        total = Mathf.Max(total, left);
        SetPips(total - left, total);
        SetBar(total > 0 ? (total - left) / (float)total : 0f, highlight);
    }

    private void OnScore(ScoreChangedEvent e)
    {
        if (IsShowing && e.Delta > 0) win += e.Delta;
    }

    protected override void Tick(float t, float dt)
    {
        if (shownWin == win) return;
        // Count up like a slot's win meter.
        int step = Mathf.Max(1, Mathf.CeilToInt((win - shownWin) * Mathf.Min(1f, dt * 8f)));
        shownWin = Mathf.Min(win, shownWin + step);
        SetValue(shownWin.ToString("N0"), shownWin == win);
        if (shownWin == win) BurstAtValue(10);
    }

    protected override void OnHide(bool survived) =>
        FeatureModeFrame.ReportResult(featureId, "TOTAL WIN " + win.ToString("N0"));
}
