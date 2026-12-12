using System.Text;
using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// The parts of the in-game HUD that UIManager doesn't drive: health (as hearts), the Madness meter
/// bar, the coin counter and the stage's bonus objectives. Everything is optional - leave a field
/// empty to skip that part. Built and wired by Kiflo > Arrange UI.
///
/// Kept deliberately quiet so the board stays the focus: elements sit still in muted colours and
/// only pop briefly when something actually changes (a heart lost or gained, coins earned, an
/// objective completed).
/// </summary>
public class HudExtrasUI : MonoBehaviour
{
    [Header("Health")]
    [Tooltip("Shows health - as a row of hearts, or as text (hpFormat) when max HP is above maxHearts.")]
    [SerializeField] private TMP_Text hpLabel;
    [Tooltip("{0} = current HP, {1} = max HP. Used when max HP is too big for hearts.")]
    [SerializeField] private string hpFormat = "♥  {0} / {1}";
    [Tooltip("Up to this max HP, health is drawn as one heart per point.")]
    [Min(0)] [SerializeField] private int maxHearts = 10;
    [SerializeField] private Color heartFull = new Color(0.91f, 0.26f, 0.33f);
    [SerializeField] private Color heartEmpty = new Color(1f, 1f, 1f, 0.18f);

    [Header("Madness Meter")]
    [Tooltip("The bar's fill. Its right edge (anchorMax.x) is moved to show the meter, so rounded " +
             "sprites keep their shape.")]
    [SerializeField] private RectTransform madnessFill;
    [Min(0f)] [SerializeField] private float madnessFillSpeed = 4f;

    [Header("Coins")]
    [SerializeField] private TMP_Text coinText;
    [Tooltip("{0} = balance.")]
    [SerializeField] private string coinFormat = "● {0}";

    [Header("Bonus Objectives")]
    [SerializeField] private TMP_Text objectivesText;
    [Tooltip("Hidden while the stage has no bonus objectives. Optional.")]
    [SerializeField] private GameObject objectivesRoot;
    [Tooltip("Shown before an objective that's still open. Use '*' if your font has no star.")]
    [SerializeField] private string openMarker = "★";
    [Tooltip("Shown before a completed objective. Use '+' if your font has no check mark.")]
    [SerializeField] private string doneMarker = "✓";
    [SerializeField] private Color objectiveColor = new Color(0.80f, 0.82f, 0.92f, 0.75f);
    [SerializeField] private Color progressColor = new Color(0.80f, 0.82f, 0.92f, 0.5f);
    [SerializeField] private Color completedColor = new Color(0.55f, 0.86f, 0.55f);

    [Header("Change Pop")]
    [Tooltip("How much an element swells for a moment when its value changes. 0 = no pop.")]
    [Min(0f)] [SerializeField] private float popStrength = 0.25f;
    [Min(0.05f)] [SerializeField] private float popDuration = 0.35f;

    private float madnessTarget;
    private float madnessShown;
    private int lastHp = -1;
    private int lastCoins = -1;
    private BonusObjective[] objectives = System.Array.Empty<BonusObjective>();

    private void OnEnable()
    {
        Unsub();
        EventBus.Subscribe<HealthChangedEvent>(HandleHealth);
        EventBus.Subscribe<MadnessMeterChangedEvent>(HandleMadness);
        EventBus.Subscribe<CurrencyChangedEvent>(HandleCurrency);
        EventBus.Subscribe<BonusObjectivesSetEvent>(HandleObjectivesSet);
        EventBus.Subscribe<BonusObjectiveProgressEvent>(HandleObjectiveProgress);
        EventBus.Subscribe<BonusObjectiveCompletedEvent>(HandleObjectiveCompleted);
    }

    private void OnDisable() => Unsub();

    private void Unsub()
    {
        EventBus.Unsubscribe<HealthChangedEvent>(HandleHealth);
        EventBus.Unsubscribe<MadnessMeterChangedEvent>(HandleMadness);
        EventBus.Unsubscribe<CurrencyChangedEvent>(HandleCurrency);
        EventBus.Unsubscribe<BonusObjectivesSetEvent>(HandleObjectivesSet);
        EventBus.Unsubscribe<BonusObjectiveProgressEvent>(HandleObjectiveProgress);
        EventBus.Unsubscribe<BonusObjectiveCompletedEvent>(HandleObjectiveCompleted);
    }

