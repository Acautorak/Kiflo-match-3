using UnityEngine;

/// <summary>
/// Designer-facing asset: one powerup the player can buy in the shop (or pick in the legacy
/// pick-one flow). Create via Assets > Create > Match3 > Roguelike > Powerup.
///
/// LEVELS: a powerup is a list of levels. Buying it the first time applies levels[0] (Lv1),
/// buying it again applies levels[1] (Lv2), and so on - each level's effect is ADDED on top of the
/// levels before it, so Lv3's entry only holds what Lv3 adds. Once every level is owned the
/// powerup is MAXED and stops appearing in the shop. The current level per powerup lives in
/// PlayerRunStats (GetPowerupLevel) and is saved with the run.
///
/// Make Lv1 strong enough to notice in the very next stage - a +1% proc chance procs roughly once
/// every few stages, which reads as "I paid for nothing". Later levels can push a different axis
/// (hit count, area, heal amount) instead of just more chance.
///
/// REPEATABLE: for consumables like Heal. Has no level cap - every purchase re-applies the LAST
/// entry in levels, and the shop prices copies with ShopManager.priceIncreasePerPurchase.
/// </summary>
[CreateAssetMenu(fileName = "Powerup", menuName = "Match3/Roguelike/Powerup")]
public class PowerupDefinition : ScriptableObject
{
    [Header("Presentation")]
    public string title;
    [Tooltip("General one-line summary. Each level's own description is what the shop shows for that " +
             "level - this is only the fallback when a level's description is left empty.")]
    [TextArea] public string description;
    public Sprite icon;
    [Tooltip("Weight in the random offer pool - higher shows up more often. Doesn't affect strength.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Build family - sets this powerup's color in the shop, on the map bar, in Cookie Smash. " +
             "Palette lives in PowerupFamilyStyle.")]
    public PowerupFamily family = PowerupFamily.None;

    /// <summary>This powerup's family color (see PowerupFamilyStyle).</summary>
    public Color FamilyColor => PowerupFamilyStyle.ColorOf(family);

    [Tooltip("Only offered once the player owns at least one of these (any level). Leave empty to " +
             "always be offerable. Use it for payoffs that do nothing on their own - e.g. Overload " +
             "needs something that makes lightning first.")]
    public PowerupDefinition[] requiresAnyOf = new PowerupDefinition[0];

    /// <summary>True if this can be offered to a player with these stats: not maxed, and any
    /// requiresAnyOf condition met. Shop, the legacy picker and Cookie Smash all use this.</summary>
    public bool IsOfferableTo(PlayerRunStats stats)
    {
        int owned = stats != null ? stats.GetPowerupLevel(this) : 0;
        if (IsMaxed(owned)) return false;
        if (requiresAnyOf == null || requiresAnyOf.Length == 0) return true;
        if (stats == null) return false;
        foreach (var r in requiresAnyOf)
            if (r != null && stats.GetPowerupLevel(r) > 0) return true;
        return false;
    }

    [Header("Levels")]
    [Tooltip("Consumable (e.g. Heal): no level cap, every purchase re-applies the last level entry.")]
    public bool repeatable;
    [Tooltip("Lv1 is element 0. Each entry's effect is added ON TOP of all previous levels.")]
    public PowerupLevel[] levels = new PowerupLevel[0];

    /// <summary>Number of authored levels (0 = misconfigured, never offered).</summary>
    public int LevelCount => levels != null ? levels.Length : 0;

    /// <summary>Highest level this powerup can reach. Repeatables never max out.</summary>
    public int MaxLevel => repeatable ? int.MaxValue : LevelCount;

    /// <summary>True if a player already owning `ownedLevel` levels can't buy any more.</summary>
    public bool IsMaxed(int ownedLevel) => LevelCount == 0 || (!repeatable && ownedLevel >= LevelCount);

