using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Watches for whatever a TutorialStepDefinition is triggered by (see TutorialTriggerType) and
/// shows the matching step via PopupManager - which is what actually pauses gameplay
/// (GameManager.EnterPopup) and restores it afterward. This script only ever decides WHICH step to
/// show and WHEN; it knows nothing about how popups pause the game, and PopupManager knows nothing
/// about tutorials.
///
/// Steps sharing a trigger queue up and show back-to-back as pages ("TIP 1/3" ... "Got it!"). A
/// step that's already queued or showing is never queued twice, so a trigger that fires many
/// times in one cascade (tiles igniting, damage) still shows its step once.
/// </summary>
public class TutorialSequencer : MonoBehaviour
{
    private const string SeenKeyPrefix = "tutorial_seen_";

    [Tooltip("Every tutorial step this scene should watch for. Add/remove/reorder assets here - " +
             "no code changes needed. Order only matters when multiple steps share a trigger " +
             "(they queue and show back-to-back in list order).")]
    [SerializeField] private List<TutorialStepDefinition> steps = new List<TutorialStepDefinition>();

    [Tooltip("Optional - only needed if any step uses onlyOnStageIndex. Auto-found if empty.")]
    [SerializeField] private StageManager stageManager;

    [Tooltip("Small label above every tutorial popup's title.")]
    [SerializeField] private string eyebrow = "TIP";

    private readonly HashSet<string> pending = new HashSet<string>();
    private Board board;
    private int lastHealth = -1;
    private bool meterWasEmpty = true;

    private void Awake()
    {
        if (stageManager == null) stageManager = FindAnyObjectByType<StageManager>();
        ValidateSteps();
    }

    /// <summary>
    /// Catches a common copy-paste mistake: two step assets both pointing at the same
    /// MadnessSymbolDefinition (e.g. a duplicated asset whose Trigger Madness Symbol field never
    /// got repointed at the new symbol). Both genuinely match, so spawning it would show two
    /// popups back-to-back for what looks like one symbol. This just makes that visible.
    /// </summary>
    private void ValidateSteps()
    {
        var seenTargets = new Dictionary<MadnessSymbolDefinition, TutorialStepDefinition>();
        foreach (var step in steps)
        {
            if (step == null || step.triggerType != TutorialTriggerType.MadnessSymbolSpawned) continue;
            if (step.triggerMadnessSymbol == null) continue;

            if (seenTargets.TryGetValue(step.triggerMadnessSymbol, out var existing))
                Debug.LogWarning($"[TutorialSequencer] '{existing.name}' and '{step.name}' both target the same " +
                                  $"Madness Symbol ('{step.triggerMadnessSymbol.name}') - spawning it will show BOTH " +
                                  "popups back-to-back. If that's not intentional, one of them likely still points " +
                                  "at the wrong symbol.", step);
            else
                seenTargets[step.triggerMadnessSymbol] = step;
        }
    }

