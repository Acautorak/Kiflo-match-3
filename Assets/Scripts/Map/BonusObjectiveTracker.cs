using System.Collections.Generic;
using UnityEngine;

public enum BonusObjectiveType
{
    /// <summary>Reach a single-move cascade of `target` chain steps.</summary>
    ReachChain,
    /// <summary>Clear `target` symbols in total this stage.</summary>
    ClearSymbols,
    /// <summary>Clear `target` Madness Symbols this stage.</summary>
    ClearMadnessSymbols,
    /// <summary>Fully break `target` locks this stage.</summary>
    BreakLocks,
    /// <summary>Trigger `target` special symbols this stage.</summary>
    TriggerSpecials,
    /// <summary>Clear the stage without taking any damage (target unused).</summary>
    NoDamage
}

/// <summary>One optional side-goal on a stage. Doesn't affect clearing the stage - only pays coins.</summary>
[System.Serializable]
public class BonusObjective
{
    public BonusObjectiveType type;
    public int target;
    public int progress;
    public int reward;
    public bool completed;

    public string Describe()
    {
        switch (type)
        {
            case BonusObjectiveType.ReachChain: return $"Reach a x{target} chain";
            case BonusObjectiveType.ClearSymbols: return $"Clear {target} symbols";
            case BonusObjectiveType.ClearMadnessSymbols: return $"Clear {target} {(target == 1 ? GameTerms.MadnessSymbol : GameTerms.MadnessSymbols)}";
            case BonusObjectiveType.BreakLocks: return $"Break {target} locks";
            case BonusObjectiveType.TriggerSpecials: return $"Trigger {target} special symbols";
            case BonusObjectiveType.NoDamage: return "Clear the stage without taking damage";
            default: return type.ToString();
        }
    }
}

/// <summary>
/// Rolls 1-2 optional objectives at the start of every stage (deterministic per run seed + stage
/// index), tracks them off existing events, and pays coins via CurrencyManager when completed.
/// Progress is not saved: resuming a save mid-stage re-rolls the same objectives from zero.
/// </summary>
public class BonusObjectiveTracker : MonoBehaviour
{
    public static BonusObjectiveTracker Instance { get; private set; }

    [SerializeField] private StageManager stageManager;

    [Header("Count")]
    [Min(0)] [SerializeField] private int minObjectives = 1;
    [Min(0)] [SerializeField] private int maxObjectives = 2;

    [Header("Rewards")]
    [Min(0)] [SerializeField] private int baseReward = 5;
    [Tooltip("Extra coins per stage index.")]
    [Min(0)] [SerializeField] private int rewardPerStage = 1;
    [Tooltip("NoDamage is the hardest objective - its reward is multiplied by this.")]
    [Min(1f)] [SerializeField] private float noDamageRewardMultiplier = 2f;

    [Header("Allowed Types")]
    [Tooltip("Turn off if your stages rarely/never spawn Madness Symbols - the objective would be unreachable.")]
    [SerializeField] private bool allowMadnessObjectives = true;
    [Tooltip("Lock objectives are only offered on stages that spawn or freeze locks anyway.")]
    [SerializeField] private bool allowLockObjectives = true;

    private readonly List<BonusObjective> objectives = new List<BonusObjective>();
    private bool active;
    private int lastHealth = -1;
    private bool tookDamage;