    /// <summary>Level data for a 1-based level. Repeatables (and anything past the end) clamp to the last entry.</summary>
    public PowerupLevel GetLevel(int level)
    {
        if (LevelCount == 0) return null;
        int i = Mathf.Clamp(level - 1, 0, LevelCount - 1);
        return levels[i];
    }

    /// <summary>Unscaled shop cost of buying `level` (1-based). ShopManager scales it by depth.</summary>
    public int CostForLevel(int level)
    {
        var l = GetLevel(level);
        return l != null ? l.cost : 0;
    }

    /// <summary>Text for what buying `level` (1-based) does - the level's own description, or the general one.</summary>
    public string DescriptionForLevel(int level)
    {
        var l = GetLevel(level);
        return l != null && !string.IsNullOrEmpty(l.description) ? l.description : description;
    }

    /// <summary>Short level badge for UI: "NEW", "Lv 3/5", or "" for repeatables.</summary>
    public string LevelLabel(int nextLevel)
    {
        if (repeatable) return "";
        if (nextLevel <= 1) return "NEW";
        return $"Lv {nextLevel}/{LevelCount}";
    }

    /// <summary>
    /// Buys the next level: reads the owned level from `stats`, applies the next level's effect, and
    /// records the new level. Returns the level that was applied (1-based), or 0 if nothing was
    /// applied (maxed / no levels). With no stats component, applies Lv1 so nothing silently breaks.
    /// </summary>
    public int ApplyNextLevel(PlayerRunStats stats, PlayerHealth health)
    {
        int owned = stats != null ? stats.GetPowerupLevel(this) : 0;
        if (IsMaxed(owned))
        {
            Debug.LogWarning($"[PowerupDefinition] '{name}' is already maxed (Lv {owned}) - nothing applied.");
            return 0;
        }

        int next = owned + 1;
        GetLevel(next).Apply(stats, health);
        if (stats != null) stats.SetPowerupLevel(this, next);
        return next;
    }

#if UNITY_EDITOR
    /// <summary>
    /// Catches the "entered 9 meaning 9%" mistake at edit time - scoreMultiplierBonus (and its
    /// per-color equivalent) are raw fractions (0.1 = +10%), not whole percentages.
    /// </summary>
    private void OnValidate()
    {
        if (LevelCount == 0)
        {
            Debug.LogWarning($"[PowerupDefinition] '{name}' has no levels - it will never be offered. " +
                             "Add at least one entry under Levels.", this);
            return;
        }

        for (int i = 0; i < levels.Length; i++)
        {
            var l = levels[i];
            if (l == null) continue;
            if (Mathf.Abs(l.scoreMultiplierBonus) > 1f)
                Debug.LogWarning($"[PowerupDefinition] '{name}' Lv{i + 1}: scoreMultiplierBonus is {l.scoreMultiplierBonus}. " +
                                 $"This field is a fraction (0.1 = +10%). Did you mean {l.scoreMultiplierBonus / 100f}?", this);
            if (l.colorEffects == null) continue;
            foreach (var ce in l.colorEffects)
                if (ce != null && Mathf.Abs(ce.scoreMultiplierBonus) > 1f)
                    Debug.LogWarning($"[PowerupDefinition] '{name}' Lv{i + 1}: color {ce.color} scoreMultiplierBonus " +
                                     $"{ce.scoreMultiplierBonus} - likely meant {ce.scoreMultiplierBonus / 100f}.", this);
        }
    }
#endif
}

/// <summary>One level of a PowerupDefinition: its shop cost, its text, and the effect it adds.</summary>
[System.Serializable]
public class PowerupLevel : PowerupEffect
{
    [Tooltip("What buying THIS level does, shown in the shop (e.g. \"15% chance, zaps 5 tiles\").")]
    [TextArea] public string description;
    [Tooltip("Shop price in coins at stage 0. ShopManager scales it up with depth.")]
    [Min(0)] public int cost = 20;
}

