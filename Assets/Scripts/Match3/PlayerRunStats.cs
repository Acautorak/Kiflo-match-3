using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Per-run modifiers that powerups accumulate onto. Values here get folded into Board's chance
/// calculations (see Board.ApplyStageRules and its score-delta multiplier) and StageManager's
/// grace period - stage difficulty (StageGenerationConfig) sets each chance's baseline, these
/// stats shift it up or down from there. They are NOT permanent meta-progression: call
/// ResetForNewRun() whenever a fresh run starts (StageManager.StartNewRun() already does this)
/// so powerups never carry over between runs.
/// </summary>
public class PlayerRunStats : MonoBehaviour
{
    [Header("Current run modifiers - do not hand-tune these, powerups accumulate onto them at runtime")]
    [SerializeField] private float randomSpecialChanceBonus = 0f;
    [SerializeField] private float lockChanceReduction = 0f;
    [Tooltip("Chance (0-1), rolled once per matched group, that 1 random unburning/unlocked tile " +
             "adjacent to the match ignites and starts burning down (see BurningSystem). Baseline " +
             "0, so this is purely a powerup-granted chance, same shape as randomSpecialChanceBonus.")]
    [SerializeField] private float igniteOnMatchChanceBonus = 0f;
    [Tooltip("Chance (0-1), rolled once per matched group, that its cells combine into ONE " +
             "surviving symbol of the matched color (at a random one of their positions) instead " +
             "of all clearing independently. Baseline 0 - purely a powerup-granted chance, same " +
             "shape as igniteOnMatchChanceBonus. Scoring/events are unaffected either way - see " +
             "MatchResolver.Resolve for the actual mechanic.")]
    [SerializeField] private float combineOnMatchChanceBonus = 0f;
    [Tooltip("Chance (0-1), rolled once per matched group, that a bolt of chain lightning arcs " +
             "out and additionally clears chainLightningHitCountBonus random tiles elsewhere on " +
             "the board (locked tiles take a normal lock hit, same as being caught in a real " +
             "match). Baseline 0 - purely a powerup-granted chance, same shape as " +
             "igniteOnMatchChanceBonus. See MatchResolver.TryTriggerChainLightning.")]
    [SerializeField] private float chainLightningChanceBonus = 0f;
    [Tooltip("Added ON TOP OF a baseline of 5 (see PlayerRunStats.BaseChainLightningHitCount) - " +
             "how many EXTRA random tiles a single Chain Lightning proc hits, beyond the 5 it " +
             "already hits with zero powerups picked. Only matters if chainLightningChanceBonus " +
             "is > 0 (from this or another powerup) - a chance of 0 never procs regardless of hit count.")]
    [SerializeField] private int chainLightningHitCountBonus = 0;
    [Tooltip("Chance (0-1), rolled once per matched group, that the entire row/column the " +
             "triggering match's line ran along turns into a slot-machine reel: every symbol in " +
             "it spins (same conveyor mechanic as Free Spins) and re-lands with fresh random " +
             "types, possibly creating new matches that cascade normally. Baseline 0 - purely a " +
             "powerup-granted chance, same shape as chainLightningChanceBonus. See " +
             "MatchResolver.TriggerTensionSpin.")]
    [SerializeField] private float tensionSpinChanceBonus = 0f;
    [Tooltip("Chance (0-1), rolled once per matched group, that Magnet Pulse procs: finds the " +
             "single largest connected same-color blob anywhere on the board and pulls " +
             "magnetPulseHitCountBonus stray tiles of that color in from elsewhere, swapping each " +
             "onto the blob's border so it visibly grows - nudging the player toward an easy match " +
             "there without guaranteeing one. Baseline 0 - purely a powerup-granted chance, same " +
             "shape as chainLightningChanceBonus. See MatchResolver.TriggerMagnetPulse.")]
    [SerializeField] private float magnetPulseChanceBonus = 0f;
    [Tooltip("Added ON TOP OF a baseline of 1 (see PlayerRunStats.BaseMagnetPulseHitCount) - how " +
             "many EXTRA stray tiles get pulled into the cluster per proc, beyond the 1 pulled in " +
             "with zero powerups picked. Only matters if magnetPulseChanceBonus is > 0.")]
    [SerializeField] private int magnetPulseHitCountBonus = 0;
    [Tooltip("Chance (0-1), rolled once per matched group, that Meteor Shower procs: a 2x2 square " +
             "of tiles elsewhere on the board gets struck by a falling meteor (telegraphed flight " +
             "+ impact, see MatchResolver.TriggerMeteorShower), then those 4 tiles are collected " +
             "exactly like a real match - scored, locks damaged - and refilled, possibly cascading. " +
             "Baseline 0 - purely a powerup-granted chance, same shape as chainLightningChanceBonus.")]
    [SerializeField] private float meteorShowerChanceBonus = 0f;
    [Tooltip("Added ON TOP OF a baseline of 1 (see PlayerRunStats.BaseMeteorShowerCount) - how " +
             "many EXTRA separate 2x2 meteors fall per proc, beyond the 1 that falls with zero " +
             "powerups picked. Only matters if meteorShowerChanceBonus is > 0.")]
    [SerializeField] private int meteorShowerCountBonus = 0;
    [Tooltip("Chance (0-1), rolled once per matched group, that Vacuum procs: a tiny vacuum drives " +
             "across the board, sucking up loose tiles one after another - each is collected " +
             "exactly like a matched tile (scored, counts toward Collect goals) - and the gaps " +
             "refill through the normal collapse, possibly cascading. Baseline 0 - purely a " +
             "powerup-granted chance, same shape as chainLightningChanceBonus. See " +
             "MatchResolver.TriggerVacuum.")]
    [SerializeField] private float vacuumChanceBonus = 0f;
    [Tooltip("Added ON TOP OF a baseline of 3 (see PlayerRunStats.BaseVacuumCount) - how many " +
             "EXTRA tiles a single Vacuum proc sucks up, beyond the 3 it collects with zero " +
             "powerups picked. Only matters if vacuumChanceBonus is > 0.")]
    [SerializeField] private int vacuumCountBonus = 0;

