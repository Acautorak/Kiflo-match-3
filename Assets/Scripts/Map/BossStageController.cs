using System.Collections;
using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;

/// <summary>
/// Makes Boss nodes on the map play like a boss: each boss gets a name and one or two rules,
/// announced on a "BOSS STAGE" card when it starts and tracked on a red line in the HUD.
///
///  - MOVE LIMIT: clear the stage within N moves. Running out costs a heart and gives a few extra
///    moves, so the pressure keeps building without ending the run outright.
///  - KEBAB RAIN: every few moves, Bomb Kebabs drop onto the board. Each shows its fuse; if it
///    isn't matched before the fuse runs out it explodes for a heart (and keeps ticking).
///
/// The first boss of a run gets one rule; later bosses get both, with a tighter move limit and
/// more kebabs per wave. The board's background turns blood red for the fight.
///
/// Rules are judged once each move has fully resolved (the board back at rest), so a move whose
/// cascade completes the goal never also costs a heart. Grace Moves are free here too.
/// Set up by Kiflo > Set Up Boss Stages.
/// </summary>
public class BossStageController : MonoBehaviour
{
    [Header("References (auto-found if empty)")]
    [SerializeField] private StageManager stageManager;
    [SerializeField] private Board board;
    [SerializeField] private GameManager gameManager;
    [SerializeField] private PlayerHealth playerHealth;

    [Header("HUD")]
    [Tooltip("Red rules line shown in the HUD during a boss (moves left, next kebab wave).")]
    [SerializeField] private TMP_Text infoText;
    [Tooltip("Hidden while a boss is running (e.g. the score line the rules line replaces).")]
    [SerializeField] private GameObject[] hideDuringBoss = System.Array.Empty<GameObject>();

    [Header("Move Limit")]
    [Min(1)] [SerializeField] private int firstBossMoveLimit = 30;
    [Tooltip("Each later boss allows this many fewer moves...")]
    [Min(0)] [SerializeField] private int moveLimitDropPerBoss = 2;
    [Tooltip("...but never fewer than this.")]
    [Min(1)] [SerializeField] private int minMoveLimit = 18;
    [Min(1)] [SerializeField] private int damageWhenOutOfMoves = 1;
    [Min(1)] [SerializeField] private int extraMovesWhenOut = 5;

    [Header("Kebab Rain")]
    [Tooltip("The Madness Symbol that drops in - a Bomb Kebab with a Growing Damage fuse.")]
    [SerializeField] private MadnessSymbolDefinition bombKebab;
    [Min(1)] [SerializeField] private int movesBetweenWaves = 4;
    [Min(0)] [SerializeField] private int firstWaveAfterMoves = 2;
    [Min(1)] [SerializeField] private int bombsPerWave = 1;
    [Tooltip("Extra bombs per wave for each boss after the first, up to maxBombsPerWave.")]
    [Min(0)] [SerializeField] private int extraBombsPerBoss = 1;
    [Min(1)] [SerializeField] private int maxBombsPerWave = 3;

    [Header("Mood")]
    [Tooltip("World background sprite tinted during the fight. Optional.")]
    [SerializeField] private SpriteRenderer background;
    [SerializeField] private Color bossTint = new Color(0.32f, 0.09f, 0.11f, 1f);
    [Min(0f)] [SerializeField] private float tintDuration = 0.8f;
    [SerializeField] private Color infoColor = new Color(1f, 0.42f, 0.45f);
    [SerializeField] private string[] bossNames =
    {
        "The Kebab King", "Sauce Boss", "Grill Master", "The Big Doner",
        "Lord of the Spit", "The Garlic Baron", "Chef Chaos"
    };

