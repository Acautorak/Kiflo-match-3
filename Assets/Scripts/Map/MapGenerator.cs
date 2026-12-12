using System.Collections.Generic;

/// <summary>
/// Endless, step-by-step map generation. Nothing is generated ahead of time: the run starts with a
/// single root node, and a node's choices are rolled only when the player comes back to the map
/// after finishing it (see MapManager.EnsureChoices).
///
/// Deterministic: the choices for a node depend only on the run seed, the node's id and its layer,
/// so the same run seed walked down the same path gives the same map. Uses System.Random on its own
/// stream so it never disturbs RunRandom's stage/powerup streams.
/// </summary>
public static class MapGenerator
{
    /// <summary>Adds the run's first node (layer 0, a plain stage, already visited) and returns it.</summary>
    public static MapNode CreateRoot(RunMap map)
    {
        var root = new MapNode { id = map.AllocateId(), layer = 0, type = MapNodeType.Stage, visited = true };
        map.nodes.Add(root);
        return root;
    }

    /// <summary>Rolls `parent`'s next choices, adds them to the map, links them, and returns them.
    /// `layoutPool` is StageGenerationConfig.shapeTemplates - special layout Stage nodes store the
    /// index of the layout they picked (full-rectangle and weight-0 entries are never picked).</summary>
    public static List<MapNode> GenerateChoices(RunMap map, MapNode parent, MapGenerationConfig config,
        ShapeTemplate[] layoutPool, ShapeTemplate[] compactLayoutPool = null)
    {
        int layer = parent.layer + 1;
        var rng = new System.Random(Hash(map.seed, parent.id, layer));

        int minChoices = config != null ? System.Math.Max(1, config.minChoices) : 1;
        int maxChoices = config != null ? System.Math.Max(config.maxChoices, minChoices) : 3;
        int bossInterval = config != null ? config.bossInterval : 7;
        bool shopBeforeBoss = config == null || config.shopBeforeBoss;
        float stageW = config != null ? config.stageWeight : 6f;
        float shopW = config != null ? config.shopWeight : 2f;
        int firstShopLayer = config != null ? config.firstShopLayer : 2;
        float shapedChance = config != null ? config.shapedStageChance : 0f;
        int firstShapedLayer = config != null ? config.firstShapedLayer : 1;
        float compactChance = config != null ? config.compactStageChance : 0f;
        int firstCompactLayer = config != null ? config.firstCompactLayer : 2;

        var choices = new List<MapNode>();
        MapNode Add(MapNodeType type)
        {
            var n = new MapNode { id = map.AllocateId(), layer = layer, type = type };
            map.nodes.Add(n);
            choices.Add(n);
            return n;
        }

        bool isBossLayer = bossInterval > 0 && layer % bossInterval == 0;
        if (isBossLayer)
        {
            Add(MapNodeType.Boss);
        }
        else
        {
            bool parentIsShop = parent.type == MapNodeType.Shop;
            bool forceShop = shopBeforeBoss && bossInterval > 0 && !parentIsShop
                             && (layer + 1) % bossInterval == 0;

            int count = rng.Next(minChoices, maxChoices + 1);
            if (forceShop && count < 2) count = 2; // the shop must be an option, not the only way on

            bool shopAllowed = layer >= firstShopLayer && !parentIsShop && shopW > 0f;
            bool hasShop = false;
            for (int i = 0; i < count; i++)
            {
                // At most one shop per set of choices, and never back-to-back shops.
                bool canShop = shopAllowed && !hasShop;
                float total = stageW + (canShop ? shopW : 0f);
                bool isShop = canShop && total > 0f && rng.NextDouble() * total >= stageW;
                hasShop |= isShop;
                Add(isShop ? MapNodeType.Shop : MapNodeType.Stage);
            }

            // Never force the player through a shop: if the only choice rolled a shop, make it a stage.
            if (count == 1 && hasShop)
            {
                choices[0].type = MapNodeType.Stage;
                hasShop = false;
            }

            if (forceShop && !hasShop)
                choices[rng.Next(count)].type = MapNodeType.Shop;

            if (layer >= firstCompactLayer)
                foreach (var node in choices)
                    if (node.type == MapNodeType.Stage && rng.NextDouble() < compactChance)
                        node.compact = true;

            if (layer >= firstShapedLayer)
                foreach (var node in choices)
                    if (node.type == MapNodeType.Stage && rng.NextDouble() < shapedChance)
                        node.shapePresetIndex = PickLayout(node.compact ? compactLayoutPool : layoutPool, rng);
        }

        var ids = new int[choices.Count];
        for (int i = 0; i < choices.Count; i++) ids[i] = choices[i].id;
        parent.nextIds = ids;
        return choices;
    }

    /// <summary>True for pool entries a special layout level can use: has holes, weight above 0.</summary>
    public static bool IsUsableLayout(ShapeTemplate t) =>
        t != null && t.weight > 0f && t.shape != null && !t.shape.IsEmpty
        && !ProceduralStageGenerator.IsFullRectangle(t.shape);

    /// <summary>Weighted pick of a usable layout's index in the pool, or -1 if there are none.</summary>
    private static int PickLayout(ShapeTemplate[] pool, System.Random rng)
    {
        if (pool == null) return -1;
        float total = 0f;
        foreach (var t in pool) if (IsUsableLayout(t)) total += t.weight;
        if (total <= 0f) return -1;

        double roll = rng.NextDouble() * total;
        int last = -1;
        for (int i = 0; i < pool.Length; i++)
        {
            if (!IsUsableLayout(pool[i])) continue;
            last = i;
            roll -= pool[i].weight;
            if (roll < 0) return i;
        }
        return last;
    }

    private static int Hash(int seed, int nodeId, int layer)
    {
        unchecked
        {
            int h = seed ^ 0x5F3759DF;
            h = h * 486187739 + nodeId;
            h = h * 486187739 + layer;
            return h;
        }
    }
}