    [Header("Storm family (see StormSystem)")]
    [Tooltip("Static Charge: tiles charged next to where each Chain Lightning proc struck.")]
    [SerializeField] private int staticChargePerProcBonus = 0;
    [Tooltip("Static Charge: random tiles charged at the start of every stage.")]
    [SerializeField] private int staticChargeAtStageStartBonus = 0;
    [Tooltip("Overload: chance (0-1) per lightning hit to fork into a new short chain.")]
    [SerializeField] private float overloadForkChanceBonus = 0f;
    [Tooltip("Overload: hits in each fork.")]
    [SerializeField] private int overloadForkHitsBonus = 0;
    [Tooltip("Overload: how many times forks can fork again (1 = forks don't fork).")]
    [SerializeField] private int overloadForkDepthBonus = 0;
    [Tooltip("Lightning Rod: > 0 = bolts strike frozen tiles first.")]
    [SerializeField] private int lightningTargetsFrozenBonus = 0;
    [Tooltip("Lightning Rod: extra ice layers a bolt chips off a frozen tile (the tile always survives the hit).")]
    [SerializeField] private int lightningExtraIceDamageBonus = 0;
    [Tooltip("Lightning Rod: > 0 = a tile a bolt breaks out of the ice becomes charged.")]
    [SerializeField] private int lightningThawChargesBonus = 0;
    [Tooltip("Capacitor: lightning hits needed to supercharge a tile. 0 = no Capacitor. Lv1 sets it, " +
             "later levels lower it (negative bonuses).")]
    [SerializeField] private int capacitorThresholdBonus = 0;

    [Header("Pyro family (see BurningSystem / PlayerHealth)")]
    [Tooltip("Wildfire: chance (0-1) that a tile burning out sets fire to tiles next to it.")]
    [SerializeField] private float wildfireChanceBonus = 0f;
    [Tooltip("Wildfire: how many neighbours one burn-out can set alight.")]
    [SerializeField] private int wildfireSpreadBonus = 0;
    [Tooltip("Thaw: 1 = burning tiles melt ice off the 4 tiles beside them each move, 2 = all 8 around them.")]
    [SerializeField] private int thawRangeBonus = 0;
    [Tooltip("Thaw: > 0 = a tile Thaw melts free catches fire.")]
    [SerializeField] private int thawIgnitesBonus = 0;
    [Tooltip("Kindling: coins earned per tile that burns out.")]
    [SerializeField] private int kindlingCoinsBonus = 0;
    [Tooltip("Kindling: extra score per tile that burns out.")]
    [SerializeField] private int kindlingScoreBonus = 0;
    [Tooltip("Phoenix: revives per run (a hit that would kill you leaves you alive instead).")]
    [SerializeField] private int phoenixChargesBonus = 0;
    [Tooltip("Phoenix: HP you come back with (at least 1).")]
    [SerializeField] private int phoenixReviveHealthBonus = 0;
    [Tooltip("Phoenix: tiles set on fire when you rise.")]
    [SerializeField] private int phoenixFireTilesBonus = 0;
    [Tooltip("Phoenix revives already used this run (runtime, saved).")]
    [SerializeField] private int phoenixUsed = 0;

    [Header("Vitality family (see PlayerHealth / Board / SymbolSpawner)")]
    [Tooltip("Thick Skin: swaps that make no match that cost no HP, per stage.")]
    [SerializeField] private int thickSkinBlocksBonus = 0;
    [Tooltip("Second Wind: lethal hits survived per stage.")]
    [SerializeField] private int secondWindChargesBonus = 0;
    [Tooltip("Second Wind: HP you are left with (at least 1).")]
    [SerializeField] private int secondWindHealthBonus = 0;
    [Tooltip("Overheal: coins per HP healed past full health.")]
    [SerializeField] private int overhealCoinsBonus = 0;
    [Tooltip("Overheal: score per HP healed past full health.")]
    [SerializeField] private int overhealScoreBonus = 0;
    [Tooltip("Favorite Color: chance (0-1) a new tile is the colour of your best Heart.")]
    [SerializeField] private float favoriteColorChanceBonus = 0f;
    // Per-stage uses (runtime only - reset on StageStartedEvent, not saved).
    private int thickSkinUsedThisStage;
    private int secondWindUsedThisStage;

    [Header("Fortune family (see CellModifierSystem / MatchResolver / CurrencyManager)")]
    [Tooltip("Hot Spots: chance (0-1) per matched group to frame its cells with a x2 multiplier.")]
    [SerializeField] private float hotSpotChanceBonus = 0f;
    [Tooltip("Hot Spots: > 0 = frames double when raised (x2, x4, x8, x16) instead of +1 up to x5.")]
    [SerializeField] private int hotSpotDoublingBonus = 0;
    [Tooltip("Jackpot: > 0 = a Tension Spin landing 3+ of one colour frames those cells.")]
    [SerializeField] private int jackpotFramesBonus = 0;
    [Tooltip("Jackpot: added to the x2 that Jackpot frames start at.")]
    [SerializeField] private int jackpotStartBonus = 0;
    [Tooltip("Loaded Reel: chance (0-1) each tile entering a Tension Spin copies the line's most common colour.")]
    [SerializeField] private float loadedReelChanceBonus = 0f;
    [Tooltip("Lucky Streak: extra score share per proc in the same move (0.1 = +10% per proc).")]
    [SerializeField] private float luckyStreakBonus = 0f;
    [Tooltip("High Roller: max interest coins per stage clear (1 coin per 10 held).")]
    [SerializeField] private int highRollerCapBonus = 0;

    [Header("Cosmic family (see MatchResolver: meteors, vacuum, combine)")]
    [Tooltip("Crater: > 0 = meteors smash 3x3 squares instead of 2x2.")]
    [SerializeField] private int craterSizeBonus = 0;
    [Tooltip("Crater: tiles around each impact set on fire.")]
    [SerializeField] private int craterIgniteBonus = 0;
    [Tooltip("Mothership: > 0 = the UFO goes for special tiles first and sets them off.")]
    [SerializeField] private int mothershipTargetsSpecialsBonus = 0;
    [Tooltip("Mothership: > 0 = each UFO trip leaves a Row or Column clear on the board.")]
    [SerializeField] private int mothershipDropsSpecialBonus = 0;
    [Tooltip("Fusion Core: > 0 = combining 4+ tiles makes a special (4: line clear, 5+: bomb).")]
    [SerializeField] private int fusionCoreBonus = 0;
    [Tooltip("Fusion Core: chance (0-1) that combining 3 tiles makes a line clear.")]
    [SerializeField] private float fusionTripleChanceBonus = 0f;
    [Tooltip("Fusion Core: > 0 = combining 5+ tiles makes a Color clear instead of a bomb.")]
    [SerializeField] private int fusionColorClearBonus = 0;
    [Tooltip("Event Horizon: share (0-1) of the Madness meter each Cosmic proc fills.")]
    [SerializeField] private float eventHorizonFillBonus = 0f;

    [SerializeField] private float scoreMultiplier = 1f;
    [SerializeField] private int bonusGraceMoves = 0;
    [SerializeField] private int kebabTapDamageBonus = 0;
    [Tooltip("Chance (0-1), rolled after every accepted move, that the FOLLOWING move becomes a " +
             "Grace Move (no damage taken, doesn't count toward a MoveCount stage goal) - see " +
             "GraceMoveController. Baseline 0, so this is purely a powerup-granted chance, same " +
             "shape as randomSpecialChanceBonus above.")]
    [SerializeField] private float graceMoveChanceBonus = 0f;

