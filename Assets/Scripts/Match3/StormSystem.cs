using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime side of the Storm family powerups (everything that isn't Chain Lightning's own roll):
///
///  - STATIC CHARGE: tiles can be charged (Symbol.ChargeLevel 1). The one rule: a charged tile that
///    gets cleared - matched, struck by a bolt, caught in a special's blast, anything - calls a
///    Chain Lightning proc from where it stood (see MatchResolver's discharge loop). Charges come
///    from the start of each stage (StaticChargeAtStageStart), from every lightning proc
///    (StaticChargePerProc, placed next to where it struck) and from Lightning Rod thawing ice.
///  - OVERLOAD: each lightning hit can fork into a short extra chain (RollFork / ForkHits).
///  - LIGHTNING ROD: bolts prefer frozen tiles, chip extra ice, and can charge what they thaw.
///  - CAPACITOR: every CapacitorThreshold lightning hits, one tile becomes SUPERCHARGED
///    (ChargeLevel 2). Clearing it blasts its whole row and column, then calls lightning too.
///
/// Plain class owned by MatchResolver (same shape as BurningSystem / LockingSystem). Charge state
/// lives on the Symbol itself so it falls with gravity; SymbolSpawner.Despawn clears it.
/// Charges and Capacitor progress are not saved - a resumed board starts uncharged.
/// </summary>
public class StormSystem
{
    private readonly GridModel grid;
    private readonly PlayerRunStats stats;

    private int capacitorProgress;
    private readonly List<(Vector2Int pos, Symbol symbol)> pendingThaw = new List<(Vector2Int, Symbol)>();

    public StormSystem(GridModel grid, PlayerRunStats stats)
    {
        this.grid = grid;
        this.stats = stats;
    }

    // ---------------------------------------------------------------- stat shortcuts

    public int ChargesPerProc => stats != null ? stats.StaticChargePerProc : 0;
    public int ForkHits => stats != null ? stats.OverloadForkHits : 0;
    public int CapacitorThreshold => stats != null ? stats.CapacitorThreshold : 0;
    /// <summary>Lightning hits stored toward the next supercharge (0 if no Capacitor).</summary>
    public int CapacitorProgress => CapacitorThreshold > 0 ? capacitorProgress : 0;

    /// <summary>Overload: should a hit at this fork depth (0 = the main chain) split off a new chain?</summary>
    public bool RollFork(int depth)
    {
        if (stats == null || ForkHits <= 0) return false;
        if (depth >= stats.OverloadForkDepth) return false;
        float chance = stats.OverloadForkChance;
        return chance > 0f && Random.value < chance;
    }

    // ---------------------------------------------------------------- lightning hooks

    /// <summary>Picks which candidate the next bolt hops to. With Lightning Rod, frozen tiles go first.</summary>
    public int PickTargetIndex(List<Vector2Int> candidates)
    {
        if (stats != null && stats.LightningTargetsFrozen)
        {
            int lockedCount = 0, pick = -1;
            for (int i = 0; i < candidates.Count; i++)
            {
                var occ = grid[candidates[i].x, candidates[i].y]?.Occupant;
                if (occ == null || !occ.IsLocked) continue;
                lockedCount++;
                if (Random.Range(0, lockedCount) == 0) pick = i; // reservoir pick among frozen tiles
            }
            if (pick >= 0) return pick;
        }
        return Random.Range(0, candidates.Count);
    }

    /// <summary>Called for every tile a bolt strikes, right after it's added to this step's clear
    /// set: Lightning Rod's extra ice damage + thaw bookkeeping, and Capacitor progress.</summary>
    public void OnLightningHit(Vector2Int target, HashSet<Vector2Int> claimed)
    {
        var occ = grid[target.x, target.y]?.Occupant;
        if (occ != null && occ.IsLocked && stats != null)
        {
            // Extra layers come off now; the normal clear pass takes the last hit, so a struck
            // tile is always left standing and free rather than vanishing with its ice.
            int extra = Mathf.Min(stats.LightningExtraIceDamage, occ.LockLayers - 1);
            for (int i = 0; i < extra; i++)
            {
                occ.RemoveLockLayer();
                EventBus.Publish(new LockLayerRemovedEvent(target, occ.LockLayers, triggeredByMatch: true, fullyUnlocked: false));
            }
            if (stats.LightningThawCharges) pendingThaw.Add((target, occ));
        }

        int threshold = CapacitorThreshold;
        if (threshold > 0 && ++capacitorProgress >= threshold)
        {
            capacitorProgress = 0;
            Supercharge(claimed);
        }
    }