    [Header("Fuse labels on Bomb Kebabs")]
    [SerializeField] private float fuseFontSize = 5f;
    [SerializeField] private Vector2 fuseOffset = new Vector2(0.3f, -0.3f);
    [SerializeField] private Color fuseColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] private Color fuseLastColor = new Color(1f, 0.3f, 0.3f);

    private bool active;
    private bool moveLimit;
    private bool kebabRain;
    private int movesLeft;
    private int movesUntilWave;
    private int bombsThisBoss;
    private bool pendingSettle;
    private Color restingTint = Color.white;
    private bool tintCaptured;
    private Tween tintTween;
    private readonly List<(Symbol symbol, TextMeshPro label)> fuses = new List<(Symbol, TextMeshPro)>();

    public bool IsBossActive => active;

    private void Awake()
    {
        if (stageManager == null) stageManager = FindAnyObjectByType<StageManager>();
        if (board == null) board = FindAnyObjectByType<Board>();
        if (gameManager == null) gameManager = FindAnyObjectByType<GameManager>();
        if (playerHealth == null) playerHealth = FindAnyObjectByType<PlayerHealth>();
        if (infoText != null) infoText.gameObject.SetActive(false);
    }

    private void OnEnable()
    {
        EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Subscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Subscribe<GameOverEvent>(HandleGameOver);
        EventBus.Subscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Subscribe<GameStateChangedEvent>(HandleStateChanged);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Unsubscribe<GameOverEvent>(HandleGameOver);
        EventBus.Unsubscribe<PlayerMoveEvent>(HandlePlayerMove);
        EventBus.Unsubscribe<GameStateChangedEvent>(HandleStateChanged);
    }

    // ---------- Start / end ----------

    // Wait a frame: when resuming a save, the stage-start event fires before the map is loaded.
    private void HandleStageStarted(StageStartedEvent evt) => StartCoroutine(EvaluateNextFrame());

    private IEnumerator EvaluateNextFrame()
    {
        yield return null;
        var map = MapManager.Instance;
        var node = map != null ? map.CurrentNode : null;
        if (node != null && node.type == MapNodeType.Boss) Begin(node);
        else End();
    }

    private void HandleStageCompleted(StageCompletedEvent evt) => End();
    private void HandleGameOver(GameOverEvent evt) => End();

    private void Begin(MapNode node)
    {
        int interval = MapManager.Instance != null && MapManager.Instance.Config != null
            ? Mathf.Max(1, MapManager.Instance.Config.bossInterval) : 7;
        int bossNumber = Mathf.Max(1, node.layer / interval);
        int seed = stageManager != null ? stageManager.RunSeed : 0;
        var rng = new System.Random(unchecked(seed * 31 + node.id * 7919 + 101));

        if (bossNumber <= 1)
        {
            moveLimit = rng.Next(2) == 0;
            kebabRain = !moveLimit;
        }
        else moveLimit = kebabRain = true;
        if (bombKebab == null) { kebabRain = false; moveLimit = true; }

        movesLeft = Mathf.Max(minMoveLimit, firstBossMoveLimit - moveLimitDropPerBoss * (bossNumber - 1));
        movesUntilWave = firstWaveAfterMoves;
        bombsThisBoss = Mathf.Min(maxBombsPerWave, bombsPerWave + extraBombsPerBoss * (bossNumber - 1));
        pendingSettle = false;
        active = true;

        string bossName = bossNames != null && bossNames.Length > 0 ? bossNames[rng.Next(bossNames.Length)] : "Boss";
        ShowIntro(bossName);
        SetMood(true);
        RefreshHud();
    }

    private void End()
    {
        if (!active && !tintCaptured) return;
        active = false;
        pendingSettle = false;
        SetMood(false);
        foreach (var f in fuses) if (f.label != null) Destroy(f.label.gameObject);
        fuses.Clear();
    }

    private void ShowIntro(string bossName)
    {
        if (PopupManager.Instance == null) return;
        const string heart = "<color=#E8424F>♥ heart</color>";
        var body = new System.Text.StringBuilder();
        if (moveLimit)
            body.Append($"<b>Move limit:</b> win within <b>{movesLeft} moves</b>. Run out and you lose a {heart}, then get {extraMovesWhenOut} more.\n");
        if (kebabRain)
            body.Append($"<b>Kebab rain:</b> every {movesBetweenWaves} moves, Bomb Kebabs drop in. Match them before the fuse hits 0, or they explode for a {heart}.\n");
        body.Append("Win for a big <color=#FFD250>● coin</color> bonus!");

        PopupManager.Instance.Show(new PopupRequest
        {
            Eyebrow = "BOSS STAGE",
            Title = bossName,
            Body = body.ToString(),
            Icon = kebabRain && bombKebab != null ? bombKebab.icon : null,
            Button = new PopupButtonOption { Label = "Bring it on!" }
        });
    }

    // ---------- Rules ----------

    private bool StageDone => stageManager != null && (stageManager.IsStageClearPending || stageManager.IsStageCleared);

    private void HandlePlayerMove(PlayerMoveEvent evt)
    {
        if (!active || evt.WasGraceMove || StageDone) return;
        if (moveLimit) movesLeft--;
        if (kebabRain) movesUntilWave--;
        pendingSettle = true;
        RefreshHud();
    }

    private void HandleStateChanged(GameStateChangedEvent evt)
    {
        if (!active || !pendingSettle) return;
        if (evt.Current != GameManager.GameplayState.Idle && evt.Current != GameManager.GameplayState.GracePeriod) return;
        pendingSettle = false;
        OnMoveSettled();
    }

    private void OnMoveSettled()
    {
        if (StageDone || (gameManager != null && gameManager.IsInFeatureMode))
        {
            RefreshHud();
            return;
        }

        if (moveLimit && movesLeft <= 0)
        {
            movesLeft += extraMovesWhenOut;
            if (infoText != null) infoText.transform.DOPunchScale(Vector3.one * 0.35f, 0.45f, 6, 0.5f).SetUpdate(true);
            playerHealth?.TakeDamage(damageWhenOutOfMoves);
        }

        if (kebabRain && movesUntilWave <= 0)
        {
            movesUntilWave = movesBetweenWaves;
            DropKebabs(bombsThisBoss);
        }

        RefreshHud();
    }

    private void DropKebabs(int count)
    {
        if (board == null || bombKebab == null) return;

        var cells = new List<Vector2Int>();
        for (int x = 0; x < board.Width; x++)
            for (int y = 0; y < board.Height; y++)
                cells.Add(new Vector2Int(x, y));

        int placed = 0;
        while (placed < count && cells.Count > 0)
        {
            int i = Random.Range(0, cells.Count);
            var pos = cells[i];
            cells.RemoveAt(i);

            var symbol = board.MakeMadnessSymbolAt(pos, bombKebab);
            if (symbol == null) continue;
            placed++;
            PlayDrop(symbol);
            AttachFuse(symbol);
        }
    }

    /// <summary>The kebab lands with a bounce instead of just appearing.</summary>
    private static void PlayDrop(Symbol symbol)
    {
        var t = symbol.transform;
        t.DOKill(true);
        Vector3 rest = t.position;
        t.position = rest + Vector3.up * 1.4f;
        t.DOMove(rest, 0.4f).SetEase(Ease.OutBounce);
        t.DOPunchScale(Vector3.one * 0.25f, 0.4f, 5, 0.6f).SetDelay(0.3f);
    }

    private int FuseLength
    {
        get
        {
            if (bombKebab != null && bombKebab.onSurvivedMoveEffects != null)
                foreach (var e in bombKebab.onSurvivedMoveEffects)
                    if (e is MadnessGrowingDamageEffect g && g.detonateAfterMoves > 0) return g.detonateAfterMoves;
            return 3;
        }
    }

    private void AttachFuse(Symbol symbol)
    {
        var go = new GameObject("BossFuse");
        go.transform.SetParent(symbol.transform, false);
        float s = Mathf.Max(0.0001f, symbol.transform.lossyScale.x);
        go.transform.localScale = Vector3.one / s;
        go.transform.localPosition = new Vector3(fuseOffset.x / s, fuseOffset.y / s, -0.01f);

        var label = go.AddComponent<TextMeshPro>();
        label.alignment = TextAlignmentOptions.Center;
        label.fontStyle = FontStyles.Bold;
        label.fontSize = fuseFontSize;
        label.rectTransform.sizeDelta = new Vector2(1f, 1f);
        label.outlineWidth = 0.3f;
        label.outlineColor = new Color32(0, 0, 0, 255);
        var sr = symbol.GetComponentInChildren<SpriteRenderer>();
        if (sr != null)
        {
            label.sortingLayerID = sr.sortingLayerID;
            label.sortingOrder = sr.sortingOrder + 50;
        }
        fuses.Add((symbol, label));
    }

    private void RefreshFuses()
    {
        int fuse = FuseLength;
        for (int i = fuses.Count - 1; i >= 0; i--)
        {
            var (symbol, label) = fuses[i];
            if (symbol == null || label == null || symbol.MadnessDefinition != bombKebab)
            {
                if (label != null) Destroy(label.gameObject);
                fuses.RemoveAt(i);
                continue;
            }
            int left = Mathf.Max(0, fuse - symbol.MadnessMovesSurvived);
            label.text = left.ToString();
            label.color = left <= 1 ? fuseLastColor : fuseColor;
        }
    }

    // ---------- HUD / mood ----------

    private void RefreshHud()
    {
        RefreshFuses();
        if (infoText == null) return;
        infoText.gameObject.SetActive(active);
        foreach (var go in hideDuringBoss) if (go != null) go.SetActive(!active);
        if (!active) return;

        var parts = new List<string> { "<b>BOSS</b>" };
        if (moveLimit)
        {
            string moves = $"{movesLeft} moves left";
            parts.Add(movesLeft <= 5 ? $"<b>{moves}</b>" : moves);
        }
        if (kebabRain)
            parts.Add(movesUntilWave <= 1 ? "<b>kebabs next move!</b>" : $"kebabs in {movesUntilWave}");
        infoText.color = infoColor;
        infoText.text = string.Join("  ·  ", parts);
    }

    private void SetMood(bool boss)
    {
        if (!boss)
        {
            if (infoText != null) infoText.gameObject.SetActive(false);
            foreach (var go in hideDuringBoss) if (go != null) go.SetActive(true);
        }
        if (background == null) return;

        if (!tintCaptured)
        {
            if (!boss) return;
            restingTint = background.color;
            tintCaptured = true;
        }
        var from = background.color;
        var to = boss ? bossTint : restingTint;
        tintTween?.Kill();
        var bg = background;
        tintTween = DOVirtual.Float(0f, 1f, tintDuration, k => { if (bg != null) bg.color = Color.Lerp(from, to, k); })
            .SetUpdate(true);
        if (!boss) tintCaptured = false;
    }
}