    /// <summary>
    /// Per-color score modifiers accumulated from powerups (see PowerupDefinition.colorEffects).
    /// Not hand-tuned in the Inspector for the same reason as the fields above - runtime-only state.
    /// </summary>
    [System.Serializable]
    public struct ColorBonus
    {
        public SymbolType color;
        public float scoreMultiplierBonus;
        public int flatScoreBonusPerCell;
        /// <summary>Chance (0-1) to heal when this color matches. Baseline 0 - powerups add to it.</summary>
        public float healChancePerMatch;
        /// <summary>HP restored if the chance above rolls a hit.</summary>
        public int healAmountOnMatch;
    }

    [SerializeField] private List<ColorBonus> colorBonuses = new List<ColorBonus>();

    /// <summary>Owned level of one leveled powerup this run, keyed by its asset name.</summary>
    [System.Serializable]
    public struct PowerupLevelEntry
    {
        public string id;
        public int level;
    }

    [Tooltip("Owned level per powerup this run (runtime-only, saved with the run).")]
    [SerializeField] private List<PowerupLevelEntry> powerupLevels = new List<PowerupLevelEntry>();

    public IReadOnlyList<PowerupLevelEntry> PowerupLevels => powerupLevels;

    /// <summary>How many levels of `powerup` the player owns this run (0 = not owned).</summary>
    public int GetPowerupLevel(PowerupDefinition powerup)
    {
        if (powerup == null) return 0;
        string id = powerup.name;
        for (int i = 0; i < powerupLevels.Count; i++)
            if (powerupLevels[i].id == id) return powerupLevels[i].level;
        return 0;
    }

