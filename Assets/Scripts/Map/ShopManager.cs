using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Replaces the old "pick 1 of N for free" screen. Opened by MapManager when the player enters a
/// Shop node. Offers priced powerups, lets the player buy any they can afford, and reroll the
/// offers that aren't sold out for an escalating price.
///
/// LEVELS: an offer always sells the NEXT level of its powerup (see PowerupDefinition.levels) - a
/// powerup you don't own is offered at Lv1, one you own at Lv2 is offered at Lv3, and so on. Price
/// = that level's cost scaled by depth. Maxed powerups never appear. Powerups you already own are
/// more likely to show up (ownedWeightMultiplier) so builds can come together.
///
/// Each offer has a limited stock, rolled between minStockPerOffer and maxStockPerOffer and capped
/// by the levels left to buy, so you can take a powerup up more than one level in one visit.
/// Repeatable powerups (Heal) instead get pricier per copy (priceIncreasePerPurchase).
///
/// UI contract: listen for ShopOpenedEvent / ShopOffersChangedEvent / CurrencyChangedEvent, draw
/// Offers + RerollCost, and call Purchase(i) / Reroll() / Leave().
/// </summary>
public class ShopManager : MonoBehaviour
{
    public static ShopManager Instance { get; private set; }

    public class ShopOffer
    {
        public PowerupDefinition powerup;
        /// <summary>Current price of the NEXT copy (goes up as copies are bought).</summary>
        public int price;
        /// <summary>Price of the first copy, before any purchase increase.</summary>
        public int basePrice;
        /// <summary>Copies left to buy.</summary>
        public int stock;
        /// <summary>Copies this offer started with.</summary>
        public int maxStock;
        /// <summary>Copies bought this visit.</summary>
        public int bought;
        /// <summary>Level the NEXT purchase grants (1 = not owned yet).</summary>
        public int nextLevel;
        /// <summary>Depth price multiplier this offer was rolled with.</summary>
        public float priceScale = 1f;
        /// <summary>True once every copy has been bought.</summary>
        public bool sold => stock <= 0;
    }