/// <summary>
/// The stat changes one powerup level adds. Leave any field at 0 to skip it - a level can combine
/// several bonuses or just do one thing.
/// </summary>
[System.Serializable]
public class PowerupEffect
{
    [Header("Effect - leave any at 0 to skip it")]
    [Tooltip("Added to PlayerRunStats.RandomSpecialChanceBonus (the 'Wonky' chance: a random special on gravity, on top of the stage's own wonkyChance).")]
    public float randomSpecialChanceBonus;
    [Tooltip("Added to PlayerRunStats.IgniteOnMatchChance (0-1) - rolled once per matched group: 1 random " +
             "tile next to the match starts burning and is collected when it burns out. See BurningSystem.")]
    [Range(0f, 1f)] public float igniteOnMatchChanceBonus;
    [Tooltip("Added to PlayerRunStats.CombineOnMatchChance (0-1) - rolled once per matched group: the group's " +
             "cells combine into ONE surviving symbol instead of all clearing. See MatchResolver.TryResolveCombine.")]
    [Range(0f, 1f)] public float combineOnMatchChanceBonus;
    [Tooltip("Added to PlayerRunStats.ChainLightningChance (0-1) - rolled once per matched group: a bolt clears " +
             "ChainLightningHitCount random tiles elsewhere. See MatchResolver.TryTriggerChainLightning.")]
    [Range(0f, 1f)] public float chainLightningChanceBonus;
    [Tooltip("Extra Chain Lightning hits ON TOP OF the baseline 5.")]
    [Min(0)] public int chainLightningHitCountBonus;
    [Tooltip("Added to PlayerRunStats.TensionSpinChance (0-1) - rolled once per matched group: the match's " +
             "row/column spins like a slot reel and re-lands with fresh symbols.")]
    [Range(0f, 1f)] public float tensionSpinChanceBonus;
    [Tooltip("Added to PlayerRunStats.MagnetPulseChance (0-1) - rolled once per matched group: stray tiles are " +
             "pulled into the biggest same-color blob on the board.")]
    [Range(0f, 1f)] public float magnetPulseChanceBonus;
    [Tooltip("Extra Magnet Pulse pulls ON TOP OF the baseline 1.")]
    [Min(0)] public int magnetPulseHitCountBonus;
    [Tooltip("Added to PlayerRunStats.MeteorShowerChance (0-1) - rolled once per matched group: a meteor " +
             "strikes a 2x2 square elsewhere on the board.")]
    [Range(0f, 1f)] public float meteorShowerChanceBonus;
    [Tooltip("Extra meteors per proc ON TOP OF the baseline 1.")]
    [Min(0)] public int meteorShowerCountBonus;
    [Tooltip("Added to PlayerRunStats.VacuumChance (0-1) - rolled once per matched group: a UFO vacuum " +
             "sucks up VacuumCount loose tiles.")]
    [Range(0f, 1f)] public float vacuumChanceBonus;
    [Tooltip("Extra tiles per Vacuum proc ON TOP OF the baseline 3.")]
    [Min(0)] public int vacuumCountBonus;
    [Tooltip("Added to PlayerRunStats.LockChanceReduction (lowers the chance refilled tiles spawn frozen).")]
    public float lockChanceReduction;
    [Tooltip("Added to PlayerRunStats.ScoreMultiplier (0.1 = +10% score for the rest of the run).")]
    public float scoreMultiplierBonus;
    [Tooltip("Added to PlayerRunStats.BonusGraceMoves.")]
    public int bonusGraceMoves;
    [Tooltip("Raises PlayerHealth's max HP for the rest of the run (also heals by the same amount).")]
    public int bonusMaxHealth;
    [Tooltip("Immediate heal on purchase, independent of bonusMaxHealth.")]
    public int healAmount;
    [Tooltip("Added to PlayerRunStats.KebabTapDamageBonus (damage per tap in Kebab Karnage).")]
    public int bonusKebabTapDamage;
    [Tooltip("Added to PlayerRunStats.GraceMoveChance (0-1) - rolled after every move: the next move " +
             "becomes a Grace Move (no damage, doesn't count toward a MoveCount goal).")]
    [Range(0f, 1f)] public float graceMoveChanceBonus;