    /// <summary>Records the owned level of `powerup`. Called by PowerupDefinition.ApplyNextLevel - it
    /// doesn't apply any effect itself.</summary>
    public void SetPowerupLevel(PowerupDefinition powerup, int level)
    {
        if (powerup == null) return;
        string id = powerup.name;
        for (int i = 0; i < powerupLevels.Count; i++)
        {
            if (powerupLevels[i].id != id) continue;
            powerupLevels[i] = new PowerupLevelEntry { id = id, level = Mathf.Max(0, level) };
            EventBus.Publish(new PlayerStatsChangedEvent(this));
            return;
        }
        powerupLevels.Add(new PowerupLevelEntry { id = id, level = Mathf.Max(0, level) });
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    /// <summary>How many times AddScoreMultiplier has been called this run - diagnostic only, logged alongside it.</summary>
    private int scoreMultiplierApplyCount = 0;

    /// <summary>Added directly to a stage's randomSpecialChance / gracePeriodRandomSpecialChance.</summary>
    public float RandomSpecialChanceBonus => randomSpecialChanceBonus;
    /// <summary>Chance (0-1, clamped) rolled once per matched group by BurningSystem.TryIgniteNearby.</summary>
    public float IgniteOnMatchChance => Mathf.Clamp01(igniteOnMatchChanceBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.Resolve.</summary>
    public float CombineOnMatchChance => Mathf.Clamp01(combineOnMatchChanceBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.TryTriggerChainLightning.</summary>
    public float ChainLightningChance => Mathf.Clamp01(chainLightningChanceBonus);
    /// <summary>How many tiles a Chain Lightning proc hits with zero powerups picked. Powerups
    /// only need to add ON TOP of this via chainLightningHitCountBonus - a Chain Lightning
    /// powerup that only raises chainLightningChanceBonus (the more common case, since chance is
    /// the interesting knob to buff repeatedly) still does something meaningful once it procs,
    /// rather than silently hitting 0 tiles.</summary>
    private const int BaseChainLightningHitCount = 5;

    /// <summary>Total tiles a Chain Lightning proc hits: the baseline above plus every powerup's chainLightningHitCountBonus.</summary>
    public int ChainLightningHitCount => Mathf.Max(0, BaseChainLightningHitCount + chainLightningHitCountBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.TriggerTensionSpin.</summary>
    public float TensionSpinChance => Mathf.Clamp01(tensionSpinChanceBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.TriggerMagnetPulse.</summary>
    public float MagnetPulseChance => Mathf.Clamp01(magnetPulseChanceBonus);

    /// <summary>How many stray tiles a Magnet Pulse proc pulls in with zero powerups picked - same
    /// "non-zero baseline" reasoning as BaseChainLightningHitCount, so a powerup that only raises
    /// magnetPulseChanceBonus still does something the moment it procs.</summary>
    private const int BaseMagnetPulseHitCount = 1;

    /// <summary>Total stray tiles a Magnet Pulse proc pulls in: the baseline above plus every powerup's magnetPulseHitCountBonus.</summary>
    public int MagnetPulseHitCount => Mathf.Max(0, BaseMagnetPulseHitCount + magnetPulseHitCountBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.TriggerMeteorShower.</summary>
    public float MeteorShowerChance => Mathf.Clamp01(meteorShowerChanceBonus);

    /// <summary>How many 2x2 meteors fall per proc with zero powerups picked - same non-zero
    /// baseline reasoning as BaseChainLightningHitCount/BaseMagnetPulseHitCount.</summary>
    private const int BaseMeteorShowerCount = 1;

    /// <summary>Total meteors a proc drops: the baseline above plus every powerup's meteorShowerCountBonus.</summary>
    public int MeteorShowerCount => Mathf.Max(0, BaseMeteorShowerCount + meteorShowerCountBonus);
    /// <summary>Chance (0-1, clamped) rolled once per matched group by MatchResolver.TriggerVacuum.</summary>
    public float VacuumChance => Mathf.Clamp01(vacuumChanceBonus);

    /// <summary>How many tiles a Vacuum proc collects with zero powerups picked - same non-zero
    /// baseline reasoning as BaseChainLightningHitCount/BaseMeteorShowerCount.</summary>
    private const int BaseVacuumCount = 3;

    /// <summary>Total tiles a Vacuum proc sucks up: the baseline above plus every powerup's vacuumCountBonus.</summary>
    public int VacuumCount => Mathf.Max(0, BaseVacuumCount + vacuumCountBonus);

    // --- Storm family (see StormSystem / PowerupEffect's Storm fields)
    public int StaticChargePerProc => Mathf.Max(0, staticChargePerProcBonus);
    public int StaticChargeAtStageStart => Mathf.Max(0, staticChargeAtStageStartBonus);
    public float OverloadForkChance => Mathf.Clamp(overloadForkChanceBonus, 0f, 0.9f);
    public int OverloadForkHits => Mathf.Max(0, overloadForkHitsBonus);
    public int OverloadForkDepth => Mathf.Clamp(overloadForkDepthBonus, 0, 3);
    public bool LightningTargetsFrozen => lightningTargetsFrozenBonus > 0;
    public int LightningExtraIceDamage => Mathf.Max(0, lightningExtraIceDamageBonus);
    public bool LightningThawCharges => lightningThawChargesBonus > 0;
    /// <summary>Lightning hits per Capacitor supercharge; 0 = no Capacitor. Never below 3 once owned.</summary>
    public int CapacitorThreshold => capacitorThresholdBonus > 0 ? Mathf.Max(3, capacitorThresholdBonus) : 0;

    // --- Pyro family (see BurningSystem / PlayerHealth / PowerupEffect's Pyro fields)
    public float WildfireChance => Mathf.Clamp(wildfireChanceBonus, 0f, 0.95f);
    public int WildfireSpread => Mathf.Max(0, wildfireSpreadBonus);
    public int ThawRange => Mathf.Clamp(thawRangeBonus, 0, 2);
    public bool ThawIgnites => thawIgnitesBonus > 0;
    public int KindlingCoins => Mathf.Max(0, kindlingCoinsBonus);
    public int KindlingScore => Mathf.Max(0, kindlingScoreBonus);
    public int PhoenixChargesLeft => Mathf.Max(0, phoenixChargesBonus - phoenixUsed);

    // --- Vitality family (see PlayerHealth / Board / SymbolSpawner)
    public int ThickSkinBlocks => Mathf.Max(0, thickSkinBlocksBonus);
    public int OverhealCoinsPerHp => Mathf.Max(0, overhealCoinsBonus);
    public int OverhealScorePerHp => Mathf.Max(0, overhealScoreBonus);

    /// <summary>Thick Skin: spends one of this stage's free no-match swaps, if any are left.</summary>
    public bool TryThickSkin()
    {
        if (thickSkinUsedThisStage >= ThickSkinBlocks) return false;
        thickSkinUsedThisStage++;
        return true;
    }

    /// <summary>Second Wind: spends one of this stage's lethal-hit saves, if any are left.</summary>
    public bool TrySecondWind(out int healthAfter)
    {
        healthAfter = Mathf.Max(1, secondWindHealthBonus);
        if (secondWindUsedThisStage >= Mathf.Max(0, secondWindChargesBonus)) return false;
        secondWindUsedThisStage++;
        return true;
    }

    /// <summary>Favorite Color: the colour of your best Heart (highest heal chance) and the chance
    /// a new tile takes it. False if no Favorite Color or no Heart.</summary>
    public bool TryGetFavoriteColor(out SymbolType color, out float chance)
    {
        color = default;
        chance = Mathf.Clamp(favoriteColorChanceBonus, 0f, 0.6f);
        if (chance <= 0f) return false;
        float best = 0f;
        foreach (var cb in colorBonuses)
            if (cb.healChancePerMatch > best) { best = cb.healChancePerMatch; color = cb.color; }
        return best > 0f;
    }

    private void OnEnable() => EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
    private void OnDisable() => EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);

    private void HandleStageStarted(StageStartedEvent evt)
    {
        thickSkinUsedThisStage = 0;
        secondWindUsedThisStage = 0;
    }

    // --- Fortune family (see CellModifierSystem / MatchResolver / CurrencyManager)
    public float HotSpotChance => Mathf.Clamp(hotSpotChanceBonus, 0f, 0.9f);
    public bool HotSpotDoubling => hotSpotDoublingBonus > 0;
    public bool JackpotFrames => jackpotFramesBonus > 0;
    /// <summary>Multiplier Jackpot frames start at (x2 + levels).</summary>
    public int JackpotStartMultiplier => 2 + Mathf.Max(0, jackpotStartBonus);
    public float LoadedReelChance => Mathf.Clamp(loadedReelChanceBonus, 0f, 0.9f);
    public float LuckyStreakPerProc => Mathf.Clamp(luckyStreakBonus, 0f, 1f);
    public int HighRollerCap => Mathf.Max(0, highRollerCapBonus);
    /// <summary>High Roller: coins held per interest coin.</summary>
    public const int HighRollerCoinsPerInterest = 10;

    // --- Cosmic family (see MatchResolver / PowerupEffect's Cosmic fields)
    /// <summary>Meteor impact square size: 2 normally, 3 with Crater.</summary>
    public int MeteorSquareSize => craterSizeBonus > 0 ? 3 : 2;
    public int CraterIgniteTiles => Mathf.Max(0, craterIgniteBonus);
    public bool MothershipTargetsSpecials => mothershipTargetsSpecialsBonus > 0;
    public bool MothershipDropsSpecial => mothershipDropsSpecialBonus > 0;
    public bool FusionCore => fusionCoreBonus > 0;
    public float FusionTripleChance => Mathf.Clamp01(fusionTripleChanceBonus);
    public bool FusionColorClear => fusionColorClearBonus > 0;
    public float EventHorizonFill => Mathf.Clamp(eventHorizonFillBonus, 0f, 0.5f);

    /// <summary>Phoenix: spends one revive if any are left. PlayerHealth calls this when a hit would
    /// bring HP to 0.</summary>
    public bool TryConsumePhoenix(out int reviveHealth, out int fireTiles)
    {
        reviveHealth = Mathf.Max(1, phoenixReviveHealthBonus);
        fireTiles = Mathf.Max(0, phoenixFireTilesBonus);
        if (PhoenixChargesLeft <= 0) return false;
        phoenixUsed++;
        StatsChanged();
        return true;
    }
    /// <summary>Subtracted directly from a stage's lockSpawnChance (covers both lock spawn and frozen-tile rolls).</summary>
    public float LockChanceReduction => lockChanceReduction;
    /// <summary>Multiplies every scoreDelta before it's added to the board's score.</summary>
    public float ScoreMultiplier => Mathf.Max(0f, scoreMultiplier);
    /// <summary>Added to a stage's gracePeriodMoves.</summary>
    public int BonusGraceMoves => Mathf.Max(0, bonusGraceMoves);
    /// <summary>Added to the base 1 tap damage dealt to Kebab Karnage asteroids per tap (see KebabKarnageManager).</summary>
    public int KebabTapDamageBonus => Mathf.Max(0, kebabTapDamageBonus);
    /// <summary>Chance (0-1, clamped) that the next move after any given move becomes a Grace Move - see GraceMoveController.</summary>
    public float GraceMoveChance => Mathf.Clamp01(graceMoveChanceBonus);

    public void ResetForNewRun()
    {
        randomSpecialChanceBonus = 0f;
        lockChanceReduction = 0f;
        igniteOnMatchChanceBonus = 0f;
        combineOnMatchChanceBonus = 0f;
        chainLightningChanceBonus = 0f;
        chainLightningHitCountBonus = 0;
        tensionSpinChanceBonus = 0f;
        magnetPulseChanceBonus = 0f;
        magnetPulseHitCountBonus = 0;
        meteorShowerChanceBonus = 0f;
        meteorShowerCountBonus = 0;
        vacuumChanceBonus = 0f;
        vacuumCountBonus = 0;
        staticChargePerProcBonus = 0;
        staticChargeAtStageStartBonus = 0;
        overloadForkChanceBonus = 0f;
        overloadForkHitsBonus = 0;
        overloadForkDepthBonus = 0;
        lightningTargetsFrozenBonus = 0;
        lightningExtraIceDamageBonus = 0;
        lightningThawChargesBonus = 0;
        capacitorThresholdBonus = 0;
        wildfireChanceBonus = 0f;
        wildfireSpreadBonus = 0;
        thawRangeBonus = 0;
        thawIgnitesBonus = 0;
        kindlingCoinsBonus = 0;
        kindlingScoreBonus = 0;
        phoenixChargesBonus = 0;
        phoenixReviveHealthBonus = 0;
        phoenixFireTilesBonus = 0;
        phoenixUsed = 0;
        thickSkinBlocksBonus = 0;
        secondWindChargesBonus = 0;
        secondWindHealthBonus = 0;
        overhealCoinsBonus = 0;
        overhealScoreBonus = 0;
        favoriteColorChanceBonus = 0f;
        thickSkinUsedThisStage = 0;
        secondWindUsedThisStage = 0;
        hotSpotChanceBonus = 0f;
        hotSpotDoublingBonus = 0;
        jackpotFramesBonus = 0;
        jackpotStartBonus = 0;
        loadedReelChanceBonus = 0f;
        luckyStreakBonus = 0f;
        highRollerCapBonus = 0;
        craterSizeBonus = 0;
        craterIgniteBonus = 0;
        mothershipTargetsSpecialsBonus = 0;
        mothershipDropsSpecialBonus = 0;
        fusionCoreBonus = 0;
        fusionTripleChanceBonus = 0f;
        fusionColorClearBonus = 0;
        eventHorizonFillBonus = 0f;
        scoreMultiplier = 1f;
        bonusGraceMoves = 0;
        kebabTapDamageBonus = 0;
        graceMoveChanceBonus = 0f;
        scoreMultiplierApplyCount = 0;
        colorBonuses.Clear();
        powerupLevels.Clear();
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddRandomSpecialChanceBonus(float amount)
    {
        if (amount == 0f) return;
        randomSpecialChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddIgniteChanceBonus(float amount)
    {
        if (amount == 0f) return;
        igniteOnMatchChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddCombineOnMatchChanceBonus(float amount)
    {
        if (amount == 0f) return;
        combineOnMatchChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddChainLightningChanceBonus(float amount)
    {
        if (amount == 0f) return;
        chainLightningChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddChainLightningHitCountBonus(int amount)
    {
        if (amount == 0) return;
        chainLightningHitCountBonus = Mathf.Max(0, chainLightningHitCountBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddTensionSpinChanceBonus(float amount)
    {
        if (amount == 0f) return;
        tensionSpinChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddMagnetPulseChanceBonus(float amount)
    {
        if (amount == 0f) return;
        magnetPulseChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddMagnetPulseHitCountBonus(int amount)
    {
        if (amount == 0) return;
        magnetPulseHitCountBonus = Mathf.Max(0, magnetPulseHitCountBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddMeteorShowerChanceBonus(float amount)
    {
        if (amount == 0f) return;
        meteorShowerChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddMeteorShowerCountBonus(int amount)
    {
        if (amount == 0) return;
        meteorShowerCountBonus = Mathf.Max(0, meteorShowerCountBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddVacuumChanceBonus(float amount)
    {
        if (amount == 0f) return;
        vacuumChanceBonus += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddVacuumCountBonus(int amount)
    {
        if (amount == 0) return;
        vacuumCountBonus = Mathf.Max(0, vacuumCountBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    // --- Storm family adders (one per field; all publish PlayerStatsChangedEvent)
    public void AddStaticChargePerProc(int amount) { if (amount != 0) { staticChargePerProcBonus += amount; StatsChanged(); } }
    public void AddStaticChargeAtStageStart(int amount) { if (amount != 0) { staticChargeAtStageStartBonus += amount; StatsChanged(); } }
    public void AddOverloadForkChance(float amount) { if (amount != 0f) { overloadForkChanceBonus += amount; StatsChanged(); } }
    public void AddOverloadForkHits(int amount) { if (amount != 0) { overloadForkHitsBonus += amount; StatsChanged(); } }
    public void AddOverloadForkDepth(int amount) { if (amount != 0) { overloadForkDepthBonus += amount; StatsChanged(); } }
    public void AddLightningTargetsFrozen(int amount) { if (amount != 0) { lightningTargetsFrozenBonus += amount; StatsChanged(); } }
    public void AddLightningExtraIceDamage(int amount) { if (amount != 0) { lightningExtraIceDamageBonus += amount; StatsChanged(); } }
    public void AddLightningThawCharges(int amount) { if (amount != 0) { lightningThawChargesBonus += amount; StatsChanged(); } }
    public void AddCapacitorThreshold(int amount) { if (amount != 0) { capacitorThresholdBonus += amount; StatsChanged(); } }
    // --- Pyro family adders
    public void AddWildfireChance(float amount) { if (amount != 0f) { wildfireChanceBonus += amount; StatsChanged(); } }
    public void AddWildfireSpread(int amount) { if (amount != 0) { wildfireSpreadBonus += amount; StatsChanged(); } }
    public void AddThawRange(int amount) { if (amount != 0) { thawRangeBonus += amount; StatsChanged(); } }
    public void AddThawIgnites(int amount) { if (amount != 0) { thawIgnitesBonus += amount; StatsChanged(); } }
    public void AddKindlingCoins(int amount) { if (amount != 0) { kindlingCoinsBonus += amount; StatsChanged(); } }
    public void AddKindlingScore(int amount) { if (amount != 0) { kindlingScoreBonus += amount; StatsChanged(); } }
    public void AddPhoenixCharges(int amount) { if (amount != 0) { phoenixChargesBonus += amount; StatsChanged(); } }
    public void AddPhoenixReviveHealth(int amount) { if (amount != 0) { phoenixReviveHealthBonus += amount; StatsChanged(); } }
    public void AddPhoenixFireTiles(int amount) { if (amount != 0) { phoenixFireTilesBonus += amount; StatsChanged(); } }
    // --- Vitality family adders
    public void AddThickSkinBlocks(int amount) { if (amount != 0) { thickSkinBlocksBonus += amount; StatsChanged(); } }
    public void AddSecondWindCharges(int amount) { if (amount != 0) { secondWindChargesBonus += amount; StatsChanged(); } }
    public void AddSecondWindHealth(int amount) { if (amount != 0) { secondWindHealthBonus += amount; StatsChanged(); } }
    public void AddOverhealCoins(int amount) { if (amount != 0) { overhealCoinsBonus += amount; StatsChanged(); } }
    public void AddOverhealScore(int amount) { if (amount != 0) { overhealScoreBonus += amount; StatsChanged(); } }
    public void AddFavoriteColorChance(float amount) { if (amount != 0f) { favoriteColorChanceBonus += amount; StatsChanged(); } }
    // --- Fortune family adders
    public void AddHotSpotChance(float amount) { if (amount != 0f) { hotSpotChanceBonus += amount; StatsChanged(); } }
    public void AddHotSpotDoubling(int amount) { if (amount != 0) { hotSpotDoublingBonus += amount; StatsChanged(); } }
    public void AddJackpotFrames(int amount) { if (amount != 0) { jackpotFramesBonus += amount; StatsChanged(); } }
    public void AddJackpotStart(int amount) { if (amount != 0) { jackpotStartBonus += amount; StatsChanged(); } }
    public void AddLoadedReelChance(float amount) { if (amount != 0f) { loadedReelChanceBonus += amount; StatsChanged(); } }
    public void AddLuckyStreak(float amount) { if (amount != 0f) { luckyStreakBonus += amount; StatsChanged(); } }
    public void AddHighRollerCap(int amount) { if (amount != 0) { highRollerCapBonus += amount; StatsChanged(); } }
    // --- Cosmic family adders
    public void AddCraterSize(int amount) { if (amount != 0) { craterSizeBonus += amount; StatsChanged(); } }
    public void AddCraterIgnite(int amount) { if (amount != 0) { craterIgniteBonus += amount; StatsChanged(); } }
    public void AddMothershipTargetsSpecials(int amount) { if (amount != 0) { mothershipTargetsSpecialsBonus += amount; StatsChanged(); } }
    public void AddMothershipDropsSpecial(int amount) { if (amount != 0) { mothershipDropsSpecialBonus += amount; StatsChanged(); } }
    public void AddFusionCore(int amount) { if (amount != 0) { fusionCoreBonus += amount; StatsChanged(); } }
    public void AddFusionTripleChance(float amount) { if (amount != 0f) { fusionTripleChanceBonus += amount; StatsChanged(); } }
    public void AddFusionColorClear(int amount) { if (amount != 0) { fusionColorClearBonus += amount; StatsChanged(); } }
    public void AddEventHorizonFill(float amount) { if (amount != 0f) { eventHorizonFillBonus += amount; StatsChanged(); } }
    private void StatsChanged() => EventBus.Publish(new PlayerStatsChangedEvent(this));

    public void AddLockChanceReduction(float amount)
    {
        if (amount == 0f) return;
        lockChanceReduction += amount;
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddScoreMultiplier(float amount)
    {
        if (amount == 0f) return;
        scoreMultiplierApplyCount++;
        float before = scoreMultiplier;
        scoreMultiplier = Mathf.Max(0f, scoreMultiplier + amount);
        // Diagnostic: if this count climbs far faster than "once per stage you actually picked
        // it", something's calling this more than once per real selection (duplicate PowerupManager/
        // UI instance in the scene, or the same PowerupDefinition listed twice in the pool asset).
        Debug.Log($"[PlayerRunStats] AddScoreMultiplier: {before} -> {scoreMultiplier} (+{amount}), call #{scoreMultiplierApplyCount} this run");
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddBonusGraceMoves(int amount)
    {
        if (amount == 0) return;
        bonusGraceMoves = Mathf.Max(0, bonusGraceMoves + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    /// <summary>Permanent (run-long) increase to Kebab Karnage tap damage, e.g. from a PowerupDefinition.</summary>
    public void AddKebabTapDamageBonus(int amount)
    {
        if (amount == 0) return;
        kebabTapDamageBonus = Mathf.Max(0, kebabTapDamageBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public void AddGraceMoveChanceBonus(float amount)
    {
        if (amount == 0f) return;
        graceMoveChanceBonus = Mathf.Clamp01(graceMoveChanceBonus + amount);
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    public float GetColorScoreMultiplierBonus(SymbolType color)
    {
        for (int i = 0; i < colorBonuses.Count; i++)
            if (colorBonuses[i].color == color) return colorBonuses[i].scoreMultiplierBonus;
        return 0f;
    }

    public int GetColorFlatScoreBonus(SymbolType color)
    {
        for (int i = 0; i < colorBonuses.Count; i++)
            if (colorBonuses[i].color == color) return colorBonuses[i].flatScoreBonusPerCell;
        return 0;
    }

    /// <summary>Chance (0-1, clamped) to heal when this color matches. Baseline 0.</summary>
    public float GetColorHealChance(SymbolType color)
    {
        for (int i = 0; i < colorBonuses.Count; i++)
            if (colorBonuses[i].color == color) return Mathf.Clamp01(colorBonuses[i].healChancePerMatch);
        return 0f;
    }

    /// <summary>HP restored if GetColorHealChance's roll succeeds.</summary>
    public int GetColorHealAmount(SymbolType color)
    {
        for (int i = 0; i < colorBonuses.Count; i++)
            if (colorBonuses[i].color == color) return colorBonuses[i].healAmountOnMatch;
        return 0;
    }

    /// <summary>Accumulates a color-targeted powerup's effect onto that color's running totals.</summary>
    public void AddColorEffect(SymbolType color, float scoreMultiplierBonus, int flatScoreBonusPerCell,
        float healChancePerMatch, int healAmountOnMatch)
    {
        if (scoreMultiplierBonus == 0f && flatScoreBonusPerCell == 0 && healChancePerMatch == 0f && healAmountOnMatch == 0)
            return;

        for (int i = 0; i < colorBonuses.Count; i++)
        {
            if (colorBonuses[i].color != color) continue;
            var b = colorBonuses[i];
            b.scoreMultiplierBonus += scoreMultiplierBonus;
            b.flatScoreBonusPerCell += flatScoreBonusPerCell;
            b.healChancePerMatch = Mathf.Clamp01(b.healChancePerMatch + healChancePerMatch);
            b.healAmountOnMatch += healAmountOnMatch;
            colorBonuses[i] = b;
            EventBus.Publish(new PlayerStatsChangedEvent(this));
            return;
        }

        colorBonuses.Add(new ColorBonus
        {
            color = color,
            scoreMultiplierBonus = scoreMultiplierBonus,
            flatScoreBonusPerCell = flatScoreBonusPerCell,
            healChancePerMatch = Mathf.Clamp01(healChancePerMatch),
            healAmountOnMatch = healAmountOnMatch
        });
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }

    /// <summary>Snapshots every accumulated modifier for SaveSystem. Called by Board.BuildSaveData.</summary>
    public PlayerRunStatsSaveData BuildSaveData()
    {
        var data = new PlayerRunStatsSaveData
        {
            randomSpecialChanceBonus = randomSpecialChanceBonus,
            lockChanceReduction = lockChanceReduction,
            igniteOnMatchChanceBonus = igniteOnMatchChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            combineOnMatchChanceBonus = combineOnMatchChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            chainLightningChanceBonus = chainLightningChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            chainLightningHitCountBonus = chainLightningHitCountBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            tensionSpinChanceBonus = tensionSpinChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            magnetPulseChanceBonus = magnetPulseChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            magnetPulseHitCountBonus = magnetPulseHitCountBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            meteorShowerChanceBonus = meteorShowerChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            meteorShowerCountBonus = meteorShowerCountBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            vacuumChanceBonus = vacuumChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            vacuumCountBonus = vacuumCountBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            staticChargePerProcBonus = staticChargePerProcBonus,
            staticChargeAtStageStartBonus = staticChargeAtStageStartBonus,
            overloadForkChanceBonus = overloadForkChanceBonus,
            overloadForkHitsBonus = overloadForkHitsBonus,
            overloadForkDepthBonus = overloadForkDepthBonus,
            lightningTargetsFrozenBonus = lightningTargetsFrozenBonus,
            lightningExtraIceDamageBonus = lightningExtraIceDamageBonus,
            lightningThawChargesBonus = lightningThawChargesBonus,
            capacitorThresholdBonus = capacitorThresholdBonus,
            wildfireChanceBonus = wildfireChanceBonus,
            wildfireSpreadBonus = wildfireSpreadBonus,
            thawRangeBonus = thawRangeBonus,
            thawIgnitesBonus = thawIgnitesBonus,
            kindlingCoinsBonus = kindlingCoinsBonus,
            kindlingScoreBonus = kindlingScoreBonus,
            phoenixChargesBonus = phoenixChargesBonus,
            phoenixReviveHealthBonus = phoenixReviveHealthBonus,
            phoenixFireTilesBonus = phoenixFireTilesBonus,
            phoenixUsed = phoenixUsed,
            thickSkinBlocksBonus = thickSkinBlocksBonus,
            secondWindChargesBonus = secondWindChargesBonus,
            secondWindHealthBonus = secondWindHealthBonus,
            overhealCoinsBonus = overhealCoinsBonus,
            overhealScoreBonus = overhealScoreBonus,
            favoriteColorChanceBonus = favoriteColorChanceBonus,
            hotSpotChanceBonus = hotSpotChanceBonus,
            hotSpotDoublingBonus = hotSpotDoublingBonus,
            jackpotFramesBonus = jackpotFramesBonus,
            jackpotStartBonus = jackpotStartBonus,
            loadedReelChanceBonus = loadedReelChanceBonus,
            luckyStreakBonus = luckyStreakBonus,
            highRollerCapBonus = highRollerCapBonus,
            craterSizeBonus = craterSizeBonus,
            craterIgniteBonus = craterIgniteBonus,
            mothershipTargetsSpecialsBonus = mothershipTargetsSpecialsBonus,
            mothershipDropsSpecialBonus = mothershipDropsSpecialBonus,
            fusionCoreBonus = fusionCoreBonus,
            fusionTripleChanceBonus = fusionTripleChanceBonus,
            fusionColorClearBonus = fusionColorClearBonus,
            eventHorizonFillBonus = eventHorizonFillBonus,
            scoreMultiplier = scoreMultiplier,
            bonusGraceMoves = bonusGraceMoves,
            kebabTapDamageBonus = kebabTapDamageBonus,
            graceMoveChanceBonus = graceMoveChanceBonus, // REQUIRES a matching field added to PlayerRunStatsSaveData - see note in RestoreFromSave
            colorBonuses = new ColorBonusSaveData[colorBonuses.Count],
            powerupLevels = new PowerupLevelSaveData[powerupLevels.Count]
        };

        for (int i = 0; i < powerupLevels.Count; i++)
            data.powerupLevels[i] = new PowerupLevelSaveData { id = powerupLevels[i].id, level = powerupLevels[i].level };

        for (int i = 0; i < colorBonuses.Count; i++)
        {
            var b = colorBonuses[i];
            data.colorBonuses[i] = new ColorBonusSaveData
            {
                color = b.color,
                scoreMultiplierBonus = b.scoreMultiplierBonus,
                flatScoreBonusPerCell = b.flatScoreBonusPerCell,
                healChancePerMatch = b.healChancePerMatch,
                healAmountOnMatch = b.healAmountOnMatch
            };
        }

        return data;
    }

    /// <summary>
    /// Restores every accumulated modifier from a save file, fully replacing current state
    /// (not additive). Called by Board.LoadFromSave. Passing null resets to a fresh run's
    /// baseline, same as ResetForNewRun().
    /// </summary>
    public void RestoreFromSave(PlayerRunStatsSaveData data)
    {
        if (data == null)
        {
            ResetForNewRun();
            return;
        }

        randomSpecialChanceBonus = data.randomSpecialChanceBonus;
        lockChanceReduction = data.lockChanceReduction;
        // NOTE: same caveat as graceMoveChanceBonus below - assumes PlayerRunStatsSaveData has a
        // `public float igniteOnMatchChanceBonus;` field; add it there if it isn't already present.
        igniteOnMatchChanceBonus = data.igniteOnMatchChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float combineOnMatchChanceBonus;` field; add it there if it isn't already present.
        combineOnMatchChanceBonus = data.combineOnMatchChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float chainLightningChanceBonus;` field; add it there if it isn't already present.
        chainLightningChanceBonus = data.chainLightningChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public int chainLightningHitCountBonus;` field; add it there if it isn't already present.
        chainLightningHitCountBonus = Mathf.Max(0, data.chainLightningHitCountBonus);
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float tensionSpinChanceBonus;` field; add it there if it isn't already present.
        tensionSpinChanceBonus = data.tensionSpinChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float magnetPulseChanceBonus;` field; add it there if it isn't already present.
        magnetPulseChanceBonus = data.magnetPulseChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public int magnetPulseHitCountBonus;` field; add it there if it isn't already present.
        magnetPulseHitCountBonus = Mathf.Max(0, data.magnetPulseHitCountBonus);
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float meteorShowerChanceBonus;` field; add it there if it isn't already present.
        meteorShowerChanceBonus = data.meteorShowerChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public int meteorShowerCountBonus;` field; add it there if it isn't already present.
        meteorShowerCountBonus = Mathf.Max(0, data.meteorShowerCountBonus);
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public float vacuumChanceBonus;` field; add it there if it isn't already present.
        vacuumChanceBonus = data.vacuumChanceBonus;
        // NOTE: same caveat - assumes PlayerRunStatsSaveData has a
        // `public int vacuumCountBonus;` field; add it there if it isn't already present.
        vacuumCountBonus = Mathf.Max(0, data.vacuumCountBonus);
        // Storm family - older saves don't have these and read as 0, which is "not owned".
        staticChargePerProcBonus = data.staticChargePerProcBonus;
        staticChargeAtStageStartBonus = data.staticChargeAtStageStartBonus;
        overloadForkChanceBonus = data.overloadForkChanceBonus;
        overloadForkHitsBonus = data.overloadForkHitsBonus;
        overloadForkDepthBonus = data.overloadForkDepthBonus;
        lightningTargetsFrozenBonus = data.lightningTargetsFrozenBonus;
        lightningExtraIceDamageBonus = data.lightningExtraIceDamageBonus;
        lightningThawChargesBonus = data.lightningThawChargesBonus;
        capacitorThresholdBonus = data.capacitorThresholdBonus;
        // Pyro family - older saves read as 0 ("not owned").
        wildfireChanceBonus = data.wildfireChanceBonus;
        wildfireSpreadBonus = data.wildfireSpreadBonus;
        thawRangeBonus = data.thawRangeBonus;
        thawIgnitesBonus = data.thawIgnitesBonus;
        kindlingCoinsBonus = data.kindlingCoinsBonus;
        kindlingScoreBonus = data.kindlingScoreBonus;
        phoenixChargesBonus = data.phoenixChargesBonus;
        phoenixReviveHealthBonus = data.phoenixReviveHealthBonus;
        phoenixFireTilesBonus = data.phoenixFireTilesBonus;
        phoenixUsed = Mathf.Max(0, data.phoenixUsed);
        // Vitality family - older saves read as 0 ("not owned").
        thickSkinBlocksBonus = data.thickSkinBlocksBonus;
        secondWindChargesBonus = data.secondWindChargesBonus;
        secondWindHealthBonus = data.secondWindHealthBonus;
        overhealCoinsBonus = data.overhealCoinsBonus;
        overhealScoreBonus = data.overhealScoreBonus;
        favoriteColorChanceBonus = data.favoriteColorChanceBonus;
        // Fortune family - older saves read as 0 ("not owned").
        hotSpotChanceBonus = data.hotSpotChanceBonus;
        hotSpotDoublingBonus = data.hotSpotDoublingBonus;
        jackpotFramesBonus = data.jackpotFramesBonus;
        jackpotStartBonus = data.jackpotStartBonus;
        loadedReelChanceBonus = data.loadedReelChanceBonus;
        luckyStreakBonus = data.luckyStreakBonus;
        highRollerCapBonus = data.highRollerCapBonus;
        // Cosmic family - older saves read as 0 ("not owned").
        craterSizeBonus = data.craterSizeBonus;
        craterIgniteBonus = data.craterIgniteBonus;
        mothershipTargetsSpecialsBonus = data.mothershipTargetsSpecialsBonus;
        mothershipDropsSpecialBonus = data.mothershipDropsSpecialBonus;
        fusionCoreBonus = data.fusionCoreBonus;
        fusionTripleChanceBonus = data.fusionTripleChanceBonus;
        fusionColorClearBonus = data.fusionColorClearBonus;
        eventHorizonFillBonus = data.eventHorizonFillBonus;
        scoreMultiplier = Mathf.Max(0f, data.scoreMultiplier);
        bonusGraceMoves = Mathf.Max(0, data.bonusGraceMoves);
        kebabTapDamageBonus = Mathf.Max(0, data.kebabTapDamageBonus);
        // NOTE: this line (and its BuildSaveData counterpart above) assume PlayerRunStatsSaveData
        // has a `public float graceMoveChanceBonus;` field - I don't have that class's source, so
        // add the field there yourself if it isn't already present, or this won't compile.
        graceMoveChanceBonus = Mathf.Clamp01(data.graceMoveChanceBonus);
        scoreMultiplierApplyCount = 0; // fresh diagnostic count for this session, not part of the save

        // Saves from before powerup levels existed have no powerupLevels - everything reads as
        // unowned (Lv0), so the shop will offer Lv1 again. Stats themselves are restored as-is.
        powerupLevels.Clear();
        if (data.powerupLevels != null)
            foreach (var pl in data.powerupLevels)
                if (pl != null && !string.IsNullOrEmpty(pl.id))
                    powerupLevels.Add(new PowerupLevelEntry { id = pl.id, level = Mathf.Max(0, pl.level) });

        colorBonuses.Clear();
        if (data.colorBonuses != null)
        {
            foreach (var cb in data.colorBonuses)
            {
                colorBonuses.Add(new ColorBonus
                {
                    color = cb.color,
                    scoreMultiplierBonus = cb.scoreMultiplierBonus,
                    flatScoreBonusPerCell = cb.flatScoreBonusPerCell,
                    healChancePerMatch = cb.healChancePerMatch,
                    healAmountOnMatch = cb.healAmountOnMatch
                });
            }
        }

        Debug.Log($"[PlayerRunStats] Restored from save: scoreMultiplier={scoreMultiplier}, " +
                  $"randomSpecialChanceBonus={randomSpecialChanceBonus}, lockChanceReduction={lockChanceReduction}, " +
                  $"igniteOnMatchChanceBonus={igniteOnMatchChanceBonus}, combineOnMatchChanceBonus={combineOnMatchChanceBonus}, " +
                  $"chainLightningChanceBonus={chainLightningChanceBonus}, chainLightningHitCountBonus={chainLightningHitCountBonus}, " +
                  $"tensionSpinChanceBonus={tensionSpinChanceBonus}, " +
                  $"magnetPulseChanceBonus={magnetPulseChanceBonus}, magnetPulseHitCountBonus={magnetPulseHitCountBonus}, " +
                  $"meteorShowerChanceBonus={meteorShowerChanceBonus}, meteorShowerCountBonus={meteorShowerCountBonus}, " +
                  $"vacuumChanceBonus={vacuumChanceBonus}, vacuumCountBonus={vacuumCountBonus}, " +
                  $"bonusGraceMoves={bonusGraceMoves}, kebabTapDamageBonus={kebabTapDamageBonus}, colorBonuses={colorBonuses.Count}, " +
                  $"powerupLevels={powerupLevels.Count}");
        EventBus.Publish(new PlayerStatsChangedEvent(this));
    }
}
