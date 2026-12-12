using UnityEngine;

/// <summary>
/// Designer-facing asset: one powerup a player can pick between stages. Create via
/// Assets > Create > Match3 > Roguelike > Powerup. Leave any effect field at 0 to skip it -
/// a powerup can combine several small bonuses or just do one thing well.
/// </summary>
[CreateAssetMenu(fileName = "Powerup", menuName = "Match3/Roguelike/Powerup")]
public class PowerupDefinition : ScriptableObject
{
    [Header("Presentation")]
    public string title;
    [TextArea] public string description;
    public Sprite icon;
    [Tooltip("Weight in the random offer pool - higher shows up more often. Doesn't affect strength.")]
    [Min(0f)] public float weight = 1f;
    [Tooltip("Shop price in coins at stage 0. ShopManager scales this up with depth.")]
    [Min(0)] public int baseCost = 20;

    [Header("Effect - leave any at 0/default to skip it")]
    [Tooltip("Added to PlayerRunStats.RandomSpecialChanceBonus (boosts the gravity-bonus and grace-period special chance).")]
    public float randomSpecialChanceBonus;
    [Tooltip("Added to PlayerRunStats.IgniteOnMatchChance (0-1 fraction) - the chance, rolled once " +
             "per matched group, that 1 random unburning/unlocked tile adjacent to the match " +
             "ignites and starts burning down. Baseline 0, so this is what gives the player any " +
             "chance at all. See BurningSystem.")]
    [Range(0f, 1f)] public float igniteOnMatchChanceBonus;
    [Tooltip("Added to PlayerRunStats.CombineOnMatchChance (0-1 fraction) - the chance, rolled " +
             "once per matched group, that its cells combine into ONE surviving symbol of the " +
             "matched color instead of all clearing independently. Baseline 0. See " +
             "MatchResolver.Resolve.")]
    [Range(0f, 1f)] public float combineOnMatchChanceBonus;
    [Tooltip("Added to PlayerRunStats.ChainLightningChance (0-1 fraction) - the chance, rolled " +
             "once per matched group, that a bolt of chain lightning arcs out and additionally " +
             "clears ChainLightningHitCount random tiles elsewhere on the board (locked tiles take " +
             "a normal lock hit, same as being caught in a real match). Baseline 0, so this is " +
             "what gives the player any chance at all. See MatchResolver.TryTriggerChainLightning.")]
    [Range(0f, 1f)] public float chainLightningChanceBonus;
    [Tooltip("Added to PlayerRunStats.ChainLightningHitCount ON TOP OF its baseline of 5 - a " +
             "Chain Lightning proc always hits 5 random tiles even with no powerups picked, so " +
             "this only matters once chainLightningChanceBonus is > 0 (from this or another " +
             "powerup) and you want it to hit MORE than the default 5.")]
    [Min(0)] public int chainLightningHitCountBonus;
    [Tooltip("Added to PlayerRunStats.TensionSpinChance (0-1 fraction) - the chance, rolled once " +
             "per matched group, that the entire row/column the triggering match ran along spins " +
             "like a slot reel and re-lands with fresh random symbols (see " +
             "MatchResolver.TriggerTensionSpin). Baseline 0, so this is what gives the player any " +
             "chance at all.")]
    [Range(0f, 1f)] public float tensionSpinChanceBonus;
    [Tooltip("Added to PlayerRunStats.MagnetPulseChance (0-1 fraction) - the chance, rolled once " +
             "per matched group, that Magnet Pulse procs: finds the biggest same-color blob " +
             "anywhere on the board and pulls stray tiles of that color in from elsewhere to grow " +
             "it (see MatchResolver.TriggerMagnetPulse). Baseline 0, so this is what gives the " +
             "player any chance at all.")]
    [Range(0f, 1f)] public float magnetPulseChanceBonus;
    [Tooltip("Added to PlayerRunStats.MagnetPulseHitCount ON TOP OF its baseline of 1 - a Magnet " +
             "Pulse proc always pulls in 1 stray tile even with no powerups picked, so this only " +
             "matters once magnetPulseChanceBonus is > 0 and you want more than 1 pulled per proc.")]
    [Min(0)] public int magnetPulseHitCountBonus;
    [Tooltip("Added to PlayerRunStats.MeteorShowerChance (0-1 fraction) - the chance, rolled once " +
             "per matched group, that a meteor falls and strikes a 2x2 square of tiles elsewhere " +
             "on the board, collecting them normally (see MatchResolver.TriggerMeteorShower). " +
             "Baseline 0, so this is what gives the player any chance at all.")]
    [Range(0f, 1f)] public float meteorShowerChanceBonus;
    [Tooltip("Added to PlayerRunStats.MeteorShowerCount ON TOP OF its baseline of 1 - a proc " +
             "always drops 1 meteor even with no powerups picked, so this only matters once " +
             "meteorShowerChanceBonus is > 0 and you want more than 1 meteor per proc.")]
    [Min(0)] public int meteorShowerCountBonus;
    [Tooltip("Added to PlayerRunStats.VacuumChance (0-1 fraction) - the chance, rolled once per " +
             "matched group, that a tiny vacuum drives across the board and sucks up loose tiles, " +
             "collecting them like matched tiles (see MatchResolver.TriggerVacuum). Baseline 0, " +
             "so this is what gives the player any chance at all.")]
    [Range(0f, 1f)] public float vacuumChanceBonus;
    [Tooltip("Added to PlayerRunStats.VacuumCount ON TOP OF its baseline of 3 - a proc always " +
             "sucks up 3 tiles even with no powerups picked, so this only matters once " +
             "vacuumChanceBonus is > 0 and you want more than 3 tiles per proc.")]
    [Min(0)] public int vacuumCountBonus;
    [Tooltip("Added to PlayerRunStats.LockChanceReduction (reduces lock/freeze spawn chance).")]
    public float lockChanceReduction;
    [Tooltip("Added to PlayerRunStats.ScoreMultiplier (e.g. 0.1 = +10% score for the rest of the run).")]
    public float scoreMultiplierBonus;
    [Tooltip("Added to PlayerRunStats.BonusGraceMoves.")]
    public int bonusGraceMoves;
    [Tooltip("Raises PlayerHealth's max HP for the rest of the run.")]
    public int bonusMaxHealth;
    [Tooltip("Immediate heal on pick, independent of bonusMaxHealth.")]
    public int healAmount;
    [Tooltip("Added to PlayerRunStats.KebabTapDamageBonus - increases damage dealt per tap during Kebab Karnage (and future tap-based feature modes that read the same stat) for the rest of the run.")]
    public int bonusKebabTapDamage;
    [Tooltip("Added to PlayerRunStats.GraceMoveChance (0-1 fraction, e.g. 0.1 = +10%) - the chance, " +
             "rolled after every move, that the following move becomes a Grace Move (no damage, " +
             "doesn't count toward a MoveCount stage goal). See GraceMoveController.")]
    [Range(0f, 1f)] public float graceMoveChanceBonus;

