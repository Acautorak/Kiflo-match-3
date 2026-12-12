using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>
/// Owns locked/frozen-tile rules: initial level-authored placements, per-move temporary-lock
/// melting, refill-time/freeze-existing spawn rolls and their weighted option pool, and the
/// public LockCell/UnlockCell/IsCellLocked API. Extracted from Board's two "Locking / Freezing"
/// header regions.
///
/// Config is exposed as settable properties rather than constructor-only values because
/// Board.ApplyStageRules mutates several of these per stage (and PlayerRunStats nudges
/// LockSpawnChance at the same time) - Board still owns the [SerializeField] Inspector fields
/// for authoring and copies them in once at construction; ApplyStageRules now writes here
/// instead of to Board's own fields.
///
/// Refill spawning is gated by FrozenTileSpawnMode plus LockSpawnChance only. (The stage-level
/// spawnLocksOnRefill flag is consumed by ProceduralStageGenerator, which zeroes the chance when
/// it's off - it was never read here, so the dead copy on this class has been removed.)
/// </summary>
public class LockingSystem
{
    private readonly GridModel grid;

    public bool DestroySymbolWhenUnlocked { get; set; } = true;
    private bool lockedTilesFallWithGravity;
    public bool LockedTilesFallWithGravity
    {
        get => lockedTilesFallWithGravity;
        set { lockedTilesFallWithGravity = value; CurrentBoardDefaultLocksFall = value; }
    }

    /// <summary>Mirror of the active board's LockedTilesFallWithGravity, so a Symbol can resolve
    /// LockGravity.BoardDefault for its frame visual without a Board reference.</summary>
    public static bool CurrentBoardDefaultLocksFall { get; private set; }
    public bool AllowSwappingLockedTiles { get; set; } = false;
    public int ScorePerLockHit { get; set; } = 5;
    public InitialLockPlacement[] InitialLockPlacements { get; set; }

    public float LockSpawnChance { get; set; } = 0.05f;
    public LockSpawnOption[] LockSpawnOptions { get; set; }

    public FrozenTileSpawnMode FrozenTileSpawnMode { get; set; } = FrozenTileSpawnMode.None;
    public int FrozenTileBottomRowCount { get; set; } = 0;
    public float FrozenTileOutsideBottomRowsChanceMultiplier { get; set; } = 0.25f;

    public LockingSystem(GridModel grid)
    {
        this.grid = grid;
    }

    /// <summary>True if this tile should hold its position during collapse (acting as a floor
    /// for whatever is above it) rather than falling. Unlocked tiles never block. A locked tile
    /// uses its own LockGravity, falling back to the board-wide LockedTilesFallWithGravity.</summary>
    public bool IsGravityBlocker(Symbol occ)
    {
        if (occ == null || !occ.IsLocked) return false;
        switch (occ.LockGravityMode)
        {
            case LockGravity.Falls: return false;
            case LockGravity.Blocker: return true;
            default: return !LockedTilesFallWithGravity;
        }
    }

    public void ApplyInitialLockPlacements(InitialLockPlacement[] overridePlacements = null)
    {
        var placements = (overridePlacements != null && overridePlacements.Length > 0)
            ? overridePlacements
            : InitialLockPlacements;

        if (placements == null || placements.Length == 0) return;

        int applied = 0;
        foreach (var placement in placements)
        {
            var p = placement.position;
            if (!grid.InBounds(p))
            {
                Debug.LogWarning($"[LockingSystem] Initial lock placement {p} is out of bounds ({grid.Width}x{grid.Height}) - skipped.");
                continue;
            }

            var occ = grid[p].Occupant;
            if (occ == null)
            {
                Debug.LogWarning($"[LockingSystem] Initial lock placement {p} has no symbol to lock - skipped.");
                continue;
            }

            occ.SetLock(placement.layers, placement.behavior, placement.movesPerLayer, placement.gravity);
            applied++;
        }
        Debug.Log($"[LockingSystem] Applied {applied}/{placements.Length} initial lock placement(s).");
    }

