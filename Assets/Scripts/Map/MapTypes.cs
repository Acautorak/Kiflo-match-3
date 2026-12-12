using System;
using System.Collections.Generic;

public enum MapNodeType
{
    Stage,
    Shop,
    Boss
}

/// <summary>One node on the run map. Plain serializable data so the whole RunMap saves via JsonUtility.</summary>
[Serializable]
public class MapNode
{
    public int id;
    /// <summary>Depth along the endless path: the run's first node is layer 0, its choices layer 1, etc.</summary>
    public int layer;
    public MapNodeType type;
    /// <summary>Special layout levels: index into StageGenerationConfig.shapeTemplates (the layout pool).
    /// -1 = a normal full-rectangle level. Only meaningful for Stage nodes.</summary>
    public int shapePresetIndex = -1;
    /// <summary>Small-board stage (MapGenerationConfig.compactBoardSize, 6x8 by default). With a
    /// shapePresetIndex, that indexes StageGenerationConfig.compactShapeTemplates instead.</summary>
    public bool compact;
    /// <summary>IDs of the nodes reachable from this one. Empty until the player comes back to the map
    /// after finishing this node - see MapManager.EnsureChoices.</summary>
    public int[] nextIds = Array.Empty<int>();
    public bool visited;
}

/// <summary>
/// The endless run map. Only a small window is ever stored: the node you came from, the node you're
/// on, and (once generated) its next choices. Everything older is pruned as you move on.
/// </summary>
[Serializable]
public class RunMap
{
    public int seed;
    public int currentNodeId = -1;
    /// <summary>Next id to hand out. Ids are never reused within a run.</summary>
    public int nextId;
    public List<MapNode> nodes = new List<MapNode>();

    public MapNode Get(int id)
    {
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i].id == id) return nodes[i];
        return null;
    }

    public int AllocateId()
    {
        // Older saves (the fixed-size map) have no nextId - start after the highest existing id.
        for (int i = 0; i < nodes.Count; i++)
            if (nodes[i].id >= nextId) nextId = nodes[i].id + 1;
        return nextId++;
    }

    /// <summary>The visited node that leads into `id` (the "previous" node on the path), or null.</summary>
    public MapNode FindPrevious(int id)
    {
        for (int i = 0; i < nodes.Count; i++)
        {
            var n = nodes[i];
            if (!n.visited || n.id == id || n.nextIds == null) continue;
            for (int j = 0; j < n.nextIds.Length; j++)
                if (n.nextIds[j] == id) return n;
        }
        return null;
    }
}