    [Header("Storm family (see StormSystem)")]
    [Tooltip("Static Charge: tiles charged next to where each Chain Lightning proc strikes. A charged " +
             "tile calls lightning when it's cleared in any way.")]
    public int staticChargePerProcBonus;
    [Tooltip("Static Charge: random tiles charged at the start of every stage.")]
    public int staticChargeAtStageStartBonus;
    [Tooltip("Overload: chance (0-1) per lightning hit to fork into a new short chain.")]
    [Range(0f, 1f)] public float overloadForkChanceBonus;
    [Tooltip("Overload: hits in each fork.")]
    public int overloadForkHitsBonus;
    [Tooltip("Overload: fork depth (1 = forks don't fork again, 2 = they can once more).")]
    public int overloadForkDepthBonus;
    [Tooltip("Lightning Rod: 1 = bolts strike frozen tiles first.")]
    public int lightningTargetsFrozenBonus;
    [Tooltip("Lightning Rod: extra ice layers a bolt chips off (the tile itself always survives).")]
    public int lightningExtraIceDamageBonus;
    [Tooltip("Lightning Rod: 1 = a tile a bolt breaks out of the ice becomes charged.")]
    public int lightningThawChargesBonus;
    [Tooltip("Capacitor: lightning hits needed to supercharge a tile. Lv1 sets it (e.g. 20), later " +
             "levels lower it with negative values (e.g. -5). A supercharged tile blasts its row and " +
             "column when cleared.")]
    public int capacitorThresholdBonus;

    [Header("Pyro family (see BurningSystem / PlayerHealth)")]
    [Tooltip("Wildfire: chance (0-1) that a tile burning out sets fire to a tile next to it.")]
    [Range(0f, 1f)] public float wildfireChanceBonus;
    [Tooltip("Wildfire: how many neighbours one burn-out can set alight (each rolls the chance).")]
    public int wildfireSpreadBonus;
    [Tooltip("Thaw: 1 = burning tiles melt a layer of ice off the 4 tiles beside them each move; 2 = all 8.")]
    public int thawRangeBonus;
    [Tooltip("Thaw: 1 = a tile melted fully free catches fire.")]
    public int thawIgnitesBonus;
    [Tooltip("Kindling: coins per tile that burns out.")]
    public int kindlingCoinsBonus;
    [Tooltip("Kindling: extra score per tile that burns out.")]
    public int kindlingScoreBonus;
    [Tooltip("Phoenix: revives per run - a hit that would kill you leaves you alive instead.")]
    public int phoenixChargesBonus;
    [Tooltip("Phoenix: HP you come back with (at least 1). Adds up across levels.")]
    public int phoenixReviveHealthBonus;
    [Tooltip("Phoenix: tiles set on fire when you rise.")]
    public int phoenixFireTilesBonus;

    [Header("Vitality family (see PlayerHealth / Board / SymbolSpawner)")]
    [Tooltip("Thick Skin: swaps that make no match that cost no HP, per stage.")]
    public int thickSkinBlocksBonus;
    [Tooltip("Second Wind: lethal hits survived per stage.")]
    public int secondWindChargesBonus;
    [Tooltip("Second Wind: HP you are left with (at least 1).")]
    public int secondWindHealthBonus;
    [Tooltip("Overheal: coins per HP healed past full health.")]
    public int overhealCoinsBonus;
    [Tooltip("Overheal: score per HP healed past full health.")]
    public int overhealScoreBonus;
    [Tooltip("Favorite Color: chance (0-1) a new tile is the colour of your best Heart.")]
    [Range(0f, 1f)] public float favoriteColorChanceBonus;

