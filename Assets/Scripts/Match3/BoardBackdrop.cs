using UnityEngine;

/// <summary>
/// One continuous slot-style panel behind the whole board (deep plum, lighter in the middle, a
/// little texture) plus a dark weathered frame around it - in place of each tile's own light
/// background square, so the symbols pop off a single rich surface.
///
/// Sizes itself to the board every frame it changes (board size, cell size, origin), so it fits
/// any stage. Draws on the tiles' sorting layer, below everything on the tiles.
/// Set up by Kiflo > Set Up Board Backdrop.
/// </summary>
[DisallowMultipleComponent]
public class BoardBackdrop : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private Sprite panelSprite;
    [SerializeField] private Sprite frameSprite;

    [Header("Look")]
    [Tooltip("Tints the panel - white keeps the plum. Try a deep red for bosses or blue for a cool theme.")]
    [SerializeField] private Color panelTint = Color.white;
    [SerializeField] private Color frameTint = Color.white;
    [Tooltip("Extra panel around the outer tiles, in cells.")]
    [SerializeField] private float padding = 0.22f;
    [Tooltip("How far the frame reaches past the panel edge, in world units.")]
    [SerializeField] private float frameOutset = 0.2f;

    [Header("Sorting (set by the setup tool from the tile prefab)")]
    [SerializeField] private int sortingLayerId;
    [SerializeField] private int panelOrder = -40;
    [SerializeField] private int frameOrder = -3;

    private SpriteRenderer panel, frame;
    private Vector3 lastMin, lastMax;

    private void Awake()
    {
        if (board == null) board = GetComponentInParent<Board>();
        if (board == null) board = FindFirstObjectByType<Board>();
    }

    private void LateUpdate()
    {
        if (board == null || board.Width <= 0 || board.Height <= 0) return;
        Build();

        var area = board.PlayArea; // smaller boards: frame just the board, not the whole grid
        Vector3 c00 = board.GridToWorldPosition(area.xMin, area.yMin);
        Vector3 c11 = board.GridToWorldPosition(area.xMin + 1, area.yMin + 1);
        Vector3 cell = new Vector3(Mathf.Abs(c11.x - c00.x), Mathf.Abs(c11.y - c00.y), 0f);
        if (cell.x < 0.0001f) cell.x = 1f;
        if (cell.y < 0.0001f) cell.y = 1f;
        Vector3 cLast = board.GridToWorldPosition(area.xMax - 1, area.yMax - 1);

        Vector3 min = Vector3.Min(c00, cLast) - cell * (0.5f + padding);
        Vector3 max = Vector3.Max(c00, cLast) + cell * (0.5f + padding);

        if (min != lastMin || max != lastMax)
        {
            lastMin = min;
            lastMax = max;
            Vector3 center = (min + max) * 0.5f;
            Vector2 size = max - min;
            transform.position = new Vector3(center.x, center.y, transform.position.z);
            transform.rotation = Quaternion.identity;
            SetSize(panel, size);
            SetSize(frame, size + Vector2.one * frameOutset * 2f);
        }

        panel.color = panelTint;
        frame.color = frameTint;
    }

    private void Build()
    {
        if (panel != null) return;
        panel = NewLayer("Panel", panelSprite, panelOrder);
        frame = NewLayer("Frame", frameSprite, frameOrder);
    }

    private SpriteRenderer NewLayer(string name, Sprite sprite, int order)
    {
        var existing = transform.Find(name);
        var go = existing != null ? existing.gameObject : new GameObject(name);
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        var sr = go.GetComponent<SpriteRenderer>();
        if (sr == null) sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.drawMode = SpriteDrawMode.Sliced; // panel: plain stretch, frame: 9-slice corners
        sr.sortingLayerID = sortingLayerId;
        sr.sortingOrder = order;
        return sr;
    }

    private void SetSize(SpriteRenderer sr, Vector2 size)
    {
        // Board may be scaled; keep the size in world units.
        Vector3 s = transform.lossyScale;
        sr.size = new Vector2(size.x / Mathf.Max(0.0001f, Mathf.Abs(s.x)), size.y / Mathf.Max(0.0001f, Mathf.Abs(s.y)));
    }
}
