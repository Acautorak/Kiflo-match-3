public enum LockBehavior
{
    None,       // not locked
    Permanent,  // only loses a layer when caught in a match/special clear
    Temporary   // also loses a layer automatically after a set number of player moves
}

/// <summary>
/// How a locked/frozen tile reacts to gravity, set per lock (InitialLockPlacement /
/// LockSpawnOption) so one board can mix both kinds.
/// </summary>
public enum LockGravity
{
    BoardDefault, // follow the board/stage-wide "Locked Tiles Fall With Gravity" toggle
    Falls,        // frozen tile still drops into empty space like a normal tile
    Blocker       // frozen tile stays put; tiles slide in diagonally to fill the gap under it
}
