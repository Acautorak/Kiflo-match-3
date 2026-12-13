using System.Collections.Generic;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// Endless map screen. Only a small window of the path is shown, bottom to top:
///   previous node (where you came from) -> current node (you are here) -> next choices.
///
/// When the map opens after finishing a node, the view drifts forward a little and the freshly
/// generated choices grow out of the current node one by one (path extends, then the node pops in)
/// instead of just appearing. Choices become clickable once the reveal finishes.
///
/// Clicking a choice does NOT enter it immediately: the other choices fade out, a marker travels
/// along the path to the clicked node, it becomes the active (pulsing) node, and only then is
/// MapManager.SelectNode called, which starts the stage / opens the shop.
///
/// Put this on an ALWAYS-ACTIVE object (not on mapPanel itself) so it can hear events while the
/// panel is hidden.
///
/// Setup:
///  - mapPanel:         the panel shown between stages (hidden in Start).
///  - scrollRect:       a ScrollRect inside the panel. Its Content is used as the map canvas -
///                      leave Content's layout/anchors alone, this script sets them.
///  - nodePrefab:       a Button (with an Image as target graphic) with an optional TMP_Text child.
///                      Its size in the prefab is the node's size on the map.
///  - coinText / runCompletePanel: optional (the endless map never completes, so runCompletePanel
///                      only shows if something else publishes RunMapCompletedEvent).
///  - Sprites are optional - without them nodes and the marker are tinted squares.
/// </summary>
public class MapScreenUI : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private GameObject mapPanel;
    [SerializeField] private ScrollRect scrollRect;
    [SerializeField] private Button nodePrefab;
    [SerializeField] private TMP_Text coinText;
    [SerializeField] private GameObject runCompletePanel;
    [Tooltip("Optional line under the map title summarising the stage you just cleared.")]
    [SerializeField] private TMP_Text subtitleText;
    [Tooltip("{0} = stage number just cleared, {1} = moves it took.")]
    [SerializeField] private string subtitleFormat = "Stage {0} cleared in {1} moves";

    [Header("Layout")]
    [Tooltip("Vertical distance between rows (previous / current / next), in canvas units.")]
    [SerializeField] private float layerSpacing = 260f;
    [Tooltip("Horizontal distance between the next choices.")]
    [FormerlySerializedAs("verticalSpacing")]
    [SerializeField] private float branchSpacing = 170f;
    [Tooltip("Minimum empty space below the previous node and above the next choices.")]
    [SerializeField] private float edgePadding = 200f;
    [Tooltip("Random per-node offset so the map looks hand-placed rather than gridded. Deterministic per node.")]
    [SerializeField] private Vector2 positionJitter = new Vector2(30f, 25f);
    [Tooltip("Spread rows and choices out to use the available space (Layer/Branch Spacing become minimums).")]
    [SerializeField] private bool fillAvailableSpace = true;
    [Tooltip("How much of the free height the three rows spread across.")]
    [Range(0.3f, 1f)] [SerializeField] private float verticalFill = 0.9f;
    [Tooltip("Where the current position sits, as a fraction of the map's height from the bottom (0.5 = centred). " +
             "The whole map moves with it.")]
    [Range(0.2f, 0.5f)] [SerializeField] private float currentRowHeight = 0.333f;
    [Tooltip("The previous stop is never pushed lower than this (px from the bottom), so it stays on screen - " +
             "the path behind you gets shorter instead.")]
    [SerializeField] private float minPreviousRowY = 110f;
    [Tooltip("Space kept free at the left and right edges when spreading the choices.")]
    [SerializeField] private float sidePadding = 150f;
    [Tooltip("Never spread two neighbouring choices further apart than this.")]
    [SerializeField] private float maxBranchSpacing = 420f;

    [Header("Paths")]
    [SerializeField] private float pathWidth = 6f;
    [SerializeField] private Color pathLocked = new Color(1f, 1f, 1f, 0.15f);
    [SerializeField] private Color pathReachable = new Color(1f, 0.9f, 0.5f, 0.9f);
    [SerializeField] private Color pathTraveled = new Color(0.8f, 0.8f, 0.8f, 0.6f);
    [Tooltip("Optional material for the path Images. Empty = plain bars.")]
    [SerializeField] private Material pathMaterial;
    [Tooltip("Optional sprite repeated along each path, e.g. a dot for a dotted board-game trail. Empty = plain bars.")]
    [SerializeField] private Sprite pathSprite;
    [Tooltip("Size of each repeat of Path Sprite (higher = smaller, closer dots).")]
    [Min(0.1f)] [SerializeField] private float pathSpriteScale = 0.8f;

    [Header("Node Visuals")]
    [SerializeField] private Sprite stageSprite;
    [SerializeField] private Sprite shopSprite;
    [SerializeField] private Sprite bossSprite;
    [SerializeField] private Color stageColor = Color.white;
    [SerializeField] private Color shopColor = new Color(1f, 0.85f, 0.3f);
    [SerializeField] private Color bossColor = new Color(1f, 0.4f, 0.4f);
    [Tooltip("Multiplied into a node's colour once it has been visited.")]
    [SerializeField] private Color visitedTint = new Color(0.45f, 0.45f, 0.45f, 1f);
    [Tooltip("Multiplied into a node's colour while it's ahead but not reachable yet.")]
    [SerializeField] private Color lockedTint = new Color(0.6f, 0.6f, 0.6f, 0.6f);
    [SerializeField] private float currentScale = 1.25f;
    [SerializeField] private float reachableScale = 1.1f;

    [Header("Position Marker (\"you are here\")")]
    [Tooltip("Optional sprite for the marker that sits on the current node and travels between nodes. " +
             "Leave empty for a plain tinted square.")]
    [SerializeField] private Sprite markerSprite;
    [SerializeField] private Vector2 markerSize = new Vector2(44f, 44f);
    [Tooltip("Offset from the node's centre, e.g. a few units up so the marker doesn't cover the label.")]
    [SerializeField] private Vector2 markerOffset = Vector2.zero;
    [SerializeField] private Color markerColor = new Color(1f, 0.9f, 0.4f, 1f);
    [SerializeField] private Color markerPulseColor = new Color(1f, 0.5f, 0.2f, 1f);

    [Header("Position Marker - Casino Style")]
    [Tooltip("Replaces the plain marker with a NetEnt-style spotlight behind the current node (rotating " +
             "rays, gold bulb ring, shockwaves, orbiting sparkles) and a bouncing gold map pin above it. " +
             "Uses Resources/MapMarker.mat (shader Match3/UI/MapMarker) unless an override is assigned.")]
    [SerializeField] private bool casinoMarker = true;
    [SerializeField] private Material casinoMarkerMaterial;
    [Tooltip("Spotlight diameter as a multiple of the node's size (prefab size x Current Scale).")]
    [Min(1f)] [SerializeField] private float spotlightScale = 2.6f;
    [SerializeField] private Vector2 pinSize = new Vector2(86f, 86f);
    [Tooltip("Gap between the top of the current node and the pin's tip.")]
    [SerializeField] private float pinGap = 6f;
    [SerializeField] private float pinBobHeight = 12f;
    [SerializeField] private float pinBobSpeed = 3.2f;
    [Tooltip("How high the pin hops while travelling between nodes.")]
    [SerializeField] private float pinHopHeight = 70f;
    [Tooltip("How far above its resting spot the pin drops in from when the map opens.")]
    [SerializeField] private float pinDropHeight = 140f;
    [Min(0.05f)] [SerializeField] private float pinDropDuration = 0.5f;
    [Min(0.05f)] [SerializeField] private float arrivalBurstDuration = 0.65f;

    [Header("Pulse")]
    [Tooltip("Seconds for one half of the pulse (grow or shrink).")]
    [Min(0.05f)] [SerializeField] private float pulseDuration = 0.6f;
    [Tooltip("Marker scale at the top of the pulse (resting scale is 1).")]
    [SerializeField] private float markerPulseScale = 1.3f;
    [Tooltip("Extra scale multiplier the active node itself pulses by (1 = node doesn't pulse).")]
    [SerializeField] private float nodePulseScale = 1.08f;

    [Header("Reveal (new choices appearing)")]
    [Tooltip("How far (canvas units) the whole map drifts upward as it opens, like walking forward. 0 = no drift.")]
    [SerializeField] private float openDriftDistance = 140f;
    [Min(0.01f)] [SerializeField] private float openDriftDuration = 0.6f;
    [Tooltip("Pause after the map opens before the first new path starts growing.")]
    [Min(0f)] [SerializeField] private float revealDelay = 0.35f;
    [Tooltip("Seconds for a path to grow from the current node to a new choice.")]
    [Min(0.01f)] [SerializeField] private float pathGrowDuration = 0.35f;
    [Tooltip("Seconds for a new node to pop in at the end of its path.")]
    [Min(0.01f)] [SerializeField] private float nodePopDuration = 0.35f;
    [Tooltip("Delay between consecutive choices starting their reveal.")]
    [Min(0f)] [SerializeField] private float revealStagger = 0.18f;

    [Header("Travel")]
    [Tooltip("Seconds the marker takes to travel along a path.")]
    [Min(0.05f)] [SerializeField] private float travelDuration = 0.9f;
    [Tooltip("How much the marker swells mid-flight (0 = constant size).")]
    [SerializeField] private float travelSwell = 0.35f;
    [Tooltip("Seconds for the choices you didn't take to fade out once you pick one.")]
    [Min(0.01f)] [SerializeField] private float unchosenFadeDuration = 0.3f;
    [Tooltip("Pause after arriving, with the new node pulsing, before the stage actually starts.")]
    [Min(0f)] [SerializeField] private float arriveDelay = 0.5f;

    [Header("Labels")]
    [SerializeField] private string stageLabel = "Stage";
    [SerializeField] private string shopLabel = "Shop";
    [SerializeField] private string bossLabel = "Boss";
    [Tooltip("Appended to Stage nodes that use a hand-made board shape.")]
    [SerializeField] private string shapedSuffix = "*";
    [Tooltip("Put in front of the stage label on small-board stages.")]
    [SerializeField] private string compactPrefix = "Mini ";

    [Header("Active Powerups Bar")]
    [Tooltip("Strip showing the powerups you own, colored by family. Leave empty to have one built " +
             "automatically along the bottom of the map panel.")]
    [SerializeField] private ActivePowerupsBar activePowerupsBar;
    [SerializeField] private bool autoBuildPowerupsBar = true;
    [Tooltip("Top edge of the auto-built bar, as a fraction of the map panel's height. The map's scroll " +
             "area is pushed up to start just above it.")]
    [Range(0.05f, 0.3f)] [SerializeField] private float powerupsBarTop = 0.115f;

    private class NodeView
    {
        public RectTransform rt;
        public Button button;
        public Image graphic;
        public CanvasGroup group;
        public Color baseColor;
    }

    private readonly List<GameObject> spawned = new List<GameObject>();
    private readonly Dictionary<int, NodeView> views = new Dictionary<int, NodeView>();
    private readonly Dictionary<int, Vector2> nodePositions = new Dictionary<int, Vector2>();
    /// <summary>current -> choice paths, keyed by the choice's node id.</summary>
    private readonly Dictionary<int, Image> choicePaths = new Dictionary<int, Image>();
    private readonly List<int> choiceIds = new List<int>();

    private RectTransform mapRoot;
    private RectTransform marker;
    private Image markerImage;
    private int currentId = -1;
    private bool isTraveling;
    private bool isRevealing;
    private int hideVersion;
    private Tween pulseTween;
    private Tween travelTween;
    private Tween delayTween;
    private Sequence revealSeq;
    private Sequence fadeSeq;

    // Casino-style marker: spotlight sits behind the nodes, the pin (= `marker`) sits above them.
    private RectTransform spotlight;
    private Material spotlightMat;
    private Material pinMat;
    private Vector2 pinRest;
    private Tween burstTween;
    private Tween introTween;
    // Globals, not per-material: a uGUI Mask renders a hidden copy of the material, which only
    // globals reach. Only one map marker exists at a time, so sharing them is fine.
    private static readonly int MarkerTimeId = Shader.PropertyToID("_MapMarkerTime");
    private static readonly int MarkerEnergyId = Shader.PropertyToID("_MapMarkerEnergy");
    private static readonly int MarkerBurstId = Shader.PropertyToID("_MapMarkerBurst");
    private static readonly int MarkerModeId = Shader.PropertyToID("_Mode");
    private static Material defaultCasinoMarkerMaterial;
    private static bool defaultCasinoMarkerLookedUp;

    private bool UseCasinoMarker => casinoMarker && GetCasinoMarkerMaterial() != null;

    private void OnEnable()
    {
        Unsub();
        EventBus.Subscribe<MapChoicesOfferedEvent>(HandleChoices);
        EventBus.Subscribe<MapNodeEnteredEvent>(HandleNodeEntered);
        EventBus.Subscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Subscribe<RunMapCompletedEvent>(HandleRunComplete);
        EventBus.Subscribe<CurrencyChangedEvent>(HandleCurrency);

        if (coinText != null && CurrencyManager.Instance != null)
            coinText.text = CurrencyManager.Instance.Balance.ToString();
    }

    private void OnDisable()
    {
        Unsub();
        KillTweens();
    }

    private void Unsub()
    {
        EventBus.Unsubscribe<MapChoicesOfferedEvent>(HandleChoices);
        EventBus.Unsubscribe<MapNodeEnteredEvent>(HandleNodeEntered);
        EventBus.Unsubscribe<StageStartedEvent>(HandleStageStarted);
        EventBus.Unsubscribe<RunMapCompletedEvent>(HandleRunComplete);
        EventBus.Unsubscribe<CurrencyChangedEvent>(HandleCurrency);
    }

    private void Start()
    {
        if (mapPanel != null) mapPanel.SetActive(false);
        if (runCompletePanel != null) runCompletePanel.SetActive(false);
    }

    // ---------- Events ----------

    private void HandleChoices(MapChoicesOfferedEvent evt)
    {
        if (runCompletePanel != null) runCompletePanel.SetActive(false);
        var mapManager = MapManager.Instance;
        if (mapManager == null || mapManager.Map == null) return;

        hideVersion++; // cancels the clean-up of a hide that's still animating out
        RefreshSubtitle();
        EnsurePowerupsBar();
        UIAnim.SetActive(mapPanel, true);
        if (activePowerupsBar != null) activePowerupsBar.Refresh();
        Rebuild(mapManager.PreviousNode, mapManager.CurrentNode, evt.Choices);
    }

    private void HandleNodeEntered(MapNodeEnteredEvent evt) => HidePanel();

    /// <summary>Builds the active-powerups bar along the bottom of the map panel the first time the
    /// map opens (unless one is assigned), and moves the map's scroll area up so they don't overlap.
    /// Runs before Rebuild so the node layout already fits the smaller area.</summary>
    private void EnsurePowerupsBar()
    {
        if (activePowerupsBar != null || !autoBuildPowerupsBar || mapPanel == null) return;
        var panelRt = mapPanel.transform as RectTransform;
        if (panelRt == null) return;

        activePowerupsBar = ActivePowerupsBar.Create(panelRt, new Vector2(0.03f, 0.012f),
            new Vector2(0.97f, powerupsBarTop), subtitleText != null ? subtitleText : coinText);

        if (scrollRect != null)
        {
            var srt = (RectTransform)scrollRect.transform;
            float bottom = powerupsBarTop + 0.006f;
            if (srt.anchorMin.y < bottom) srt.anchorMin = new Vector2(srt.anchorMin.x, bottom);
        }
    }

    private StageManager stageManagerCache;
    private Board boardCache;

    /// <summary>Stage number and moves live here rather than on the in-game HUD.</summary>
    private void RefreshSubtitle()
    {
        if (subtitleText == null) return;
        if (stageManagerCache == null) stageManagerCache = FindAnyObjectByType<StageManager>();
        if (boardCache == null) boardCache = FindAnyObjectByType<Board>();
        int stage = stageManagerCache != null ? stageManagerCache.CurrentStageIndex + 1 : 0;
        int moves = boardCache != null ? boardCache.MoveCount : 0;
        subtitleText.text = stage > 0 ? string.Format(subtitleFormat, stage, moves) : string.Empty;
    }

    // Covers resuming straight into a stage, or any stage start while the panel is open.
    private void HandleStageStarted(StageStartedEvent evt)
    {
        HidePanel();
        if (runCompletePanel != null) runCompletePanel.SetActive(false);
    }

    private void HandleRunComplete(RunMapCompletedEvent evt)
    {
        HidePanel();
        if (runCompletePanel != null) runCompletePanel.SetActive(true);
    }

    private void HandleCurrency(CurrencyChangedEvent evt)
    {
        if (coinText != null) coinText.text = evt.Balance.ToString();
    }

    /// <summary>Animates the panel out (UIPanelTween, if it has one), then clears the drawn map.
    /// The clean-up is skipped if the map was shown again before the exit finished.</summary>
    private void HidePanel()
    {
        if (mapPanel == null || !mapPanel.activeSelf) { Clear(); return; }
        KillTweens();
        int version = ++hideVersion;
        UIAnim.SetActive(mapPanel, false, () => { if (version == hideVersion) Clear(); });
    }

    private void Update()
    {
        if (spotlightMat == null && pinMat == null) return;
        float t = Time.unscaledTime;
        Shader.SetGlobalFloat(MarkerTimeId, t);

        // Bouncing-ball bob while resting on a node (travel/intro tweens own the position otherwise).
        if (marker != null && pinMat != null && !isTraveling && (introTween == null || !introTween.IsActive()))
            marker.anchoredPosition = pinRest + Vector2.up * (pinBobHeight * Mathf.Abs(Mathf.Sin(t * pinBobSpeed)));
    }

    private void KillTweens()
    {
        burstTween?.Kill();
        introTween?.Kill();
        burstTween = introTween = null;
        pulseTween?.Kill();
        travelTween?.Kill();
        delayTween?.Kill();
        revealSeq?.Kill();
        fadeSeq?.Kill();
        pulseTween = travelTween = delayTween = null;
        revealSeq = fadeSeq = null;
        isTraveling = false;
        isRevealing = false;
    }

    private void Clear()
    {
        KillTweens();
        foreach (var go in spawned)
            if (go != null) Destroy(go);
        spawned.Clear();
        views.Clear();
        nodePositions.Clear();
        choicePaths.Clear();
        choiceIds.Clear();
        mapRoot = null;
        marker = null;
        markerImage = null;
        spotlight = null;
        if (spotlightMat != null) Destroy(spotlightMat);
        if (pinMat != null) Destroy(pinMat);
        spotlightMat = pinMat = null;
        Shader.SetGlobalFloat(MarkerEnergyId, 0f);
        Shader.SetGlobalFloat(MarkerBurstId, 0f);
        currentId = -1;
    }

    // ---------- Drawing ----------

    private void Rebuild(MapNode previous, MapNode current, MapNode[] choices)
    {
        Clear();
        if (scrollRect == null || scrollRect.content == null || nodePrefab == null || current == null) return;

        // Content: bottom-anchored, full width, at least as tall as the view. The three rows are
        // centred vertically inside it.
        var content = scrollRect.content;
        Canvas.ForceUpdateCanvases();
        var viewRect = ((RectTransform)scrollRect.transform).rect;
        float viewHeight = viewRect.height;
        float rowSpacing = layerSpacing, colSpacing = branchSpacing;
        if (fillAvailableSpace)
        {
            rowSpacing = Mathf.Max(layerSpacing, (viewHeight - edgePadding * 2f) * 0.5f * verticalFill);
            if (choices.Length > 1)
                colSpacing = Mathf.Clamp((viewRect.width - sidePadding * 2f) / (choices.Length - 1), branchSpacing,
                    Mathf.Max(branchSpacing, maxBranchSpacing));
        }
        float neededHeight = edgePadding * 2f + rowSpacing * 2f;
        float contentHeight = Mathf.Max(neededHeight, viewHeight);
        scrollRect.horizontal = false;
        scrollRect.vertical = contentHeight > viewHeight + 1f;
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(1f, 0f);
        content.pivot = new Vector2(0.5f, 0f);
        content.sizeDelta = new Vector2(0f, contentHeight);
        content.anchoredPosition = Vector2.zero;

        // Everything is drawn under one root so the whole map can drift without fighting the ScrollRect.
        var rootGo = new GameObject("MapRoot", typeof(RectTransform));
        spawned.Add(rootGo);
        rootGo.transform.SetParent(content, false);
        mapRoot = (RectTransform)rootGo.transform;
        mapRoot.anchorMin = Vector2.zero;
        mapRoot.anchorMax = Vector2.one;
        mapRoot.offsetMin = mapRoot.offsetMax = Vector2.zero;

        // Current row sits about a third of the way up (not centred), so there's more room for the road ahead.
        float centredY = contentHeight * 0.5f;
        float currentY = Mathf.Min(centredY, Mathf.Max(contentHeight * currentRowHeight, minPreviousRowY + 60f));
        float previousY = Mathf.Max(minPreviousRowY, currentY - rowSpacing);
        float choicesY = Mathf.Min(currentY + rowSpacing, contentHeight - edgePadding * 0.5f);
        float RowY(int row) => row == 0 ? previousY : row == 1 ? currentY : choicesY;

        // Positions: previous (row 0), current (row 1), choices spread across row 2.
        if (previous != null) nodePositions[previous.id] = Jittered(previous.id, 0f, RowY(0));
        nodePositions[current.id] = Jittered(current.id, 0f, RowY(1));
        for (int i = 0; i < choices.Length; i++)
        {
            float x = (i - (choices.Length - 1) * 0.5f) * colSpacing;
            nodePositions[choices[i].id] = Jittered(choices[i].id, x, RowY(2));
            choiceIds.Add(choices[i].id);
        }

        // Paths first so nodes draw on top of them.
        if (previous != null)
            DrawPath(mapRoot, nodePositions[previous.id], nodePositions[current.id], pathTraveled);
        foreach (var c in choices)
            choicePaths[c.id] = DrawPath(mapRoot, nodePositions[current.id], nodePositions[c.id], pathReachable);

        // Casino spotlight goes in after the paths but before the nodes, so it glows behind them.
        if (UseCasinoMarker) CreateSpotlight(mapRoot, nodePositions[current.id]);

        // Nodes.
        if (previous != null) CreateNode(previous, NodeState.Visited);
        CreateNode(current, NodeState.Current);
        foreach (var c in choices) CreateNode(c, NodeState.Choice);

        // Position marker on the current node, drawn above everything else.
        currentId = current.id;
        if (pinMat == null && spotlightMat != null)
        {
            pinRest = PinRestPosition(current.id);
            CreatePin(mapRoot, pinRest);
        }
        else
        {
            CreateMarker(mapRoot, nodePositions[current.id] + markerOffset);
        }
        StartPulse(current.id);

        PlayReveal();
        PlayMarkerIntro();
    }

    private Vector2 Jittered(int nodeId, float x, float y)
    {
        var rng = new System.Random(nodeId * 7919 + 13);
        float jx = ((float)rng.NextDouble() * 2f - 1f) * positionJitter.x;
        float jy = ((float)rng.NextDouble() * 2f - 1f) * positionJitter.y;
        return new Vector2(x + jx, y + jy);
    }

    private enum NodeState { Visited, Current, Choice }

    private void CreateNode(MapNode n, NodeState state)
    {
        var button = Instantiate(nodePrefab, mapRoot);
        spawned.Add(button.gameObject);

        var rt = (RectTransform)button.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = nodePositions[n.id];

        var group = button.GetComponent<CanvasGroup>();
        if (group == null) group = button.gameObject.AddComponent<CanvasGroup>();
        group.alpha = 1f;

        var graphic = button.targetGraphic as Image;
        Color baseColor = ColorFor(n.type);
        if (graphic != null)
        {
            var sprite = SpriteFor(n.type);
            if (sprite != null) graphic.sprite = sprite;
            graphic.color = state == NodeState.Visited ? baseColor * visitedTint : baseColor;
        }

        rt.localScale = Vector3.one * (state == NodeState.Current ? currentScale
                                     : state == NodeState.Choice ? reachableScale : 1f);

        var label = button.GetComponentInChildren<TMP_Text>();
        if (label != null) label.text = LabelFor(n);

        views[n.id] = new NodeView { rt = rt, button = button, graphic = graphic, group = group, baseColor = baseColor };

        button.onClick.RemoveAllListeners();
        if (state == NodeState.Choice)
        {
            int id = n.id; // capture per-button, not the loop variable
            button.onClick.AddListener(() => OnNodeClicked(id));
        }
        // Choices stay unclickable until the reveal finishes. A disabled Button never applies its
        // disabled tint over the colours chosen above.
        button.enabled = false;
    }

    private Image DrawPath(RectTransform parent, Vector2 from, Vector2 to, Color color)
    {
        var go = new GameObject("Path", typeof(RectTransform), typeof(Image));
        spawned.Add(go);
        go.transform.SetParent(parent, false);

        var image = go.GetComponent<Image>();
        image.color = color;
        image.raycastTarget = false;
        if (pathMaterial != null) image.material = pathMaterial;
        if (pathSprite != null)
        {
            image.sprite = pathSprite;
            image.type = Image.Type.Tiled; // repeats along the path, so a growing path reveals dot after dot
            image.pixelsPerUnitMultiplier = pathSpriteScale;
        }

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0f, 0.5f); // rotate around the start point
        Vector2 delta = to - from;
        rt.sizeDelta = new Vector2(delta.magnitude, pathWidth);
        rt.anchoredPosition = from;
        rt.localRotation = Quaternion.Euler(0f, 0f, Mathf.Atan2(delta.y, delta.x) * Mathf.Rad2Deg);
        return image;
    }

    private void CreateMarker(RectTransform parent, Vector2 position)
    {
        var go = new GameObject("PositionMarker", typeof(RectTransform), typeof(Image));
        spawned.Add(go);
        go.transform.SetParent(parent, false);

        markerImage = go.GetComponent<Image>();
        markerImage.sprite = markerSprite;
        markerImage.color = markerColor;
        markerImage.raycastTarget = false; // never block clicks on the nodes underneath

        marker = (RectTransform)go.transform;
        marker.anchorMin = marker.anchorMax = new Vector2(0.5f, 0f);
        marker.pivot = new Vector2(0.5f, 0.5f);
        marker.sizeDelta = markerSize;
        marker.anchoredPosition = position;
        marker.localScale = Vector3.one;
    }

    // ---------- Casino marker ----------

    private Material GetCasinoMarkerMaterial()
    {
        if (casinoMarkerMaterial != null) return casinoMarkerMaterial;
        if (!defaultCasinoMarkerLookedUp)
        {
            defaultCasinoMarkerLookedUp = true;
            defaultCasinoMarkerMaterial = Resources.Load<Material>("MapMarker");
            if (defaultCasinoMarkerMaterial == null)
            {
                var shader = Shader.Find("Match3/UI/MapMarker");
                if (shader != null) defaultCasinoMarkerMaterial = new Material(shader) { name = "MapMarker (runtime)" };
            }
            if (defaultCasinoMarkerMaterial == null)
                Debug.LogWarning("[MapScreenUI] MapMarker material/shader not found (expected Resources/MapMarker.mat) - using the plain marker.");
        }
        return defaultCasinoMarkerMaterial;
    }

    private Vector2 NodeSize => nodePrefab != null ? ((RectTransform)nodePrefab.transform).rect.size : new Vector2(100f, 100f);

    /// <summary>Where the pin rests above a node: its tip (0.86 of the half-height below the pin's
    /// centre - see Pin() in the shader) sits pinGap above the top of the (current-scaled) node.</summary>
    private Vector2 PinRestPosition(int nodeId)
    {
        float nodeTop = NodeSize.y * 0.5f * currentScale;
        return nodePositions[nodeId] + markerOffset + Vector2.up * (nodeTop + pinGap + pinSize.y * 0.5f * 0.86f);
    }

    private Image CreateMarkerImage(string name, RectTransform parent, Vector2 position, Vector2 size, float mode, out Material instance)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        spawned.Add(go);
        go.transform.SetParent(parent, false);

        instance = new Material(GetCasinoMarkerMaterial()) { name = name + " (instance)" };
        instance.SetFloat(MarkerModeId, mode);
        Shader.SetGlobalFloat(MarkerTimeId, Time.unscaledTime);

        var image = go.GetComponent<Image>();
        image.material = instance;
        image.color = Color.white;
        image.raycastTarget = false;

        var rt = (RectTransform)go.transform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = size;
        rt.anchoredPosition = position;
        rt.localScale = Vector3.one;
        return image;
    }

    private void CreateSpotlight(RectTransform parent, Vector2 position)
    {
        float d = Mathf.Max(NodeSize.x, NodeSize.y) * currentScale * spotlightScale;
        var image = CreateMarkerImage("PositionSpotlight", parent, position, new Vector2(d, d), 0f, out spotlightMat);
        spotlight = image.rectTransform;
    }

    private void CreatePin(RectTransform parent, Vector2 position)
    {
        markerImage = CreateMarkerImage("PositionPin", parent, position, pinSize, 1f, out pinMat);
        marker = markerImage.rectTransform;
    }

    /// <summary>Map opens: spotlight pops in with a burst, pin drops onto the node and bounces.</summary>
    private void PlayMarkerIntro()
    {
        if (spotlight == null || marker == null || pinMat == null) return;
        introTween?.Kill();

        var spot = spotlight;
        var pin = marker;
        Vector2 rest = pinRest;
        spot.localScale = Vector3.zero;
        pin.anchoredPosition = rest + Vector2.up * pinDropHeight;

        var seq = DOTween.Sequence().SetUpdate(true);
        seq.Insert(0f, DOVirtual.Float(0f, 1f, 0.45f, k => { if (spot != null) spot.localScale = Vector3.one * k; }).SetEase(Ease.OutBack));
        seq.Insert(0.05f, DOVirtual.Float(0f, 1f, pinDropDuration,
                k => { if (pin != null) pin.anchoredPosition = rest + Vector2.up * (pinDropHeight * (1f - k)); })
            .SetEase(Ease.OutBounce));
        introTween = seq;
        PlayBurst();
    }

    private void PlayBurst()
    {
        if (spotlightMat == null) return;
        burstTween?.Kill();
        burstTween = DOVirtual.Float(1f, 0f, arrivalBurstDuration, v => Shader.SetGlobalFloat(MarkerBurstId, v))
            .SetEase(Ease.OutCubic)
            .SetUpdate(true);
    }

    /// <summary>Pin lands: quick squash-and-stretch, plus the spotlight burst.</summary>
    private void PlayArrivalImpact()
    {
        PlayBurst();
        if (marker == null) return;
        var pin = marker;
        introTween?.Kill();
        introTween = DOVirtual.Float(0f, 1f, 0.4f, k =>
            {
                if (pin == null) return;
                float s = Mathf.Sin(k * Mathf.PI * 2.5f) * (1f - k) * 0.28f; // decaying wobble
                pin.localScale = new Vector3(1f + s, 1f - s, 1f);
            })
            .SetUpdate(true)
            .OnComplete(() => { if (pin != null) pin.localScale = Vector3.one; });
    }

    // ---------- Reveal ----------

    /// <summary>Map drifts forward, then each new choice's path grows out of the current node and the
    /// node pops in at its end. Choices become clickable when it's all done.</summary>
    private void PlayReveal()
    {
        isRevealing = true;
        var seq = DOTween.Sequence().SetUpdate(true);

        if (mapRoot != null && openDriftDistance != 0f)
        {
            var root = mapRoot;
            root.anchoredPosition = new Vector2(0f, -openDriftDistance);
            seq.Insert(0f, DOVirtual.Float(-openDriftDistance, 0f, openDriftDuration,
                    y => { if (root != null) root.anchoredPosition = new Vector2(0f, y); })
                .SetEase(Ease.OutCubic));
        }

        float t = revealDelay;
        foreach (int id in choiceIds)
        {
            if (choicePaths.TryGetValue(id, out var path))
            {
                var prt = path.rectTransform;
                float length = prt.sizeDelta.x;
                prt.sizeDelta = new Vector2(0f, pathWidth);
                seq.Insert(t, DOVirtual.Float(0f, length, pathGrowDuration,
                        l => { if (prt != null) prt.sizeDelta = new Vector2(l, pathWidth); })
                    .SetEase(Ease.OutQuad));
            }

            if (views.TryGetValue(id, out var v))
            {
                v.rt.localScale = Vector3.zero;
                v.group.alpha = 0f;
                float popAt = t + pathGrowDuration * 0.75f;
                seq.Insert(popAt, DOVirtual.Float(0f, 1f, nodePopDuration, k =>
                    {
                        if (v.rt == null) return;
                        v.rt.localScale = Vector3.one * (reachableScale * DOVirtual.EasedValue(0f, 1f, k, Ease.OutBack));
                        v.group.alpha = Mathf.Clamp01(k * 2f);
                    }));
            }

            t += revealStagger;
        }

        seq.OnComplete(FinishReveal);
        revealSeq = seq;
    }

    private void FinishReveal()
    {
        isRevealing = false;
        revealSeq = null;
        if (mapRoot != null) mapRoot.anchoredPosition = Vector2.zero;
        foreach (int id in choiceIds)
        {
            if (!views.TryGetValue(id, out var v)) continue;
            v.rt.localScale = Vector3.one * reachableScale;
            v.group.alpha = 1f;
            v.button.enabled = true;
        }
    }

    // ---------- Pulse / travel ----------

    /// <summary>Pulses the marker's scale + colour and the active node's scale until killed.</summary>
    private void StartPulse(int nodeId)
    {
        pulseTween?.Kill();
        views.TryGetValue(nodeId, out var view);
        float nodeBase = currentScale;

        bool casino = pinMat != null; // casino pin bobs in Update instead of scale/colour pulsing
        pulseTween = DOVirtual.Float(0f, 1f, pulseDuration, v =>
            {
                if (marker != null && !casino)
                {
                    marker.localScale = Vector3.one * Mathf.Lerp(1f, markerPulseScale, v);
                    markerImage.color = Color.Lerp(markerColor, markerPulseColor, v);
                }
                if (view != null && view.rt != null)
                    view.rt.localScale = Vector3.one * (nodeBase * Mathf.Lerp(1f, nodePulseScale, v));
            })
            .SetEase(Ease.InOutSine)
            .SetLoops(-1, LoopType.Yoyo)
            .SetUpdate(true);
    }

    private void StopPulseAndReset()
    {
        pulseTween?.Kill();
        pulseTween = null;
        if (marker != null)
        {
            marker.localScale = Vector3.one;
            markerImage.color = pinMat != null ? Color.white : markerColor;
        }
        if (views.TryGetValue(currentId, out var view) && view.rt != null)
            view.rt.localScale = Vector3.one * currentScale;
    }

    private void OnNodeClicked(int targetId)
    {
        if (isTraveling || isRevealing) return;
        if (marker == null || !nodePositions.ContainsKey(targetId) || !views.ContainsKey(targetId))
        {
            // No marker to animate (shouldn't happen) - just enter the node directly.
            MapManager.Instance?.SelectNode(targetId);
            return;
        }

        isTraveling = true;
        foreach (var v in views.Values) v.button.enabled = false; // one click only

        // The node we're leaving stops being "active" and reads as visited.
        StopPulseAndReset();
        if (views.TryGetValue(currentId, out var from))
        {
            from.rt.localScale = Vector3.one;
            if (from.graphic != null) from.graphic.color = from.baseColor * visitedTint;
        }

        FadeOutUnchosen(targetId);
        if (choicePaths.TryGetValue(targetId, out var chosenPath)) chosenPath.color = pathTraveled;

        bool casino = pinMat != null;
        Vector2 a = marker.anchoredPosition;
        Vector2 b = casino ? PinRestPosition(targetId) : nodePositions[targetId] + markerOffset;
        Vector2 spotA = spotlight != null ? spotlight.anchoredPosition : Vector2.zero;
        Vector2 spotB = nodePositions[targetId];
        bool hasSpot = spotlightMat != null;
        if (casino) introTween?.Kill();

        travelTween = DOVirtual.Float(0f, 1f, travelDuration, t =>
            {
                if (marker == null) return;
                float arc = Mathf.Sin(t * Mathf.PI);
                marker.anchoredPosition = Vector2.Lerp(a, b, t) + (casino ? Vector2.up * (pinHopHeight * arc) : Vector2.zero);
                marker.localScale = Vector3.one * (1f + travelSwell * arc);
                if (spotlight != null) spotlight.anchoredPosition = Vector2.Lerp(spotA, spotB, t);
                if (hasSpot) Shader.SetGlobalFloat(MarkerEnergyId, arc); // rays/bulbs spin up mid-flight
            })
            .SetEase(Ease.InOutSine)
            .SetUpdate(true)
            .OnComplete(() => OnArrived(targetId));
    }

    /// <summary>The choices (and their paths) you didn't pick shrink and fade away.</summary>
    private void FadeOutUnchosen(int chosenId)
    {
        fadeSeq?.Kill();
        var seq = DOTween.Sequence().SetUpdate(true);
        foreach (int id in choiceIds)
        {
            if (id == chosenId) continue;
            views.TryGetValue(id, out var v);
            choicePaths.TryGetValue(id, out var path);
            Color pathStart = path != null ? path.color : Color.clear;
            float startScale = v != null && v.rt != null ? v.rt.localScale.x : 1f;

            seq.Insert(0f, DOVirtual.Float(0f, 1f, unchosenFadeDuration, k =>
                {
                    if (v != null && v.rt != null)
                    {
                        v.group.alpha = 1f - k;
                        v.rt.localScale = Vector3.one * Mathf.Lerp(startScale, startScale * 0.7f, k);
                    }
                    if (path != null)
                        path.color = new Color(pathStart.r, pathStart.g, pathStart.b, pathStart.a * (1f - k));
                })
                .SetEase(Ease.InQuad));
        }
        fadeSeq = seq;
    }

    private void OnArrived(int targetId)
    {
        // The destination becomes the active node - highlighted and pulsing.
        currentId = targetId;
        if (views.TryGetValue(targetId, out var view))
        {
            view.rt.localScale = Vector3.one * currentScale;
            if (view.graphic != null) view.graphic.color = view.baseColor;
        }
        StartPulse(targetId);
        if (pinMat != null)
        {
            pinRest = PinRestPosition(targetId);
            if (marker != null) { marker.anchoredPosition = pinRest; marker.localScale = Vector3.one; }
            Shader.SetGlobalFloat(MarkerEnergyId, 0f);
            PlayArrivalImpact();
        }

        // Hold for a beat on the new node, then actually enter it (stage start / shop open).
        delayTween = DOVirtual.DelayedCall(arriveDelay, () =>
        {
            isTraveling = false;
            if (MapManager.Instance != null) MapManager.Instance.SelectNode(targetId);
        }).SetUpdate(true);
    }

    // ---------- Labels / colours ----------

    private string LabelFor(MapNode node)
    {
        switch (node.type)
        {
            case MapNodeType.Shop: return shopLabel;
            case MapNodeType.Boss: return bossLabel;
            default:
                string label = node.compact ? compactPrefix + stageLabel : stageLabel;
                return node.shapePresetIndex >= 0 ? label + shapedSuffix : label;
        }
    }

    private Color ColorFor(MapNodeType type)
    {
        switch (type)
        {
            case MapNodeType.Shop: return shopColor;
            case MapNodeType.Boss: return bossColor;
            default: return stageColor;
        }
    }

    private Sprite SpriteFor(MapNodeType type)
    {
        switch (type)
        {
            case MapNodeType.Shop: return shopSprite;
            case MapNodeType.Boss: return bossSprite;
            default: return stageSprite;
        }
    }
}