    [Header("Per-Color Effect - leave empty to skip. Add one entry per color you want to buff.")]
    [Tooltip("Each entry targets one SymbolType. All three fields on an entry stack additively " +
             "with any other powerup that targets the same color (including copies of this one).")]
    public ColorEffect[] colorEffects;

    [System.Serializable]
    public class ColorEffect
    {
        public SymbolType color;
        [Tooltip("Added to this color's own score multiplier bonus (e.g. 0.5 = +50% score for " +
                 "matches of this color only). Applied per cleared cell, on top of the flat " +
                 "10-per-chain-step base score, before the global Score Multiplier Bonus above.")]
        public float scoreMultiplierBonus;
        [Tooltip("Flat bonus points added per cell of this color cleared, in addition to the multiplier above.")]
        public int flatScoreBonusPerCell;
        [Tooltip("Added to this color's chance (0-1) to heal on match - baseline is 0, so this " +
                 "powerup is what gives you any chance at all, and stacks with copies/other " +
                 "powerups targeting the same color. Rolled once per matched group, not per cell.")]
        [Range(0f, 1f)] public float healChanceBonus;
        [Tooltip("HP restored if the chance above rolls a hit. Only matters if healChanceBonus is > 0 for this color (from this or another powerup).")]
        public int healAmountOnMatch;
    }

    /// <summary>Applies every non-zero effect field to the given run stats / health components.</summary>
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

            if (colorEffects != null)
                foreach (var ce in colorEffects)
                    stats.AddColorEffect(ce.color, ce.scoreMultiplierBonus, ce.flatScoreBonusPerCell, ce.healChanceBonus, ce.healAmountOnMatch);
        }

        if (health != null)
        {
            if (bonusMaxHealth != 0) health.IncreaseMaxHealth(bonusMaxHealth);
            if (healAmount != 0) health.Heal(healAmount);
        }
    }

#if UNITY_EDITOR
    /// <summary>
    /// Catches the "entered 9 meaning 9%" mistake at edit time - scoreMultiplierBonus (and its
    /// per-color equivalent) are raw fractions (0.1 = +10%), not whole percentages. Anything with
    /// magnitude > 1 would more than double the multiplier from a single powerup, which is almost
    /// always a typo rather than an intentional design choice.
    /// </summary>
    private void OnValidate()
    {
        if (Mathf.Abs(scoreMultiplierBonus) > 1f)
            Debug.LogWarning($"[PowerupDefinition] '{name}': scoreMultiplierBonus is {scoreMultiplierBonus}. " +
                              $"This field is a fraction, not a percentage - 0.1 means +10%, so {scoreMultiplierBonus} " +
                              $"means {(scoreMultiplierBonus >= 0 ? "+" : "")}{scoreMultiplierBonus * 100f:0}%. " +
                              $"Did you mean {scoreMultiplierBonus / 100f}?", this);

        if (colorEffects == null) return;
        foreach (var ce in colorEffects)
        {
            if (ce != null && Mathf.Abs(ce.scoreMultiplierBonus) > 1f)
                Debug.LogWarning($"[PowerupDefinition] '{name}': colorEffects entry for {ce.color} has " +
                                  $"scoreMultiplierBonus {ce.scoreMultiplierBonus} - likely meant {ce.scoreMultiplierBonus / 100f} " +
                                  "(this field is a fraction, e.g. 0.1 = +10%, not a whole percentage).", this);
        }
    }
#endif
}
