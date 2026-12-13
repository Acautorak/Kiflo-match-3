using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Hot Spot multiplier frames (Fortune family). A frame belongs to a board CELL - tiles fall
/// through it - and multiplies the score of every tile cleared on that cell.
///  - HOT SPOTS: each matched group has HotSpotChance to frame its cells at x2.
///  - Clearing a framed cell again (match, bolt, blast, anything) RAISES it: +1 each time up to
///    x5, or doubling up to x16 with Hot Spots Lv3.
///  - JACKPOT: when Tension Spin lands 3+ tiles of one colour in its line, those cells get
///    frames (starting higher with Jackpot levels).
/// Frames last for the current stage; Board clears them in ResetForStage. Not saved - a resumed
/// board starts without frames. Plain class owned by MatchResolver (like StormSystem); the
/// visuals are CellModifierFrame objects parented to the board.
/// </summary>
public class CellModifierSystem
{
    private readonly GridModel grid;
    private readonly PlayerRunStats stats;
    private readonly System.Func<int, int, Vector3> gridToWorld;
    private readonly Dictionary<Vector2Int, CellModifierFrame> frames = new Dictionary<Vector2Int, CellModifierFrame>();
    private Transform root;

    public CellModifierSystem(GridModel grid, PlayerRunStats stats, System.Func<int, int, Vector3> gridToWorld)
    {
        this.grid = grid;
        this.stats = stats;
        this.gridToWorld = gridToWorld;
    }

    public int Count => frames.Count;

    /// <summary>Score multiplier for a tile cleared on this cell (1 = no frame).</summary>
    public int GetMultiplier(Vector2Int cell)
    {
        if (frames.TryGetValue(cell, out var f) && f != null)
        {
            f.Pay();
            return f.Multiplier;
        }
        return 1;
    }

    /// <summary>Rolls Hot Spots for one matched group (once per group, like the other procs).</summary>
    public bool RollHotSpot()
    {
        float chance = stats != null ? stats.HotSpotChance : 0f;
        return chance > 0f && Random.value < chance;
    }

    /// <summary>
    /// End of a cascade step's clear pass: every framed cell that was cleared this step is raised
    /// one tier, then any cell in `newFrames` that didn't already have a frame gets a fresh x2.
    /// (Raise first, so a brand-new frame doesn't also count the clear that created it.)
    /// </summary>
    public void ApplyStep(HashSet<Vector2Int> clearedCells, List<Vector2Int> newFrames)
    {
        if (frames.Count > 0)
            foreach (var cell in clearedCells)
                if (frames.TryGetValue(cell, out var f) && f != null)
                    Raise(f);

        if (newFrames == null) return;
        foreach (var cell in newFrames)
            if (!frames.ContainsKey(cell)) AddFrame(cell, 2);
    }

    /// <summary>Jackpot: after a Tension Spin lands, frame the cells of the most common colour in
    /// the spun line if there are 3+ of it (already-framed cells get raised instead).</summary>
    public void TryJackpot(bool isColumn, int index)
    {
        if (stats == null || !stats.JackpotFrames) return;
        int length = isColumn ? grid.Height : grid.Width;
        var byColor = new Dictionary<SymbolType, List<Vector2Int>>();
        for (int i = 0; i < length; i++)
        {
            var p = isColumn ? new Vector2Int(index, i) : new Vector2Int(i, index);
            var occ = grid[p.x, p.y]?.Occupant;
            if (occ == null || occ.IsMadness) continue;
            if (!byColor.TryGetValue(occ.Type, out var list)) byColor[occ.Type] = list = new List<Vector2Int>();
            list.Add(p);
        }

        List<Vector2Int> best = null;
        foreach (var kv in byColor)
            if (best == null || kv.Value.Count > best.Count) best = kv.Value;
        if (best == null || best.Count < 3) return;

        Debug.Log($"[CellModifierSystem] Jackpot! Tension Spin landed {best.Count} of one colour - framing them.");
        int start = Mathf.Min(stats.JackpotStartMultiplier, MaxMultiplier);
        foreach (var p in best)
        {
            if (frames.TryGetValue(p, out var f) && f != null) Raise(f);
            else AddFrame(p, start);
        }
    }

    /// <summary>Removes every frame (new stage).</summary>
    public void ClearAll()
    {
        foreach (var f in frames.Values)
            if (f != null) f.Remove();
        frames.Clear();
    }

    private int MaxMultiplier => stats != null && stats.HotSpotDoubling ? 16 : 5;

    private void Raise(CellModifierFrame f)
    {
        int max = MaxMultiplier;
        if (f.Multiplier >= max) { f.Pay(); return; }
        int next = stats != null && stats.HotSpotDoubling ? f.Multiplier * 2 : f.Multiplier + 1;
        f.SetMultiplier(Mathf.Min(next, max), upgrade: true);
    }

    private void AddFrame(Vector2Int cell, int multiplier)
    {
        if (!grid.InBounds(cell) || !grid.IsActive(cell)) return;

        if (root == null)
        {
            root = new GameObject("HotSpotFrames").transform;
            if (Board.Instance != null) root.SetParent(Board.Instance.transform, false);
        }

        // Sort with the symbols - take the layer from whatever tile is there (or any tile).
        int layer = 0;
        var occ = grid[cell.x, cell.y]?.Occupant;
        if (occ != null && occ.ArtRenderer != null) layer = occ.ArtRenderer.sortingLayerID;
        else
            for (int x = 0; x < grid.Width && layer == 0; x++)
                for (int y = 0; y < grid.Height && layer == 0; y++)
                {
                    var o = grid[x, y]?.Occupant;
                    if (o != null && o.ArtRenderer != null) layer = o.ArtRenderer.sortingLayerID;
                }

        frames[cell] = CellModifierFrame.Create(root, gridToWorld(cell.x, cell.y), KifloVFXKit.CellSize(), layer, multiplier);
    }
}