    private void OnEnable()
    {
        EventBus.Subscribe<GameStateChangedEvent>(HandleStateChanged);
        EventBus.Subscribe<MadnessSymbolSpawnedEvent>(HandleMadnessSymbolSpawned);
        EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Subscribe<MapChoicesOfferedEvent>(HandleMapOpened);
        EventBus.Subscribe<ShopOpenedEvent>(HandleShopOpened);
        EventBus.Subscribe<HealthChangedEvent>(HandleHealth);
        EventBus.Subscribe<MadnessMeterChangedEvent>(HandleMeter);
        EventBus.Subscribe<BonusObjectivesSetEvent>(HandleObjectives);
        EventBus.Subscribe<SpecialSymbolCreatedEvent>(HandleSpecialCreated);
        EventBus.Subscribe<SpecialSymbolMatchedEvent>(HandleSpecialMatched);
        EventBus.Subscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Subscribe<TileIgnitedEvent>(HandleIgnited);
        EventBus.Subscribe<MapNodeEnteredEvent>(HandleNodeEntered);
        EventBus.Subscribe<GraceMoveArmedEvent>(HandleGraceArmed);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleStateChanged);
        EventBus.Unsubscribe<MadnessSymbolSpawnedEvent>(HandleMadnessSymbolSpawned);
        EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Unsubscribe<MapChoicesOfferedEvent>(HandleMapOpened);
        EventBus.Unsubscribe<ShopOpenedEvent>(HandleShopOpened);
        EventBus.Unsubscribe<HealthChangedEvent>(HandleHealth);
        EventBus.Unsubscribe<MadnessMeterChangedEvent>(HandleMeter);
        EventBus.Unsubscribe<BonusObjectivesSetEvent>(HandleObjectives);
        EventBus.Unsubscribe<SpecialSymbolCreatedEvent>(HandleSpecialCreated);
        EventBus.Unsubscribe<SpecialSymbolMatchedEvent>(HandleSpecialMatched);
        EventBus.Unsubscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Unsubscribe<TileIgnitedEvent>(HandleIgnited);
        EventBus.Unsubscribe<MapNodeEnteredEvent>(HandleNodeEntered);
        EventBus.Unsubscribe<GraceMoveArmedEvent>(HandleGraceArmed);
    }

    // ---------- Triggers ----------

    private void HandleStateChanged(GameStateChangedEvent evt)
    {
        // Arriving here because a popup closed and restored the prior state isn't a fresh entry
        // into evt.Current - treating it as one would make a step re-show the instant it closes.
        if (evt.Previous == GameManager.GameplayState.Popup) return;
        Fire(TutorialTriggerType.GameplayState, s => s.triggerState == evt.Current && StageMatches(s));
    }

    private void HandleMadnessSymbolSpawned(MadnessSymbolSpawnedEvent evt) =>
        Fire(TutorialTriggerType.MadnessSymbolSpawned, s => s.triggerMadnessSymbol == evt.Definition);

    private void HandleStageStarted(StageStartedEvent evt)
    {
        Fire(TutorialTriggerType.StageStarted, s => s.onlyOnStageIndex < 0 || s.onlyOnStageIndex == evt.StageIndex);
        if (evt.Stage != null && evt.Stage.goalType == StageGoalType.MadnessCleared)
            Fire(TutorialTriggerType.MadnessGoalStage);
        StartCoroutine(CheckLocksNextFrame()); // the board is filled during this same frame
    }

    private void HandleMapOpened(MapChoicesOfferedEvent evt) => Fire(TutorialTriggerType.MapOpened);
    private void HandleShopOpened(ShopOpenedEvent evt) => Fire(TutorialTriggerType.ShopOpened);

    private void HandleHealth(HealthChangedEvent evt)
    {
        bool lost = lastHealth >= 0 && evt.CurrentHealth < lastHealth;
        lastHealth = evt.CurrentHealth;
        if (lost) Fire(TutorialTriggerType.DamageTaken);
    }

    private void HandleMeter(MadnessMeterChangedEvent evt)
    {
        bool filling = evt.Current > 0f;
        if (filling && meterWasEmpty) Fire(TutorialTriggerType.MadnessMeterFilling);
        meterWasEmpty = !filling;
    }

    private void HandleObjectives(BonusObjectivesSetEvent evt)
    {
        if (evt.Objectives != null && evt.Objectives.Length > 0) Fire(TutorialTriggerType.BonusObjectivesShown);
    }

    private void HandleSpecialCreated(SpecialSymbolCreatedEvent evt) => Fire(TutorialTriggerType.SpecialSymbolCreated);

    private void HandleSpecialMatched(SpecialSymbolMatchedEvent evt)
    {
        if (evt.IsWonkyProc) Fire(TutorialTriggerType.WonkyProc);
    }

    private void HandlePlayerMove(PlayerMoveEvent evt) => StartCoroutine(CheckLocksNextFrame());
    private void HandleIgnited(TileIgnitedEvent evt) => Fire(TutorialTriggerType.TileIgnited);
    private void HandleGraceArmed(GraceMoveArmedEvent evt) => Fire(TutorialTriggerType.GraceMoveArmed);

    private void HandleNodeEntered(MapNodeEnteredEvent evt)
    {
        if (evt.Node == null) return;
        if (evt.Node.type == MapNodeType.Boss) Fire(TutorialTriggerType.BossEntered);
        else if (evt.Node.type == MapNodeType.Stage && evt.Node.shapePresetIndex >= 0) Fire(TutorialTriggerType.SpecialLayoutEntered);
    }

    private IEnumerator CheckLocksNextFrame()
    {
        if (!HasUnseen(TutorialTriggerType.LockOnBoard)) yield break;
        yield return null;
        if (board == null) board = FindAnyObjectByType<Board>();
        if (board == null) yield break;

        for (int x = 0; x < board.Width; x++)
            for (int y = 0; y < board.Height; y++)
                if (board.IsCellLocked(x, y))
                {
                    Fire(TutorialTriggerType.LockOnBoard);
                    yield break;
                }
    }

    // ---------- Showing ----------

    private bool StageMatches(TutorialStepDefinition step)
    {
        if (step.onlyOnStageIndex < 0) return true;
        int current = stageManager != null ? stageManager.CurrentStageIndex : -1;
        return step.onlyOnStageIndex == current;
    }

    /// <summary>Cheap pre-check so polling triggers (locks) don't scan the board once their steps are done.</summary>
    private bool HasUnseen(TutorialTriggerType type)
    {
        if (!TutorialSettings.TutorialsEnabled) return false;
        foreach (var step in steps)
            if (step != null && step.triggerType == type && !(step.showOnce && HasBeenSeen(step)) && !pending.Contains(step.Id))
                return true;
        return false;
    }

    private void Fire(TutorialTriggerType type, System.Func<TutorialStepDefinition, bool> matches = null)
    {
        if (!TutorialSettings.TutorialsEnabled) return;
        if (PopupManager.Instance == null) return;

        foreach (var step in steps)
        {
            if (step == null || step.triggerType != type) continue;
            if (matches != null && !matches(step)) continue;
            TryShow(step);
        }
    }

    private void TryShow(TutorialStepDefinition step)
    {
        if (step.showOnce && HasBeenSeen(step)) return;
        if (!pending.Add(step.Id)) return; // already queued or showing

        PopupManager.Instance.Show(new PopupRequest
        {
            Eyebrow = eyebrow,
            Title = step.title,
            Body = step.body,
            Icon = step.DisplayIcon,
            OnClosed = () =>
            {
                pending.Remove(step.Id);
                if (step.showOnce) MarkSeen(step);
            }
        });
    }

    private static bool HasBeenSeen(TutorialStepDefinition step) =>
        PlayerPrefs.GetInt(SeenKeyPrefix + step.Id, 0) == 1;

    private static void MarkSeen(TutorialStepDefinition step)
    {
        PlayerPrefs.SetInt(SeenKeyPrefix + step.Id, 1);
        PlayerPrefs.Save();
    }
}
