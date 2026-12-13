using System;

[Serializable]
public class BoardSaveData
{
    public int width;
    public int height;
    public int score;
    public int moveCount;
    public int currentHealth;
    public int maxHealth;
    public int currentStageIndex;
    public int runSeed;
    public int[] collectGoalProgress;
    public PlayerRunStatsSaveData runStats;
    public CellSaveData[] cells; // flattened, index = x * height + y
    public bool graceActive;
    public int graceMovesRemaining;
    public float graceRandomSpecialChance;
    public bool isAwaitingPowerupSelection;
    public int vacuumCountBonus;
    public float vacuumChanceBonus;
}

[Serializable]
public class CellSaveData
{
    public bool hasSymbol;
    public SymbolType type;
    public SpecialType special;

    // Lock/freeze state - lockLayers is 0 for an unlocked tile.
    public int lockLayers;
    public LockBehavior lockBehavior;
    public int movesPerLayer;
    public int movesUntilNextAutoUnlock;
    public LockGravity lockGravity; // older saves load as BoardDefault (enum value 0)
}

/// <summary>Persists PlayerRunStats' accumulated powerup modifiers - see PlayerRunStats.BuildSaveData/RestoreFromSave.</summary>
[Serializable]
public class PlayerRunStatsSaveData
{
    public float randomSpecialChanceBonus;
    public float lockChanceReduction;
    public float scoreMultiplier;
    public int bonusGraceMoves;
    public int kebabTapDamageBonus;
    /// <summary>The Grace Move Chance system's stat (see GraceMoveController) - unrelated to
    /// bonusGraceMoves above, which belongs to the older, separate stage-clear grace period.</summary>
    public float graceMoveChanceBonus;
    public ColorBonusSaveData[] colorBonuses;
    public float igniteOnMatchChanceBonus;
    public float combineOnMatchChanceBonus;
    public float chainLightningChanceBonus;
    public int chainLightningHitCountBonus;
    public float tensionSpinChanceBonus;
    public float magnetPulseChanceBonus;
    public int magnetPulseHitCountBonus;
    public float meteorShowerChanceBonus;
    public int meteorShowerCountBonus;
    public float vacuumChanceBonus;
    public int vacuumCountBonus;
    // Storm family (see PlayerRunStats / StormSystem)
    public int staticChargePerProcBonus;
    public int staticChargeAtStageStartBonus;
    public float overloadForkChanceBonus;
    public int overloadForkHitsBonus;
    public int overloadForkDepthBonus;
    public int lightningTargetsFrozenBonus;
    public int lightningExtraIceDamageBonus;
    public int lightningThawChargesBonus;
    public int capacitorThresholdBonus;
    // Pyro family (see PlayerRunStats / BurningSystem / PlayerHealth)
    public float wildfireChanceBonus;
    public int wildfireSpreadBonus;
    public int thawRangeBonus;
    public int thawIgnitesBonus;
    public int kindlingCoinsBonus;
    public int kindlingScoreBonus;
    public int phoenixChargesBonus;
    public int phoenixReviveHealthBonus;
    public int phoenixFireTilesBonus;
    public int phoenixUsed;
    // Vitality family (see PlayerRunStats / PlayerHealth)
    public int thickSkinBlocksBonus;
    public int secondWindChargesBonus;
    public int secondWindHealthBonus;
    public int overhealCoinsBonus;
    public int overhealScoreBonus;
    public float favoriteColorChanceBonus;
    // Fortune family (see PlayerRunStats / CellModifierSystem)
    public float hotSpotChanceBonus;
    public int hotSpotDoublingBonus;
    public int jackpotFramesBonus;
    public int jackpotStartBonus;
    public float loadedReelChanceBonus;
    public float luckyStreakBonus;
    public int highRollerCapBonus;
    // Cosmic family (see PlayerRunStats / MatchResolver)
    public int craterSizeBonus;
    public int craterIgniteBonus;
    public int mothershipTargetsSpecialsBonus;
    public int mothershipDropsSpecialBonus;
    public int fusionCoreBonus;
    public float fusionTripleChanceBonus;
    public int fusionColorClearBonus;
    public float eventHorizonFillBonus;
    /// <summary>Owned level per leveled powerup (see PowerupDefinition.levels / PlayerRunStats.GetPowerupLevel).</summary>
    public PowerupLevelSaveData[] powerupLevels;
}

[Serializable]
public class PowerupLevelSaveData
{
    /// <summary>PowerupDefinition asset name.</summary>
    public string id;
    public int level;
}

[Serializable]
public class ColorBonusSaveData
{
    public SymbolType color;
    public float scoreMultiplierBonus;
    public int flatScoreBonusPerCell;
    public float healChancePerMatch;
    public int healAmountOnMatch;
}
