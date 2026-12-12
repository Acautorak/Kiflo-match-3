using System.Collections;
using UnityEngine;

/// <summary>
/// Owns the endless run map and drives "what happens after a stage clears": it offers the next map
/// nodes. Picking a Stage/Boss node starts that stage (optionally on a preset board shape); picking a
/// Shop opens ShopManager, and closing the shop offers the next nodes again.
///
/// The map is endless and generated one step at a time: a node's next choices are only rolled when
/// the player comes back to the map after finishing it (EnsureChoices). Only the previous node, the
/// current node and its choices are kept - older nodes are pruned as the player moves on.
///
/// UI contract: listen for MapChoicesOfferedEvent, show the choices, call SelectNode(id).
/// The map is saved in its own file (match3_map.json) so BoardSaveData needn't change.
/// </summary>
public class MapManager : MonoBehaviour
{
    public static MapManager Instance { get; private set; }

    private const string FileName = "match3_map.json";

    [SerializeField] private StageManager stageManager;
    [SerializeField] private MapGenerationConfig config;

    private RunMap map;

    public RunMap Map => map;
    public MapGenerationConfig Config => config;
    public MapNode CurrentNode => map != null ? map.Get(map.currentNodeId) : null;
    /// <summary>The node the player came from to reach CurrentNode (null on the run's first node).</summary>
    public MapNode PreviousNode => map != null ? map.FindPrevious(map.currentNodeId) : null;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Debug.LogWarning($"[MapManager] Duplicate on '{name}' - '{Instance.name}' already holds Instance.");
            return;
        }
        Instance = this;
        if (stageManager == null) stageManager = FindAnyObjectByType<StageManager>();
    }

    private void OnEnable()
    {
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Unsubscribe<ShopClosedEvent>(HandleShopClosed);
        EventBus.Subscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Subscribe<ShopClosedEvent>(HandleShopClosed);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<StageCompletedEvent>(HandleStageCompleted);
        EventBus.Unsubscribe<ShopClosedEvent>(HandleShopClosed);
    }

    /// <summary>When resuming a save taken between stages (cleared, waiting on the next pick), the
    /// choices have to be re-offered - nothing else will. Waits a frame so StageManager/Board have
    /// finished restoring.</summary>
    private IEnumerator Start()
    {
        yield return null;
        if (map != null && stageManager != null && stageManager.IsAwaitingPowerupSelection)
            PresentChoices();
    }

    /// <summary>Loads the saved map if it belongs to this run seed, otherwise starts a new one.</summary>
    public void EnsureMap(int seed)
    {
        if (map != null && map.seed == seed) return;

        var saved = MetaSaveSystem.Load<RunMap>(FileName);
        if (saved != null && saved.seed == seed && saved.nodes != null && saved.Get(saved.currentNodeId) != null)
        {
            map = saved;
            PruneAround(CurrentNode); // older saves held the whole fixed map - trim it to the window
            SaveMap();
            EventBus.Publish(new MapGeneratedEvent(map));
            return;
        }
        GenerateNewMap(seed);
    }

    /// <summary>Starts a fresh endless map: just the root node, which is the run's first stage.</summary>
    public void GenerateNewMap(int seed)
    {
        map = new RunMap { seed = seed };
        var root = MapGenerator.CreateRoot(map);
        map.currentNodeId = root.id;
        SaveMap();
        EventBus.Publish(new NewRunStartedEvent(seed));
        EventBus.Publish(new MapGeneratedEvent(map));
    }

    /// <summary>The special layout the CURRENT node uses, fitted to the board, or false for a normal
    /// full-rectangle level. Used by StageManager when resuming a save mid-stage.</summary>
    public bool TryGetCurrentStageShape(out BoardShapeData shape)
    {
        shape = ResolveShape(CurrentNode);
        return shape != null;
    }

    public MapNode[] GetChoices()
    {
        var current = CurrentNode;
        if (current == null || current.nextIds == null) return System.Array.Empty<MapNode>();

        var list = new System.Collections.Generic.List<MapNode>();
        foreach (int id in current.nextIds)
        {
            var n = map.Get(id);
            if (n != null) list.Add(n);
        }
        return list.ToArray();
    }

    /// <summary>Rolls the current node's next choices if it doesn't have any yet. Called when the
    /// player comes back to the map, so new nodes appear right as the map opens.</summary>
    public void EnsureChoices()
    {
        var current = CurrentNode;
        if (current == null) return;
        if (GetChoices().Length > 0) return;

        MapGenerator.GenerateChoices(map, current, config, LayoutPool, CompactLayoutPool);
        SaveMap();
    }

    public void PresentChoices()
    {
        if (map == null) return;
        EnsureChoices();
        var choices = GetChoices();
        if (choices.Length == 0)
        {
            Debug.LogWarning("[MapManager] No choices could be generated for the current node.");
            return;
        }
        EventBus.Publish(new MapChoicesOfferedEvent(choices));
    }

    /// <summary>Called by the map UI when the player picks one of the offered nodes.</summary>
    public void SelectNode(int nodeId)
    {
        var node = map != null ? map.Get(nodeId) : null;
        if (node == null) return;

        bool offered = false;
        foreach (var c in GetChoices()) if (c.id == nodeId) offered = true;
        if (!offered)
        {
            Debug.LogWarning($"[MapManager] Node {nodeId} isn't reachable from the current node.");
            return;
        }

        map.currentNodeId = node.id;
        node.visited = true;
        PruneAround(node);
        SaveMap();
        EventBus.Publish(new MapNodeEnteredEvent(node));

        switch (node.type)
        {
            case MapNodeType.Shop:
                if (ShopManager.Instance != null)
                    ShopManager.Instance.Open(node.id, stageManager != null ? stageManager.CurrentStageIndex : 0);
                else
                {
                    Debug.LogWarning("[MapManager] No ShopManager in the scene - skipping the shop.");
                    PresentChoices();
                }
                break;

            default: // Stage, Boss
                if (stageManager != null)
                    stageManager.AdvanceToNextStage(ResolveShape(node));
                break;
        }
    }

    /// <summary>Keeps only the window the map screen shows: the previous node, `current`, and
    /// `current`'s choices. The previous node is re-linked to `current` alone so the choices that
    /// weren't taken don't linger.</summary>
    private void PruneAround(MapNode current)
    {
        if (map == null || current == null) return;

        var previous = map.FindPrevious(current.id);
        if (previous != null) previous.nextIds = new[] { current.id };

        var keep = new System.Collections.Generic.HashSet<int> { current.id };
        if (previous != null) keep.Add(previous.id);
        if (current.nextIds != null) foreach (int id in current.nextIds) keep.Add(id);

        map.nodes.RemoveAll(n => !keep.Contains(n.id));
    }

    /// <summary>The special layout pool - lives in StageGenerationConfig (Special Layouts).</summary>
    private ShapeTemplate[] LayoutPool =>
        stageManager != null && stageManager.GenerationConfig != null ? stageManager.GenerationConfig.shapeTemplates : null;

    /// <summary>Layouts for small boards - StageGenerationConfig (Special Layouts - small boards).</summary>
    private ShapeTemplate[] CompactLayoutPool =>
        stageManager != null && stageManager.GenerationConfig != null ? stageManager.GenerationConfig.compactShapeTemplates : null;

    /// <summary>A special layout node's layout, fitted to the board. Null = normal full rectangle.</summary>
    private BoardShapeData ResolveShape(MapNode node)
    {
        if (node == null || node.type != MapNodeType.Stage || stageManager == null) return null;

        if (node.compact)
        {
            var cpool = CompactLayoutPool;
            int ci = node.shapePresetIndex;
            var layout = cpool != null && ci >= 0 && ci < cpool.Length && MapGenerator.IsUsableLayout(cpool[ci]) ? cpool[ci].shape : null;
            var size = config != null ? config.compactBoardSize : new Vector2Int(6, 8);
            return stageManager.FitCompactShape(layout, size);
        }

        var pool = LayoutPool;
        int i = node.shapePresetIndex;
        if (pool == null || i < 0 || i >= pool.Length || !MapGenerator.IsUsableLayout(pool[i])) return null;
        return stageManager.FitShapeToBoard(pool[i].shape);
    }

    private void HandleStageCompleted(StageCompletedEvent evt) => PresentChoices();
    private void HandleShopClosed(ShopClosedEvent evt) => PresentChoices();

    private void SaveMap()
    {
        if (map != null) MetaSaveSystem.Save(FileName, map);
    }
}
