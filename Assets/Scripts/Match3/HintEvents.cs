/// <summary>
/// Published by HintController when PossibleMoveFinder finds no valid move anywhere on the
/// board. Classic match-3 behavior is to reshuffle when this happens - not implemented here since
/// reshuffling touches Board's populate/spawn logic directly; hook OnNoValidMovesFound (or this
/// event) up to a reshuffle routine if you want that.
/// </summary>
public readonly struct NoValidMovesFoundEvent
{
}

/// <summary>HintController started suggesting a move: swapping the tiles at From and To makes a
/// match. Loops = how many pulse cycles this hint burst plays (see Symbol.PlayHintPulse).</summary>
public readonly struct HintShownEvent
{
    public readonly UnityEngine.Vector2Int From;
    public readonly UnityEngine.Vector2Int To;
    public readonly int Loops;
    public HintShownEvent(UnityEngine.Vector2Int from, UnityEngine.Vector2Int to, int loops)
    {
        From = from;
        To = to;
        Loops = loops;
    }
}

/// <summary>The current move hint went away (player moved, or the board got busy).</summary>
public readonly struct HintClearedEvent { }
