using UnityEngine;

/// <summary>Which kind of thing shows this tutorial step. New values are only ever appended, so
/// existing step assets keep their trigger.</summary>
public enum TutorialTriggerType
{
    /// <summary>Shows the first time GameManager enters a given state (see triggerState).</summary>
    GameplayState,

    /// <summary>Shows the first time a specific Madness Symbol definition is spawned onto the
    /// board (see triggerMadnessSymbol). Fires off MadnessSymbolSpawnedEvent, published from
    /// GravityController.Collapse.</summary>
    MadnessSymbolSpawned,

    /// <summary>A stage starts (StageStartedEvent). Combine with onlyOnStageIndex, e.g. 0 for the
    /// very first stage of a run.</summary>
    StageStarted,

    /// <summary>The run map opens to offer the next nodes.</summary>
    MapOpened,

    /// <summary>A shop opens.</summary>
    ShopOpened,

    /// <summary>The player loses health.</summary>
    DamageTaken,

    /// <summary>The Madness meter starts filling (goes above 0).</summary>
    MadnessMeterFilling,

    /// <summary>A stage starts with bonus objectives.</summary>
    BonusObjectivesShown,

    /// <summary>A special tile (row/column/colour clear) is created by a match of 4 or 5.</summary>
    SpecialSymbolCreated,

    /// <summary>A locked/frozen tile is on the board (checked at stage start and after each move).</summary>
    LockOnBoard,

    /// <summary>A tile catches fire.</summary>
    TileIgnited,

    /// <summary>The player enters a Boss node on the map.</summary>
    BossEntered,

    /// <summary>The player enters a special-layout stage node on the map.</summary>
    SpecialLayoutEntered,

    /// <summary>A Grace Move is armed (the next move is free).</summary>
    GraceMoveArmed,

    /// <summary>A random tile goes off on its own ("WONKY!").</summary>
    WonkyProc,

    /// <summary>A stage whose goal is to clear Madness Symbols starts.</summary>
    MadnessGoalStage
}

/// <summary>
/// Designer-facing asset: one tutorial popup. Create via Assets > Create > Match3 > Roguelike >
/// Tutorial Step. Add the created asset to a TutorialSequencer's step list in the Inspector -
/// no code required to add, remove, reorder, or retire a tutorial step.
///
/// Body text supports TextMeshPro rich text, e.g. &lt;b&gt;bold&lt;/b&gt; or
/// &lt;color=#FFD250&gt;gold&lt;/color&gt;. Steps that share a trigger show back-to-back as pages
/// ("TIP 1/3", "Next", ... "Got it!") in list order.
/// </summary>
[CreateAssetMenu(fileName = "TutorialStep", menuName = "Match3/Roguelike/Tutorial Step")]
public class TutorialStepDefinition : ScriptableObject
{
    [Tooltip("Unique key used to remember whether this step has already been shown. Leave blank " +
             "to use the asset's file name - only set this explicitly if you plan to rename the " +
             "asset later and want to keep players' existing 'already seen' state.")]
    [SerializeField] private string id;

    [Header("Trigger")]
    public TutorialTriggerType triggerType = TutorialTriggerType.GameplayState;

    [Tooltip("Used when Trigger Type = GameplayState. Shows the first time GameManager enters this state.")]
    public GameManager.GameplayState triggerState;

    [Tooltip("-1 = trigger on any stage. Set to a specific 0-based stage index to restrict this " +
             "step to one stage, e.g. a swap tutorial that should only appear on stage 0. Used with " +
             "the GameplayState and StageStarted trigger types.")]
    public int onlyOnStageIndex = -1;

    [Tooltip("Used when Trigger Type = MadnessSymbolSpawned. Shows the first time this specific " +
             "Madness Symbol definition is spawned onto the board (from any spawn source).")]
    public MadnessSymbolDefinition triggerMadnessSymbol;

    [Header("Content")]
    public string title;
    [TextArea(3, 8)] public string body;
    [Tooltip("Optional picture shown above the title. Madness Symbol steps use the symbol's own " +
             "icon automatically when this is empty.")]
    public Sprite icon;

    [Header("Behavior")]
    [Tooltip("On: shown once ever per device, then never again. Off: shown every time the " +
             "trigger fires - use for a reminder rather than a one-time introduction.")]
    public bool showOnce = true;

    public string Id => string.IsNullOrEmpty(id) ? name : id;

    /// <summary>The picture to show: the explicit icon, else the Madness Symbol's icon.</summary>
    public Sprite DisplayIcon => icon != null ? icon : (triggerMadnessSymbol != null ? triggerMadnessSymbol.icon : null);

#if UNITY_EDITOR
    /// <summary>
    /// Catches a specific footgun: a GameplayState trigger targeting Popup itself. Entering
    /// Popup state is always a side effect of SOME popup already opening (this one or any
    /// other), so a step configured this way doesn't fire "when the player is shown a popup" -
    /// it fires as a side effect of any unrelated popup opening, then queues itself right behind
    /// it, which looks like a delayed/misfiring trigger rather than the actual intended one.
    /// </summary>
    private void OnValidate()
    {
        if (triggerType == TutorialTriggerType.GameplayState && triggerState == GameManager.GameplayState.Popup)
            Debug.LogWarning($"[TutorialStepDefinition] '{name}': Trigger Type is GameplayState with " +
                              "Trigger State = Popup. This fires off of ANY popup opening (including " +
                              "this step's own), not a specific moment - almost certainly not what you " +
                              "want. Did you mean to set Trigger Type to MadnessSymbolSpawned instead?", this);
    }

    /// <summary>Editor-only: lets Kiflo > Create Tutorials set a stable id.</summary>
    public void EditorSetId(string value) => id = value;
#endif
}
