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
