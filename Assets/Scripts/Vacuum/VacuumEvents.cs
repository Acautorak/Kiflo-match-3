using UnityEngine;

/// <summary>
/// EventBus events for the Vacuum powerup (see PlayerRunStats.VacuumChance and
/// MatchResolver.TriggerVacuum). There's no dedicated art for this yet - VacuumVisualizer listens
/// for these and draws a placeholder little robot-vacuum that drives from tile to tile, so swapping
/// in real VFX later is just replacing that one MonoBehaviour; nothing in MatchResolver needs to
/// change. Unlike Chain Lightning, the vacuum is a persistent object for the whole proc (it enters,
/// travels, slurps, then leaves), so the events describe that lifecycle: Started -> (Move -> Suck)
/// per tile -> Finished.
/// </summary>
public readonly struct VacuumStartedEvent
{
    /// <summary>World position just off the board's left edge where the vacuum drives in from.</summary>
    public readonly Vector3 EntryWorld;
    /// <summary>How many tiles this proc plans to vacuum (it may collect fewer if the board runs
    /// out of loose tiles).</summary>
    public readonly int PlannedCount;

    public VacuumStartedEvent(Vector3 entryWorld, int plannedCount)
    {
        EntryWorld = entryWorld;
        PlannedCount = plannedCount;
    }
}

/// <summary>The vacuum drives from FromWorld to ToWorld (the next target tile's center) over
/// Duration seconds. MatchResolver waits exactly this long before the Suck below fires.</summary>
public readonly struct VacuumMoveEvent
{
    public readonly Vector3 FromWorld;
    public readonly Vector3 ToWorld;
    public readonly float Duration;

    public VacuumMoveEvent(Vector3 fromWorld, Vector3 toWorld, float duration)
    {
        FromWorld = fromWorld;
        ToWorld = toWorld;
        Duration = duration;
    }
}

/// <summary>The vacuum has arrived and the real tile is shrinking into it right now (via
/// Symbol.PlayMergeInto). Suction VFX hooks in here.</summary>
public readonly struct VacuumSuckEvent
{
    /// <summary>World position of the tile being sucked up (also where the vacuum is sitting).</summary>
    public readonly Vector3 TileWorld;
    /// <summary>Seconds MatchResolver pauses on this tile before moving on.</summary>
    public readonly float Duration;
    /// <summary>0-based index of this tile within the proc.</summary>
    public readonly int Index;
    public readonly int Total;

    public VacuumSuckEvent(Vector3 tileWorld, float duration, int index, int total)
    {
        TileWorld = tileWorld;
        Duration = duration;
        Index = index;
        Total = total;
    }
}

/// <summary>Every planned tile has been collected; the vacuum drives off to ExitWorld over Duration
/// seconds. MatchResolver waits that long before continuing to the refill.</summary>
public readonly struct VacuumFinishedEvent
{
    public readonly Vector3 FromWorld;
    public readonly Vector3 ExitWorld;
    public readonly float Duration;

    public VacuumFinishedEvent(Vector3 fromWorld, Vector3 exitWorld, float duration)
    {
        FromWorld = fromWorld;
        ExitWorld = exitWorld;
        Duration = duration;
    }
}
