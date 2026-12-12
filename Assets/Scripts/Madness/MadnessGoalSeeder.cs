using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Makes "clear the Madness Symbols" goal stages (StageGoalType.MadnessCleared) always playable:
///
/// 1. The first symbol is guaranteed early. A weighted roll picks WHEN it shows up: already on
///    the board when the stage starts, or dropping in with the refill of the player's 1st, 2nd
///    or 3rd chain (counted from the first move; every cascade step is one chain).
/// 2. Optionally keeps the supply going: whenever the board settles with none left and the goal
///    isn't done yet, the next refill brings a new one - so the stage can't get stuck.
///
/// Works together with Board's natural refill spawning (a random chance on every new tile, all
/// stages): a naturally spawned one counts as the early arrival, and "keep one" only steps in
/// when chance hasn't put one on the board.
///
/// Which symbol arrives is a weighted pick from `pool`. Other goal types are left untouched.
/// </summary>
[DisallowMultipleComponent]
public class MadnessGoalSeeder : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private StageManager stageManager;
    [SerializeField] private GameManager gameManager;

    [Header("When the first one shows up (relative weights)")]
    [Min(0f)] [SerializeField] private float onBoardAtStartWeight = 2f;
    [Min(0f)] [SerializeField] private float fallsInChain1Weight = 1f;
    [Min(0f)] [SerializeField] private float fallsInChain2Weight = 1f;
    [Min(0f)] [SerializeField] private float fallsInChain3Weight = 1f;

    [Header("Which ones")]
    [Tooltip("Weighted pool of symbols the goal stages hand out.")]
    [SerializeField] private MadnessSpawnOption[] pool;

    [Header("Keep the goal reachable")]
    [Tooltip("When the board settles with none of them left and the goal isn't reached yet, the next refill drops a new one in.")]
    [SerializeField] private bool keepOneOnBoard = true;

    [Header("Start placement")]
    [Tooltip("Pause after the board settles before the starting symbol pops in, so the player sees it arrive.")]
    [SerializeField] private float startPlacementDelay = 0.35f;

    private bool goalStage;
    private bool firstDelivered;
    private bool playerMoved;
    private int arrivalChain;   // 0 = on the board at start, 1..3 = falls in on that chain
    private int chainsSeen;
    private int stageToken;

    private void Awake()
    {
        if (board == null) board = FindFirstObjectByType<Board>();
        if (stageManager == null) stageManager = FindFirstObjectByType<StageManager>();
        if (gameManager == null) gameManager = FindFirstObjectByType<GameManager>();
    }

    private void OnEnable()
    {
        EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Subscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Subscribe<ChainMatchedEvent>(HandleChain);
        EventBus.Subscribe<GameStateChangedEvent>(HandleStateChanged);
        EventBus.Subscribe<StageCompletedEvent>(HandleStageEnded);
        EventBus.Subscribe<GameOverEvent>(HandleGameOver);
        EventBus.Subscribe<MadnessSymbolSpawnedEvent>(HandleSpawned);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Unsubscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Unsubscribe<ChainMatchedEvent>(HandleChain);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleStateChanged);
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageEnded);
        EventBus.Unsubscribe<GameOverEvent>(HandleGameOver);
        EventBus.Unsubscribe<MadnessSymbolSpawnedEvent>(HandleSpawned);
    }

    // ---------- Stage lifecycle ----------

    private void HandleStageStarted(StageStartedEvent evt)
    {
        stageToken++;
        if (board != null) board.ClearQueuedMadnessDropIns();

        goalStage = evt.Stage != null && evt.Stage.goalType == StageGoalType.MadnessCleared;
        firstDelivered = false;
        playerMoved = false;
        chainsSeen = 0;
        if (!goalStage) return;

        if (PickDefinition() == null)
        {
            Debug.LogWarning("[MadnessGoalSeeder] Pool is empty - run Kiflo > Set Up Oddball Goals.", this);
            goalStage = false;
            return;
        }

        arrivalChain = RollArrival();
        Debug.Log($"[MadnessGoalSeeder] Goal stage - first one arrives " +
                  (arrivalChain == 0 ? "on the board at start" : $"on chain {arrivalChain}"));
        if (arrivalChain == 0) StartCoroutine(PlaceAtStart(stageToken));
    }

    private void HandleStageEnded(StageCompletedEvent evt) => EndStage();
    private void HandleGameOver(GameOverEvent evt) => EndStage();

    private void EndStage()
    {
        goalStage = false;
        stageToken++;
        if (board != null) board.ClearQueuedMadnessDropIns();
    }

    // ---------- Arrival by chain ----------

    private void HandlePlayerMove(PlayerMoveEvent evt) => playerMoved = true;

    // Chance got there first (natural refill spawn) - that's the early one, no need for another.
    private void HandleSpawned(MadnessSymbolSpawnedEvent evt)
    {
        if (goalStage && !firstDelivered && playerMoved) firstDelivered = true;
    }

    private void HandleChain(ChainMatchedEvent evt)
    {
        // Chains from the board's own setup cleanup don't count - only what the player causes.
        if (!goalStage || firstDelivered || arrivalChain == 0 || !playerMoved) return;

        chainsSeen++;
        if (chainsSeen < arrivalChain) return;

        firstDelivered = true;
        if (CountOnBoard() > 0) return; // e.g. a saved stage resumed with one already there
        board.QueueMadnessDropIn(PickDefinition()); // the refill right after this chain brings it
    }

    // ---------- Keeping one around ----------

    private void HandleStateChanged(GameStateChangedEvent evt)
    {
        if (!goalStage || !firstDelivered || !keepOneOnBoard || board == null) return;
        if (evt.Current != GameManager.GameplayState.Idle) return;
        if (stageManager != null && stageManager.CurrentMadnessClearedCount >= stageManager.CurrentGoalValue) return;
        if (board.PendingMadnessDropIns > 0 || CountOnBoard() > 0) return;

        board.QueueMadnessDropIn(PickDefinition()); // drops in with the next move's refill
    }

    // ---------- Placement at stage start ----------

    private IEnumerator PlaceAtStart(int token)
    {
        yield return null; // the board fills during the StageStarted frame

        // Wait for the board to settle (initial cleanup, intro/tutorial popups, map fade-out).
        while (token == stageToken && gameManager != null && gameManager.CurrentState != GameManager.GameplayState.Idle)
            yield return null;
        if (token != stageToken) yield break;

        yield return new WaitForSecondsRealtime(startPlacementDelay);
        if (token != stageToken) yield break;

        // Still mid-popup or mid-move after the pause? Wait again.
        while (token == stageToken && gameManager != null && gameManager.CurrentState != GameManager.GameplayState.Idle)
            yield return null;
        if (token != stageToken) yield break;

        firstDelivered = true;
        if (CountOnBoard() > 0) yield break; // resumed save already has one

        var def = PickDefinition();
        var symbol = PlaceOnBoard(def);
        if (symbol != null) PlayPopIn(symbol);
        else board.QueueMadnessDropIn(def); // no valid spot (shouldn't happen) - drop one in instead
    }

    /// <summary>
    /// Converts a random plain tile, preferring spots where it won't instantly complete a match
    /// (Madness Symbols can act as wildcards), so the player actually has to go get it.
    /// </summary>
    private Symbol PlaceOnBoard(MadnessSymbolDefinition def)
    {
        if (board == null || def == null) return null;
        var safe = new List<Vector2Int>();
        var any = new List<Vector2Int>();
        var raw = board.Grid.RawGrid;

        for (int x = 0; x < board.Width; x++)
        for (int y = 0; y < board.Height; y++)
        {
            if (!board.Grid.IsActive(x, y)) continue;
            var s = raw[x, y].Occupant;
            if (s == null || s.IsMadness || s.IsLocked || s.IsBurning || s.Special != SpecialType.None) continue;
            var p = new Vector2Int(x, y);
            any.Add(p);
            if (!WouldCompleteMatch(x, y)) safe.Add(p);
        }

        var candidates = safe.Count > 0 ? safe : any;
        while (candidates.Count > 0)
        {
            int i = Random.Range(0, candidates.Count);
            var symbol = board.MakeMadnessSymbolAt(candidates[i], def);
            if (symbol != null) return symbol;
            candidates.RemoveAt(i);
        }
        return null;
    }

    private bool WouldCompleteMatch(int x, int y)
    {
        return Pair(x - 2, y, x - 1, y) || Pair(x - 1, y, x + 1, y) || Pair(x + 1, y, x + 2, y) ||
               Pair(x, y - 2, x, y - 1) || Pair(x, y - 1, x, y + 1) || Pair(x, y + 1, x, y + 2);
    }

    private bool Pair(int ax, int ay, int bx, int by)
    {
        var a = TileAt(ax, ay);
        var b = TileAt(bx, by);
        return a != null && b != null && !a.IsMadness && !b.IsMadness && a.Type == b.Type;
    }

    private Symbol TileAt(int x, int y)
    {
        if (x < 0 || y < 0 || x >= board.Width || y >= board.Height || !board.Grid.IsActive(x, y)) return null;
        return board.Grid.RawGrid[x, y].Occupant;
    }

    private static void PlayPopIn(Symbol symbol)
    {
        var t = symbol.transform;
        t.DOKill(true);
        Vector3 rest = t.localScale;
        t.localScale = Vector3.zero;
        t.DOScale(rest, 0.45f).SetEase(Ease.OutBack, 2.2f);
        t.DOPunchRotation(new Vector3(0f, 0f, 14f), 0.5f, 8, 0.6f).SetDelay(0.3f);
    }

    // ---------- Helpers ----------

    private int CountOnBoard()
    {
        if (board == null || board.Grid == null) return 0;
        int n = 0;
        foreach (var cell in board.Grid.RawGrid)
            if (cell != null && cell.Occupant != null && cell.Occupant.IsMadness) n++;
        return n;
    }

    private int RollArrival()
    {
        float[] w =
        {
            Mathf.Max(0f, onBoardAtStartWeight), Mathf.Max(0f, fallsInChain1Weight),
            Mathf.Max(0f, fallsInChain2Weight), Mathf.Max(0f, fallsInChain3Weight)
        };
        float total = w[0] + w[1] + w[2] + w[3];
        if (total <= 0f) return 0;
        float roll = Random.value * total;
        for (int i = 0; i < w.Length; i++)
        {
            if (roll < w[i]) return i;
            roll -= w[i];
        }
        return 0;
    }

    private MadnessSymbolDefinition PickDefinition()
    {
        if (pool == null || pool.Length == 0) return null;
        float total = 0f;
        foreach (var o in pool) if (o != null && o.definition != null) total += Mathf.Max(0f, o.weight);
        if (total <= 0f) return null;

        float roll = Random.value * total;
        MadnessSymbolDefinition last = null;
        foreach (var o in pool)
        {
            if (o == null || o.definition == null) continue;
            float w = Mathf.Max(0f, o.weight);
            if (w <= 0f) continue;
            last = o.definition;
            if (roll < w) return o.definition;
            roll -= w;
        }
        return last;
    }
}