    [Header("Fortune family (see CellModifierSystem / MatchResolver / CurrencyManager)")]
    [Tooltip("Hot Spots: chance (0-1) per matched group to frame its cells with a x2 multiplier.")]
    [Range(0f, 1f)] public float hotSpotChanceBonus;
    [Tooltip("Hot Spots: > 0 = frames double when raised (x2, x4, x8, x16) instead of +1 up to x5.")]
    public int hotSpotDoublingBonus;
    [Tooltip("Jackpot: > 0 = a Tension Spin landing 3+ of one colour frames those cells.")]
    public int jackpotFramesBonus;
    [Tooltip("Jackpot: added to the x2 that Jackpot frames start at.")]
    public int jackpotStartBonus;
    [Tooltip("Loaded Reel: chance (0-1) each tile entering a Tension Spin copies the line's most common colour.")]
    [Range(0f, 1f)] public float loadedReelChanceBonus;
    [Tooltip("Lucky Streak: extra score share per proc in the same move (0.1 = +10% per proc).")]
    [Range(0f, 1f)] public float luckyStreakBonus;
    [Tooltip("High Roller: max interest coins per stage clear (1 coin per 10 held).")]
    public int highRollerCapBonus;

    [Header("Cosmic family (see MatchResolver)")]
    [Tooltip("Crater: > 0 = meteors smash 3x3 squares instead of 2x2.")]
    public int craterSizeBonus;
    [Tooltip("Crater: tiles around each impact set on fire.")]
    public int craterIgniteBonus;
    [Tooltip("Mothership: > 0 = the UFO goes for special tiles first and sets them off.")]
    public int mothershipTargetsSpecialsBonus;
    [Tooltip("Mothership: > 0 = each UFO trip leaves a Row or Column clear on the board.")]
    public int mothershipDropsSpecialBonus;
    [Tooltip("Fusion Core: > 0 = combining 4+ tiles makes a special (4: line clear, 5+: bomb).")]
    public int fusionCoreBonus;
    [Tooltip("Fusion Core: chance (0-1) that combining 3 tiles makes a line clear.")]
    [Range(0f, 1f)] public float fusionTripleChanceBonus;
    [Tooltip("Fusion Core: > 0 = combining 5+ tiles makes a Color clear instead of a bomb.")]
    public int fusionColorClearBonus;
    [Tooltip("Event Horizon: share (0-1) of the Madness meter each Cosmic proc fills.")]
    [Range(0f, 1f)] public float eventHorizonFillBonus;

    [Tooltip("Per-color bonuses. Each entry targets one SymbolType and stacks additively with every " +
             "other level/powerup that targets the same color.")]
    public PowerupColorEffect[] colorEffects;