    [Header("References")]
    [SerializeField] private StageManager stageManager;
    [SerializeField] private PlayerRunStats playerRunStats;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("Pool")]
    [Tooltip("Same asset PowerupManager used. Only its powerups list is read here.")]
    [SerializeField] private PowerupPoolConfig poolConfig;

    [Header("Offers")]
    [Min(1)] [SerializeField] private int offersPerShop = 3;
    [Tooltip("Fewest copies an offer can have before it sells out.")]
    [Min(1)] [SerializeField] private int minStockPerOffer = 2;
    [Tooltip("Most copies an offer can have before it sells out. Each offer rolls its stock between these two.")]
    [Min(1)] [SerializeField] private int maxStockPerOffer = 3;

    [Header("Pricing")]
    [Tooltip("Price multiplier growth per stage cleared: price = level cost * (1 + this * stageIndex).")]
    [Min(0f)] [SerializeField] private float priceGrowthPerStage = 0.15f;
    [Tooltip("REPEATABLE powerups only (e.g. Heal): each copy bought this visit raises the price by this " +
             "fraction of its first price (0.25 = +25% per copy). Leveled powerups use each level's own cost instead.")]
    [Min(0f)] [SerializeField] private float priceIncreasePerPurchase = 0.25f;
    [Min(0)] [SerializeField] private int baseRerollCost = 10;
    [Tooltip("Added to the reroll cost after each reroll within the same shop visit.")]
    [Min(0)] [SerializeField] private int rerollCostIncrease = 5;

    [Header("Builds")]
    [Tooltip("Pool weight multiplier for powerups the player already owns (and hasn't maxed). " +
             "2 = twice as likely to be offered, so a build you started keeps showing up.")]
    [Min(0f)] [SerializeField] private float ownedWeightMultiplier = 2f;

    private readonly List<ShopOffer> offers = new List<ShopOffer>();
    private int openNodeId;
    private int openStageIndex;
    private int rerollsThisVisit;

    public bool IsOpen { get; private set; }
    public IReadOnlyList<ShopOffer> Offers => offers;
    public int RerollCost => baseRerollCost + rerollCostIncrease * rerollsThisVisit;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[ShopManager] Duplicate on '{name}' - '{Instance.name}' already holds Instance.");
            return;
        }
        Instance = this;
        if (stageManager == null) stageManager = FindAnyObjectByType<StageManager>();
        // Levels are tracked on PlayerRunStats - without it every offer would read as Lv1 forever.
        if (playerRunStats == null) playerRunStats = FindAnyObjectByType<PlayerRunStats>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
    }

    public void Open(int nodeId, int stageIndex)
    {
        openNodeId = nodeId;
        openStageIndex = stageIndex;
        rerollsThisVisit = 0;
        IsOpen = true;

        offers.Clear();
        AddOffers(offersPerShop);
        Debug.Log($"[ShopManager] Opened shop (node {nodeId}) with {offers.Count} offer(s).");
        EventBus.Publish(new ShopOpenedEvent());
    }

    /// <summary>Buys one copy of offer `index`.</summary>
    public bool Purchase(int index)
    {
        if (!IsOpen || index < 0 || index >= offers.Count) return false;
        var offer = offers[index];
        if (offer.sold || offer.powerup == null) return false;

        var wallet = CurrencyManager.Instance;
        if (wallet == null || !wallet.TrySpend(offer.price, "shop purchase")) return false;

        int applied = offer.powerup.ApplyNextLevel(playerRunStats, playerHealth);
        Debug.Log($"[ShopManager] Bought '{offer.powerup.title}' Lv{applied} for {offer.price} ({offer.stock - 1} left)");
        offer.stock--;
        offer.bought++;
        offer.nextLevel = applied + 1;

        if (offer.powerup.repeatable)
            offer.price = Mathf.RoundToInt(offer.basePrice * (1f + priceIncreasePerPurchase * offer.bought));
        else if (offer.powerup.IsMaxed(applied))
            offer.stock = 0; // safety: never sell past the last level
        else
            offer.price = ScaledCost(offer.powerup, offer.nextLevel, offer.priceScale);

        EventBus.Publish(new PowerupSelectedEvent(offer.powerup, applied));
        EventBus.Publish(new ShopOffersChangedEvent());
        return true;
    }

    /// <summary>Replaces every offer that isn't sold out with fresh offers. Sold-out ones stay.</summary>
    public bool Reroll()
    {
        if (!IsOpen) return false;

        var wallet = CurrencyManager.Instance;
        if (wallet == null || !wallet.TrySpend(RerollCost, "shop reroll")) return false;

        rerollsThisVisit++;
        int replaced = 0;
        for (int i = offers.Count - 1; i >= 0; i--)
        {
            if (offers[i].sold) continue;
            offers.RemoveAt(i);
            replaced++;
        }
        AddOffers(replaced);
        EventBus.Publish(new ShopOffersChangedEvent());
        return true;
    }

    public void Leave()
    {
        if (!IsOpen) return;
        IsOpen = false;
        offers.Clear();
        EventBus.Publish(new ShopClosedEvent());
    }

    private void AddOffers(int count)
    {
        if (poolConfig == null || poolConfig.powerups == null || count <= 0) return;

        // Don't show the same powerup twice at once (sold-out ones are fine to re-offer later).
        var onScreen = new HashSet<PowerupDefinition>();
        foreach (var o in offers) onScreen.Add(o.powerup);

        var pool = new List<PowerupDefinition>();
        foreach (var p in poolConfig.powerups)
        {
            if (p == null || onScreen.Contains(p) || pool.Contains(p)) continue;
            if (!p.IsOfferableTo(playerRunStats)) continue; // maxed, no levels, or requirement not met
            pool.Add(p);
        }

        int seed = stageManager != null ? stageManager.RunSeed : 0;
        // Distinct deterministic stream per shop node + reroll count, so rerolls differ from the
        // opening roll but a given run seed still reproduces the same shops.
        var rng = RunRandom.ForDepth(seed, openNodeId * 100 + rerollsThisVisit, stream: 3);

        int minStock = Mathf.Max(1, minStockPerOffer);
        int maxStock = Mathf.Max(minStock, maxStockPerOffer);

        count = Mathf.Min(count, pool.Count);
        float priceScale = 1f + priceGrowthPerStage * Mathf.Max(0, openStageIndex);
        for (int i = 0; i < count; i++)
        {
            var pick = WeightedPool.Pick(pool, PoolWeight, rng);
            pool.Remove(pick);

            int owned = OwnedLevel(pick);
            int nextLevel = owned + 1;
            int price = ScaledCost(pick, nextLevel, priceScale);
            int stock = rng.Next(minStock, maxStock + 1);
            if (!pick.repeatable)
                stock = Mathf.Min(stock, pick.LevelCount - owned); // can't buy past the last level

            offers.Add(new ShopOffer
            {
                powerup = pick,
                price = price,
                basePrice = price,
                stock = stock,
                maxStock = stock,
                nextLevel = nextLevel,
                priceScale = priceScale
            });
        }
    }

    private int OwnedLevel(PowerupDefinition p) => playerRunStats != null ? playerRunStats.GetPowerupLevel(p) : 0;

    private float PoolWeight(PowerupDefinition p)
    {
        bool owned = !p.repeatable && OwnedLevel(p) > 0;
        return owned ? p.weight * ownedWeightMultiplier : p.weight;
    }

    private static int ScaledCost(PowerupDefinition p, int level, float priceScale) =>
        Mathf.Max(0, Mathf.RoundToInt(p.CostForLevel(level) * priceScale));
}