    /// <summary>Snapshot of every tile currently carrying a Temporary lock. Board takes this at
    /// the start of a move and passes it to MeltAllTemporaryLocks afterwards, so locks that only
    /// appeared during this move's cascade (refill spawns, freezes) don't lose a tick immediately.</summary>
    public HashSet<Symbol> CollectTemporaryLockedSymbols()
    {
        var set = new HashSet<Symbol>();
        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var occ = grid[x, y].Occupant;
                if (occ != null && occ.IsLocked && occ.LockBehaviorMode == LockBehavior.Temporary) set.Add(occ);
            }
        return set;
    }

    /// <summary>Ticks Temporary locks once (called after each accepted player move, AFTER the
    /// move's matches have resolved). When `onlyThese` is given, only those tiles tick. Melting
    /// never destroys a tile - ice that melts on its own just frees the tile underneath
    /// (DestroySymbolWhenUnlocked only applies to locks broken by a match/special hit). Returns
    /// true if any tile became fully unlocked, so the caller can re-run gravity (a freed blocker
    /// may now fall / let the gap under it refill) and rescan for matches.</summary>
    public bool MeltAllTemporaryLocks(HashSet<Symbol> onlyThese = null)
    {
        bool anyFullyUnlocked = false;

        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var occ = grid[x, y].Occupant;
                if (occ == null || occ.LockBehaviorMode != LockBehavior.Temporary) continue;
                if (onlyThese != null && !onlyThese.Contains(occ)) continue;

                bool melted = occ.TickTemporaryLock();
                if (!melted) continue;

                var pos = new Vector2Int(x, y);
                bool fullyUnlocked = !occ.IsLocked;
                EventBus.Publish(new LockLayerRemovedEvent(pos, occ.LockLayers, triggeredByMatch: false, fullyUnlocked));

                if (fullyUnlocked) anyFullyUnlocked = true;
            }

        return anyFullyUnlocked;
    }

    public bool ShouldSpawnFrozenTileOnRefill(int x, int y)
    {
        if (FrozenTileSpawnMode != FrozenTileSpawnMode.GenerateNewFrozenTiles &&
            FrozenTileSpawnMode != FrozenTileSpawnMode.Both)
            return false;

        return RollFrozenTileChance(y);
    }

    /// <summary>Chance check shared by both frozen-tile paths. Row 0 is the bottom of the board
    /// (gravity pulls tiles down to y = 0), so rows within the bottom FrozenTileBottomRowCount
    /// roll at the full LockSpawnChance; rows above roll at a reduced chance instead of being
    /// excluded outright, so "bottom N rows" reads as a priority region rather than a hard
    /// cutoff. Set FrozenTileBottomRowCount to 0 to disable the priority entirely.</summary>
    public bool RollFrozenTileChance(int y)
    {
        float chance = LockSpawnChance;
        if (FrozenTileBottomRowCount > 0 && y >= FrozenTileBottomRowCount)
            chance *= FrozenTileOutsideBottomRowsChanceMultiplier;

        return Random.value < chance;
    }

    /// <summary>FreezeExistingBottomRows / Both: gives already-placed unlocked tiles a chance to
    /// freeze in place after the board settles. Reuses the same bottom-row priority and weighted
    /// option pool as the refill path.</summary>
    public void TryFreezeExistingSymbols()
    {
        if (FrozenTileSpawnMode != FrozenTileSpawnMode.FreezeExistingBottomRows &&
            FrozenTileSpawnMode != FrozenTileSpawnMode.Both)
            return;

        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var occ = grid[x, y].Occupant;
                if (occ == null || occ.IsLocked) continue;
                if (!RollFrozenTileChance(y)) continue;

                var option = PickWeightedLockOption();
                if (option == null) continue;

                occ.SetLock(option.layers, option.behavior, option.movesPerLayer, option.gravity);
            }
    }

    public LockSpawnOption PickWeightedLockOption()
    {
        if (LockSpawnOptions == null || LockSpawnOptions.Length == 0) return null;

        float total = LockSpawnOptions.Sum(o => Mathf.Max(0f, o.weight));
        if (total <= 0f) return null;

        float roll = Random.Range(0f, total);
        float cumulative = 0f;
        foreach (var o in LockSpawnOptions)
        {
            cumulative += Mathf.Max(0f, o.weight);
            if (roll <= cumulative) return o;
        }
        return LockSpawnOptions[LockSpawnOptions.Length - 1];
    }

    public void LockCell(int x, int y, int layers, LockBehavior behavior, int movesPerLayer = 3)
    {
        if (!grid.InBounds(x, y))
        {
            Debug.LogWarning($"[LockingSystem] LockCell({x},{y}) out of range.");
            return;
        }
        var occ = grid[x, y].Occupant;
        if (occ == null)
        {
            Debug.LogWarning($"[LockingSystem] LockCell({x},{y}) - no symbol occupies that cell.");
            return;
        }
        occ.SetLock(layers, behavior, movesPerLayer);
    }

    public void UnlockCell(int x, int y)
    {
        if (!grid.InBounds(x, y)) return;
        var occ = grid[x, y].Occupant;
        if (occ == null || !occ.IsLocked) return;

        occ.SetLock(0, LockBehavior.None);
        EventBus.Publish(new LockLayerRemovedEvent(new Vector2Int(x, y), 0, triggeredByMatch: false, fullyUnlocked: true));
    }

    public bool IsCellLocked(int x, int y) =>
        grid.InBounds(x, y) && grid[x, y].Occupant != null && grid[x, y].Occupant.IsLocked;

    /// <summary>Picks a random unlocked tile and locks it with 2 layers - backs Board's
    /// Inspector test buttons. Returns the position locked, or null if no unlocked tile was
    /// available.</summary>
    public Vector2Int? LockRandomTileForTesting(LockBehavior behavior)
    {
        var candidates = new List<Vector2Int>();
        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var occ = grid[x, y].Occupant;
                if (occ != null && !occ.IsLocked) candidates.Add(new Vector2Int(x, y));
            }

        if (candidates.Count == 0) return null;

        var pos = candidates[Random.Range(0, candidates.Count)];
        LockCell(pos.x, pos.y, 2, behavior, movesPerLayer: 3);
        return pos;
    }
}