    /// <summary>After the clear pass: tiles Lightning Rod broke out of the ice become charged.</summary>
    public void ResolveThawCharges()
    {
        foreach (var (pos, symbol) in pendingThaw)
        {
            if (symbol == null || grid[pos.x, pos.y]?.Occupant != symbol || symbol.IsLocked) continue;
            if (symbol.ChargeLevel < 1) Charge(symbol, 1);
        }
        pendingThaw.Clear();
    }

    // ---------------------------------------------------------------- charges

    /// <summary>
    /// Collects every charged, unlocked tile inside `positions` (the cells about to clear this
    /// cascade step) and spends its charge. MatchResolver calls a lightning proc from each one
    /// (and a Capacitor blast first for level-2 supercharges).
    /// </summary>
    public List<(Vector2Int pos, int level)> TakeChargedIn(HashSet<Vector2Int> positions)
    {
        var result = new List<(Vector2Int, int)>();
        foreach (var pos in positions)
        {
            var occ = grid[pos.x, pos.y]?.Occupant;
            if (occ == null || occ.ChargeLevel <= 0 || occ.IsLocked) continue;
            result.Add((pos, occ.ChargeLevel));
            occ.SetCharge(0);
        }
        return result;
    }

    /// <summary>Static Charge's "each proc charges N tiles": picks tiles next to where the bolts
    /// landed first (so it reads as sparks jumping off the strike), then anywhere.</summary>
    public void ChargeNear(List<Vector2Int> hits, int count, HashSet<Vector2Int> exclude)
    {
        if (count <= 0) return;
        var near = new List<Vector2Int>();
        var seen = new HashSet<Vector2Int>();
        foreach (var h in hits)
            for (int dx = -1; dx <= 1; dx++)
                for (int dy = -1; dy <= 1; dy++)
                {
                    var p = new Vector2Int(h.x + dx, h.y + dy);
                    if (seen.Add(p) && IsChargeable(p, exclude, 1)) near.Add(p);
                }

        for (int i = 0; i < count; i++)
        {
            Vector2Int? pick = null;
            if (near.Count > 0)
            {
                int idx = Random.Range(0, near.Count);
                pick = near[idx];
                near.RemoveAt(idx);
            }
            else pick = RandomChargeable(exclude, 1);
            if (pick == null) return;
            Charge(grid[pick.Value.x, pick.Value.y].Occupant, 1);
        }
    }

    /// <summary>Charges `count` random tiles anywhere (start of a stage).</summary>
    public void ChargeRandomTiles(int count)
    {
        for (int i = 0; i < count; i++)
        {
            var pick = RandomChargeable(null, 1);
            if (pick == null) return;
            Charge(grid[pick.Value.x, pick.Value.y].Occupant, 1);
        }
    }

    /// <summary>Capacitor full: upgrade a charged tile to supercharged if there is one, else a random tile.</summary>
    private void Supercharge(HashSet<Vector2Int> exclude)
    {
        var charged = new List<Vector2Int>();
        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var p = new Vector2Int(x, y);
                var occ = grid[x, y]?.Occupant;
                if (occ != null && occ.ChargeLevel == 1 && !occ.IsLocked && (exclude == null || !exclude.Contains(p)))
                    charged.Add(p);
            }

        Vector2Int? pick = charged.Count > 0 ? charged[Random.Range(0, charged.Count)] : RandomChargeable(exclude, 2);
        if (pick == null) return;
        Charge(grid[pick.Value.x, pick.Value.y].Occupant, 2);
        Debug.Log($"[StormSystem] Capacitor full - supercharged tile at {pick.Value}.");
    }

    private void Charge(Symbol symbol, int level)
    {
        if (symbol == null) return;
        symbol.SetCharge(Mathf.Max(symbol.ChargeLevel, level));
    }

    private bool IsChargeable(Vector2Int p, HashSet<Vector2Int> exclude, int level)
    {
        if (!grid.InBounds(p)) return false;
        if (exclude != null && exclude.Contains(p)) return false;
        var occ = grid[p.x, p.y]?.Occupant;
        return occ != null && !occ.IsLocked && occ.ChargeLevel < level;
    }

    private Vector2Int? RandomChargeable(HashSet<Vector2Int> exclude, int level)
    {
        var all = new List<Vector2Int>();
        for (int x = 0; x < grid.Width; x++)
            for (int y = 0; y < grid.Height; y++)
            {
                var p = new Vector2Int(x, y);
                if (IsChargeable(p, exclude, level)) all.Add(p);
            }
        return all.Count > 0 ? all[Random.Range(0, all.Count)] : (Vector2Int?)null;
    }
}