    private void Start()
    {
        var health = FindAnyObjectByType<PlayerHealth>();
        if (health != null) SetHp(health.CurrentHealth, health.MaxHealth);

        // MadnessMeterFX (on the bar) animates the fill itself when present - don't fight it.
        if (madnessFill != null && madnessFill.parent != null && madnessFill.parent.GetComponent<MadnessMeterFX>() != null)
            madnessFill = null;

        var meter = FindAnyObjectByType<MadnessMeter>();
        madnessTarget = madnessShown = meter != null ? meter.Normalized : 0f;
        ApplyMadness();

        if (CurrencyManager.Instance != null) SetCoins(CurrencyManager.Instance.Balance);

        if (BonusObjectiveTracker.Instance != null)
        {
            var list = BonusObjectiveTracker.Instance.Current;
            objectives = new BonusObjective[list.Count];
            for (int i = 0; i < list.Count; i++) objectives[i] = list[i];
        }
        RefreshObjectives();
    }

    private void Update()
    {
        if (Mathf.Approximately(madnessShown, madnessTarget)) return;
        madnessShown = Mathf.MoveTowards(madnessShown, madnessTarget, madnessFillSpeed * Time.unscaledDeltaTime);
        ApplyMadness();
    }

    private void HandleHealth(HealthChangedEvent evt) => SetHp(evt.CurrentHealth, evt.MaxHealth);

    private void HandleMadness(MadnessMeterChangedEvent evt) =>
        madnessTarget = evt.Max > 0f ? Mathf.Clamp01(evt.Current / evt.Max) : 0f;

    private void HandleCurrency(CurrencyChangedEvent evt) => SetCoins(evt.Balance);

    private void HandleObjectivesSet(BonusObjectivesSetEvent evt)
    {
        objectives = evt.Objectives ?? System.Array.Empty<BonusObjective>();
        RefreshObjectives();
    }

    private void HandleObjectiveProgress(BonusObjectiveProgressEvent evt) => RefreshObjectives();

    private void HandleObjectiveCompleted(BonusObjectiveCompletedEvent evt)
    {
        RefreshObjectives();
        Pop(objectivesText, 0.6f);
    }

    private void SetHp(int current, int max)
    {
        if (hpLabel == null) return;

        if (max > 0 && max <= maxHearts)
        {
            string full = ColorUtility.ToHtmlStringRGBA(heartFull);
            string empty = ColorUtility.ToHtmlStringRGBA(heartEmpty);
            var sb = new StringBuilder("<cspace=0.12em>");
            for (int i = 0; i < max; i++)
                sb.Append($"<color=#{(i < current ? full : empty)}>♥</color>");
            hpLabel.text = sb.ToString();
        }
        else
        {
            hpLabel.text = string.Format(hpFormat, current, max);
        }

        if (lastHp >= 0 && current != lastHp) Pop(hpLabel, current < lastHp ? 1.4f : 0.8f);
        lastHp = current;
    }

    private void SetCoins(int balance)
    {
        if (coinText == null) return;
        coinText.text = string.Format(coinFormat, balance);
        if (lastCoins >= 0 && balance > lastCoins) Pop(coinText, 0.6f);
        lastCoins = balance;
    }

    private void ApplyMadness()
    {
        if (madnessFill == null) return;
        madnessFill.anchorMax = new Vector2(madnessShown, madnessFill.anchorMax.y);
        madnessFill.gameObject.SetActive(madnessShown > 0.001f);
    }

    private void RefreshObjectives()
    {
        if (objectivesRoot != null) objectivesRoot.SetActive(objectives.Length > 0);
        if (objectivesText == null) return;

        string Hex(Color c) => ColorUtility.ToHtmlStringRGBA(c);
        var sb = new StringBuilder();
        foreach (var o in objectives)
        {
            if (o == null) continue;
            if (sb.Length > 0) sb.Append('\n');
            if (o.completed)
            {
                sb.Append($"<color=#{Hex(completedColor)}>{doneMarker} {o.Describe()}  (+{o.reward})</color>");
            }
            else
            {
                sb.Append($"<color=#{Hex(objectiveColor)}>{openMarker} {o.Describe()}</color>");
                if (o.target > 1) sb.Append($"  <color=#{Hex(progressColor)}>{o.progress}/{o.target}</color>");
            }
        }
        objectivesText.text = sb.ToString();
    }

    /// <summary>Brief scale punch so a change catches the eye, then the element goes quiet again.</summary>
    private void Pop(TMP_Text text, float strength)
    {
        if (text == null || popStrength <= 0f) return;
        var t = text.transform;
        t.DOKill(true);
        t.DOPunchScale(Vector3.one * (popStrength * strength), popDuration, 6, 0.5f).SetUpdate(true);
    }
}
