using UnityEngine;

/// <summary>
/// Designer-facing knobs for the endless run map. Create via
/// Assets > Create > Match3 > Roguelike > Map Generation Config.
///
/// The map is generated one step at a time: each time you come back to the map after finishing a
/// node, that node's next choices are rolled (between minChoices and maxChoices of them). Every
/// bossInterval-th layer is a single, forced Boss node.
/// </summary>
[CreateAssetMenu(fileName = "MapGenerationConfig", menuName = "Match3/Roguelike/Map Generation Config")]
public class MapGenerationConfig : ScriptableObject
{
    [Header("Branching")]
    [Tooltip("Fewest next-node choices offered after finishing a node. 1 = sometimes a single straight path.")]
    [Min(1)] public int minChoices = 1;
    [Tooltip("Most next-node choices offered after finishing a node.")]
    [Min(1)] public int maxChoices = 3;

    [Header("Bosses")]
    [Tooltip("Every Nth layer is a Boss node, offered as the only choice (layer N, 2N, 3N...). " +
             "The run's first node is layer 0. 0 = no bosses.")]
    [Min(0)] public int bossInterval = 7;
    [Tooltip("The choices right before a boss always include a Shop (unless you're coming out of a shop).")]
    public bool shopBeforeBoss = true;

    [Header("Node Types")]
    [Min(0f)] public float stageWeight = 6f;
    [Min(0f)] public float shopWeight = 2f;
    [Tooltip("Earliest layer a Shop may appear on (the run's first node is layer 0).")]
    [Min(1)] public int firstShopLayer = 2;

    [Header("Special Layouts")]
    [Tooltip("Chance (0-1) a Stage node is a 'special layout' level. It picks a layout from the pool in " +
             "StageGenerationConfig > Special Layouts (full-rectangle entries are skipped). Every other " +
             "Stage node, and every Boss, is a normal full-rectangle level.")]
    [Range(0f, 1f)] public float shapedStageChance = 0.5f;
    [Tooltip("Earliest layer a special layout level may appear on (the run's first node is layer 0).")]
    [Min(1)] public int firstShapedLayer = 1;

    [Header("Small Boards")]
    [Tooltip("Chance (0-1) a Stage node is played on a smaller board. Small boards can be special layouts " +
             "too (same Special Layout chance), drawing from StageGenerationConfig > Special Layouts - small boards.")]
    [Range(0f, 1f)] public float compactStageChance = 0.3f;
    [Tooltip("Size of the smaller board, in cells (it sits centred in the normal board).")]
    public UnityEngine.Vector2Int compactBoardSize = new UnityEngine.Vector2Int(6, 8);
    [Tooltip("Earliest layer a small board may appear on.")]
    [Min(1)] public int firstCompactLayer = 2;
}
