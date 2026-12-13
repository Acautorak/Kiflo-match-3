using UnityEngine;

[System.Serializable]
public class MetaSaveData
{
    public int coins;
    public int lifetimeEarned;
}

/// <summary>
/// The wallet. Earned on stage clear (scaling with depth, bonus for a Boss node) and from "special
/// tiles" (Madness Symbols cleared, locks fully broken). Bonus objectives pay out through Add() too
/// (see BonusObjectiveTracker).
///
/// By default coins belong to one run: a new run (NewRunStartedEvent) resets the wallet to
/// startingCoins. Tick keepCoinsBetweenRuns to carry the balance over instead. Resuming a saved run
/// keeps its balance either way.
///
/// Default values are tuned so a shop visit affords roughly 2 powerups at any depth, assuming a
/// shop every ~3 stages and ShopManager's +15%/stage price growth. Kiflo > Apply Coin Balance
/// writes these values into the scene's components.
/// </summary>
public class CurrencyManager : MonoBehaviour
{
    public static CurrencyManager Instance { get; private set; }

    private const string FileName = "match3_meta.json";

    [Header("Run")]
    [Tooltip("Off: every new run starts with startingCoins. On: coins carry over from run to run.")]
    [SerializeField] private bool keepCoinsBetweenRuns = false;
    [Min(0)] [SerializeField] private int startingCoins = 0;

    [Header("Stage Clear Payout")]
    [Min(0)] [SerializeField] private int stageClearBase = 10;
    [Tooltip("Extra coins per stage already cleared this run (stage index 0 = +0).")]
    [Min(0)] [SerializeField] private int stageClearPerStage = 1;
    [Tooltip("Extra coins when the cleared node was a Boss node.")]
    [Min(0)] [SerializeField] private int bossClearBonus = 30;

    [Header("Special Tile Rewards")]
    [Tooltip("Coins per Madness Symbol cleared (matched or caught in a special).")]
    [Min(0)] [SerializeField] private int madnessSymbolReward = 1;
    [Tooltip("Coins each time a lock is fully broken (all layers gone).")]
    [Min(0)] [SerializeField] private int lockBrokenReward = 1;

    private MetaSaveData data;

    public int Balance => data.coins;
    public int LifetimeEarned => data.lifetimeEarned;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[CurrencyManager] Duplicate on '{name}' - '{Instance.name}' already holds Instance.");
            return;
        }
        Instance = this;
        data = MetaSaveSystem.Load<MetaSaveData>(FileName) ?? new MetaSaveData();
    }

    private void Start()
    {
        if (Instance != this) return;
        EventBus.Publish(new CurrencyChangedEvent(data.coins, 0, "init"));
    }

    private void OnEnable()
    {
        Unsub();
        EventBus.Subscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Subscribe<MadnessSymbolClearedEvent>(HandleMadnessCleared);
        EventBus.Subscribe<LockLayerRemovedEvent>(HandleLockLayerRemoved);
        EventBus.Subscribe<NewRunStartedEvent>(HandleNewRun);
    }

    private void OnDisable() => Unsub();

    private void Unsub()
    {
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Unsubscribe<MadnessSymbolClearedEvent>(HandleMadnessCleared);
        EventBus.Unsubscribe<LockLayerRemovedEvent>(HandleLockLayerRemoved);
        EventBus.Unsubscribe<NewRunStartedEvent>(HandleNewRun);
    }

    public bool CanAfford(int amount) => data != null && data.coins >= amount;

    public void Add(int amount, string reason)
    {
        if (data == null || amount <= 0) return;
        data.coins += amount;
        data.lifetimeEarned += amount;
        Persist(amount, reason);
    }

    /// <summary>Deducts and returns true if affordable; otherwise changes nothing and returns false.</summary>
    public bool TrySpend(int amount, string reason)
    {
        if (data == null || amount < 0 || data.coins < amount) return false;
        if (amount == 0) return true;
        data.coins -= amount;
        Persist(-amount, reason);
        return true;
    }

    private void Persist(int delta, string reason)
    {
        MetaSaveSystem.Save(FileName, data);
        EventBus.Publish(new CurrencyChangedEvent(data.coins, delta, reason));
    }

    private void HandleNewRun(NewRunStartedEvent evt)
    {
        if (data == null || keepCoinsBetweenRuns) return;
        int delta = startingCoins - data.coins;
        data.coins = startingCoins;
        Persist(delta, "new run");
    }

    private PlayerRunStats runStats;

    private void HandleStageCompleted(StageCompletedEvent evt)
    {
        // High Roller (Fortune powerup): interest on coins held going into the payout.
        if (runStats == null) runStats = FindAnyObjectByType<PlayerRunStats>();
        int interestCap = runStats != null ? runStats.HighRollerCap : 0;
        if (interestCap > 0 && data != null)
        {
            int interest = Mathf.Min(interestCap, data.coins / PlayerRunStats.HighRollerCoinsPerInterest);
            if (interest > 0) Add(interest, "interest");
        }

        int payout = stageClearBase + stageClearPerStage * Mathf.Max(0, evt.StageIndex);
        var node = MapManager.Instance != null ? MapManager.Instance.CurrentNode : null;
        if (node != null && node.type == MapNodeType.Boss) payout += bossClearBonus;
        Add(payout, "stage clear");
    }

    private void HandleMadnessCleared(MadnessSymbolClearedEvent evt) => Add(madnessSymbolReward, "madness symbol");

    private void HandleLockLayerRemoved(LockLayerRemovedEvent evt)
    {
        if (evt.FullyUnlocked) Add(lockBrokenReward, "lock broken");
    }

    [ContextMenu("Debug: Add 100 Coins")]
    private void DebugAdd() => Add(100, "debug");
}