    public IReadOnlyList<BonusObjective> Current => objectives;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[BonusObjectiveTracker] Duplicate on '{name}' - '{Instance.name}' already holds Instance.");
            return;
        }
        Instance = this;
        if (stageManager == null) stageManager = FindAnyObjectByType<StageManager>();
    }

    private void OnEnable()
    {
        Unsub();
        EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Subscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Subscribe<GameOverEvent>(HandleGameOver);
        EventBus.Subscribe<ChainMatchedEvent>(HandleChain);
        EventBus.Subscribe<SymbolMatchedEvent>(HandleSymbolMatched);
        EventBus.Subscribe<MadnessSymbolClearedEvent>(HandleMadness);
        EventBus.Subscribe<LockLayerRemovedEvent>(HandleLock);
        EventBus.Subscribe<SpecialSymbolMatchedEvent>(HandleSpecial);
        EventBus.Subscribe<HealthChangedEvent>(HandleHealth);
    }

    private void OnDisable() => Unsub();

    private void Unsub()
    {
        EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Unsubscribe<GameOverEvent>(HandleGameOver);
        EventBus.Unsubscribe<ChainMatchedEvent>(HandleChain);
        EventBus.Unsubscribe<SymbolMatchedEvent>(HandleSymbolMatched);
        EventBus.Unsubscribe<MadnessSymbolClearedEvent>(HandleMadness);
        EventBus.Unsubscribe<LockLayerRemovedEvent>(HandleLock);
        EventBus.Unsubscribe<SpecialSymbolMatchedEvent>(HandleSpecial);
        EventBus.Unsubscribe<HealthChangedEvent>(HandleHealth);
    }

    // ---------- Generation ----------

    private void HandleStageStarted(StageStartedEvent evt)
    {
        objectives.Clear();
        tookDamage = false;
        active = true;

        int seed = stageManager != null ? stageManager.RunSeed : 0;
        var rng = new System.Random(unchecked(seed * 31 + evt.StageIndex * 7919 + 17));

        var types = new List<BonusObjectiveType>
        {
            BonusObjectiveType.ReachChain, BonusObjectiveType.ClearSymbols,
            BonusObjectiveType.TriggerSpecials, BonusObjectiveType.NoDamage
        };
        if (allowMadnessObjectives) types.Add(BonusObjectiveType.ClearMadnessSymbols);
        var stage = evt.Stage;
        bool locksPossible = stage != null && (stage.spawnLocksOnRefill || stage.frozenTileSpawnMode != FrozenTileSpawnMode.None);
        if (allowLockObjectives && locksPossible) types.Add(BonusObjectiveType.BreakLocks);

        int count = Mathf.Clamp(rng.Next(minObjectives, Mathf.Max(minObjectives, maxObjectives) + 1), 0, types.Count);
        int depth = Mathf.Max(0, evt.StageIndex);
        for (int i = 0; i < count; i++)
        {
            var type = types[rng.Next(types.Count)];
            types.Remove(type);

            int reward = baseReward + rewardPerStage * depth;
            if (type == BonusObjectiveType.NoDamage) reward = Mathf.RoundToInt(reward * noDamageRewardMultiplier);

            objectives.Add(new BonusObjective { type = type, target = TargetFor(type, depth), reward = reward });
        }

        EventBus.Publish(new BonusObjectivesSetEvent(objectives.ToArray()));
    }

    private static int TargetFor(BonusObjectiveType type, int depth)
    {
        switch (type)
        {
            case BonusObjectiveType.ReachChain: return Mathf.Min(8, 3 + depth / 3);
            case BonusObjectiveType.ClearSymbols: return 20 + 4 * depth;
            case BonusObjectiveType.ClearMadnessSymbols: return Mathf.Min(4, 1 + depth / 4);
            case BonusObjectiveType.BreakLocks: return Mathf.Min(8, 2 + depth / 3);
            case BonusObjectiveType.TriggerSpecials: return Mathf.Min(5, 2 + depth / 4);
            default: return 0;
        }
    }

    // ---------- Tracking ----------

    private void AddProgress(BonusObjectiveType type, int amount)
    {
        if (!active) return;
        foreach (var o in objectives)
        {
            if (o.type != type || o.completed) continue;
            o.progress = Mathf.Min(o.target, o.progress + amount);
            if (o.progress >= o.target) Complete(o);
            else EventBus.Publish(new BonusObjectiveProgressEvent(o));
        }
    }

    private void Complete(BonusObjective o)
    {
        if (o.completed) return;
        o.completed = true;
        CurrencyManager.Instance?.Add(o.reward, "bonus objective");
        EventBus.Publish(new BonusObjectiveProgressEvent(o));
        EventBus.Publish(new BonusObjectiveCompletedEvent(o));
        Debug.Log($"[BonusObjectiveTracker] Completed: {o.Describe()} (+{o.reward})");
    }

    private void HandleChain(ChainMatchedEvent evt)
    {
        if (!active) return;
        foreach (var o in objectives)
        {
            if (o.type != BonusObjectiveType.ReachChain || o.completed) continue;
            o.progress = Mathf.Max(o.progress, Mathf.Min(o.target, evt.ChainCount));
            if (o.progress >= o.target) Complete(o);
            else EventBus.Publish(new BonusObjectiveProgressEvent(o));
        }
    }

    private void HandleSymbolMatched(SymbolMatchedEvent evt) => AddProgress(BonusObjectiveType.ClearSymbols, 1);
    private void HandleMadness(MadnessSymbolClearedEvent evt) => AddProgress(BonusObjectiveType.ClearMadnessSymbols, 1);
    private void HandleSpecial(SpecialSymbolMatchedEvent evt) => AddProgress(BonusObjectiveType.TriggerSpecials, 1);

    private void HandleLock(LockLayerRemovedEvent evt)
    {
        if (evt.FullyUnlocked) AddProgress(BonusObjectiveType.BreakLocks, 1);
    }

    private void HandleHealth(HealthChangedEvent evt)
    {
        if (lastHealth >= 0 && evt.CurrentHealth < lastHealth) tookDamage = true;
        lastHealth = evt.CurrentHealth;
    }

    private void HandleStageCompleted(StageCompletedEvent evt)
    {
        if (!active) return;
        foreach (var o in objectives)
            if (o.type == BonusObjectiveType.NoDamage && !o.completed && !tookDamage)
                Complete(o);
        active = false;
    }

    private void HandleGameOver(GameOverEvent evt) => active = false;
}