    /// <summary>Applies every non-zero field to the given run stats / health components.</summary>
    public void Apply(PlayerRunStats stats, PlayerHealth health)
    {
        if (stats != null)
        {
            stats.AddRandomSpecialChanceBonus(randomSpecialChanceBonus);
            stats.AddIgniteChanceBonus(igniteOnMatchChanceBonus);
            stats.AddChainLightningChanceBonus(chainLightningChanceBonus);
            stats.AddChainLightningHitCountBonus(chainLightningHitCountBonus);
            stats.AddTensionSpinChanceBonus(tensionSpinChanceBonus);
            stats.AddMagnetPulseChanceBonus(magnetPulseChanceBonus);
            stats.AddMagnetPulseHitCountBonus(magnetPulseHitCountBonus);
            stats.AddMeteorShowerChanceBonus(meteorShowerChanceBonus);
            stats.AddMeteorShowerCountBonus(meteorShowerCountBonus);
            stats.AddVacuumChanceBonus(vacuumChanceBonus);
            stats.AddVacuumCountBonus(vacuumCountBonus);
            stats.AddCombineOnMatchChanceBonus(combineOnMatchChanceBonus);
            stats.AddLockChanceReduction(lockChanceReduction);
            stats.AddScoreMultiplier(scoreMultiplierBonus);
            stats.AddBonusGraceMoves(bonusGraceMoves);
            stats.AddKebabTapDamageBonus(bonusKebabTapDamage);
            stats.AddGraceMoveChanceBonus(graceMoveChanceBonus);
            stats.AddStaticChargePerProc(staticChargePerProcBonus);
            stats.AddStaticChargeAtStageStart(staticChargeAtStageStartBonus);
            stats.AddOverloadForkChance(overloadForkChanceBonus);
            stats.AddOverloadForkHits(overloadForkHitsBonus);
            stats.AddOverloadForkDepth(overloadForkDepthBonus);
            stats.AddLightningTargetsFrozen(lightningTargetsFrozenBonus);
            stats.AddLightningExtraIceDamage(lightningExtraIceDamageBonus);
            stats.AddLightningThawCharges(lightningThawChargesBonus);
            stats.AddCapacitorThreshold(capacitorThresholdBonus);
            stats.AddWildfireChance(wildfireChanceBonus);
            stats.AddWildfireSpread(wildfireSpreadBonus);
            stats.AddThawRange(thawRangeBonus);
            stats.AddThawIgnites(thawIgnitesBonus);
            stats.AddKindlingCoins(kindlingCoinsBonus);
            stats.AddKindlingScore(kindlingScoreBonus);
            stats.AddPhoenixCharges(phoenixChargesBonus);
            stats.AddPhoenixReviveHealth(phoenixReviveHealthBonus);
            stats.AddPhoenixFireTiles(phoenixFireTilesBonus);
            stats.AddThickSkinBlocks(thickSkinBlocksBonus);
            stats.AddSecondWindCharges(secondWindChargesBonus);
            stats.AddSecondWindHealth(secondWindHealthBonus);
            stats.AddOverhealCoins(overhealCoinsBonus);
            stats.AddOverhealScore(overhealScoreBonus);
            stats.AddFavoriteColorChance(favoriteColorChanceBonus);
            stats.AddHotSpotChance(hotSpotChanceBonus);
            stats.AddHotSpotDoubling(hotSpotDoublingBonus);
            stats.AddJackpotFrames(jackpotFramesBonus);
            stats.AddJackpotStart(jackpotStartBonus);
            stats.AddLoadedReelChance(loadedReelChanceBonus);
            stats.AddLuckyStreak(luckyStreakBonus);
            stats.AddHighRollerCap(highRollerCapBonus);
            stats.AddCraterSize(craterSizeBonus);
            stats.AddCraterIgnite(craterIgniteBonus);
            stats.AddMothershipTargetsSpecials(mothershipTargetsSpecialsBonus);
            stats.AddMothershipDropsSpecial(mothershipDropsSpecialBonus);
            stats.AddFusionCore(fusionCoreBonus);
            stats.AddFusionTripleChance(fusionTripleChanceBonus);
            stats.AddFusionColorClear(fusionColorClearBonus);
            stats.AddEventHorizonFill(eventHorizonFillBonus);

            if (colorEffects != null)
                foreach (var ce in colorEffects)
                    if (ce != null)
                        stats.AddColorEffect(ce.color, ce.scoreMultiplierBonus, ce.flatScoreBonusPerCell, ce.healChanceBonus, ce.healAmountOnMatch);
        }

        if (health != null)
        {
            if (bonusMaxHealth != 0) health.IncreaseMaxHealth(bonusMaxHealth);
            if (healAmount != 0) health.Heal(healAmount);
        }
    }
}

/// <summary>A per-color bonus inside a powerup level.</summary>
[System.Serializable]
public class PowerupColorEffect
{
    public SymbolType color;
    [Tooltip("Added to this color's own score multiplier (0.5 = +50% score for matches of this color only).")]
    public float scoreMultiplierBonus;
    [Tooltip("Flat bonus points per cell of this color cleared, on top of the multiplier above.")]
    public int flatScoreBonusPerCell;
    [Tooltip("Added to this color's chance (0-1) to heal on match - rolled once per matched group. " +
             "Baseline 0. Put heal chance AND heal amount on the same level so a single purchase " +
             "always does something.")]
    [Range(0f, 1f)] public float healChanceBonus;
    [Tooltip("HP restored when the heal chance rolls a hit.")]
    public int healAmountOnMatch;
}
