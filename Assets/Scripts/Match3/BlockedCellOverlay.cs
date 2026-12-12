using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Draws an "off limits" plate on every hole of a special-layout stage (cells that are inactive in
/// the board's GridModel). Whenever a tile is drawn over a hole - e.g. falling through it, since
/// gravity passes through holes - the plate fades out so the tile reads clearly, then fades back in
/// with a small pop once the spot is empty again.
///
/// Self-maintaining: it re-reads the board's active mask every frame (70 cells, trivial), so it
/// follows new stages, save-resume and full-rectangle stages (no holes = nothing drawn) without
/// needing any events. Sits one sorting step below the tiles.
/// </summary>
[DisallowMultipleComponent]
public class BlockedCellOverlay : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private Sprite blockedSprite;

    [Header("Look")]
    [SerializeField] private Color tint = Color.white;
    [Tooltip("Plate size as a fraction of one cell.")]
    [SerializeField, Range(0.5f, 1.1f)] private float cellFill = 0.94f;
    [Tooltip("Sorting order relative to the tiles' sprite (negative = behind them).")]
    [SerializeField] private int sortingOffset = -1;

    [Header("Occupied")]
    [Tooltip("How close (in cells) a tile's centre must be to a hole to count as 'on' it.")]
    [SerializeField, Range(0.2f, 1f)] private float overlapRadius = 0.75f;
    [Tooltip("Alpha while a tile is over the hole (0 = fully hidden).")]
    [SerializeField, Range(0f, 1f)] private float occupiedAlpha = 0f;
    [SerializeField] private float fadeOutSpeed = 14f;
    [SerializeField] private float fadeInSpeed = 5f;
    [Tooltip("Scale the plate starts from when it reappears, easing back to 1.")]
    [SerializeField, Range(0.5f, 1f)] private float popFromScale = 0.82f;
    [SerializeField] private float popSpeed = 9f;

    private class Plate
    {
        public SpriteRenderer sr;
        public float alpha;
        public float scale = 1f;
        public bool wasOccupied;
    }

    private Plate[,] plates;
    private bool[,] covered;
    private readonly List<Vector3> tilePositions = new List<Vector3>(80);
    private int sortingLayerId;
    private int sortingOrder;
    private bool sortingResolved;

    private void Awake()
    {
        if (board == null) board = GetComponentInParent<Board>();
        if (board == null) board = FindFirstObjectByType<Board>();
    }

    private void LateUpdate()
    {
        if (board == null || board.Grid == null || blockedSprite == null) return;

        int w = board.Width, h = board.Height;
        if (w <= 0 || h <= 0) return;
        if (plates == null || plates.GetLength(0) != w || plates.GetLength(1) != h)
        {
            ClearPlates();
            plates = new Plate[w, h];
            covered = new bool[w, h];
        }

        Vector3 origin = board.GridToWorldPosition(0, 0);
        Vector3 step = board.GridToWorldPosition(1, 1) - origin;
        float cx = Mathf.Approximately(step.x, 0f) ? 1f : step.x;
        float cy = Mathf.Approximately(step.y, 0f) ? 1f : step.y;

        CollectTiles();
        MarkCovered(origin, cx, cy, w, h);

        float dt = Time.unscaledDeltaTime;
        var grid = board.Grid;
        var area = board.PlayArea;
        for (int x = 0; x < w; x++)
        for (int y = 0; y < h; y++)
        {
            // Holes inside the board get a plate; cells off a smaller board get nothing at all.
            bool hole = !grid.IsActive(x, y) && area.Contains(new Vector2Int(x, y));
            var p = plates[x, y];

            if (!hole)
            {
                if (p != null && p.sr.gameObject.activeSelf) p.sr.gameObject.SetActive(false);
                continue;
            }

            if (p == null) p = plates[x, y] = CreatePlate(x, y);
            if (!p.sr.gameObject.activeSelf)
            {
                p.sr.gameObject.SetActive(true);
                p.alpha = 1f; p.scale = 1f; p.wasOccupied = false;
            }

            p.sr.transform.position = board.GridToWorldPosition(x, y);
            if (sortingResolved) { p.sr.sortingLayerID = sortingLayerId; p.sr.sortingOrder = sortingOrder; }

            bool occupied = covered[x, y];
            if (!occupied && p.wasOccupied) p.scale = popFromScale; // reappearing: pop back in
            p.wasOccupied = occupied;

            float target = occupied ? occupiedAlpha : 1f;
            float speed = occupied ? fadeOutSpeed : fadeInSpeed;
            p.alpha = Mathf.MoveTowards(p.alpha, target, speed * dt);
            p.scale = Mathf.Lerp(p.scale, 1f, 1f - Mathf.Exp(-popSpeed * dt));

            var c = tint; c.a *= EaseOut(p.alpha);
            p.sr.color = c;
            float s = cellFill * p.scale;
            p.sr.transform.localScale = new Vector3(s * Mathf.Abs(cx), s * Mathf.Abs(cy), 1f) / SpriteUnits();
        }
    }

    // Tiles that are drawn on the board right now, wherever they are mid-animation.
    private void CollectTiles()
    {
        tilePositions.Clear();
        var raw = board.Grid.RawGrid;
        if (raw == null) return;
        foreach (var cell in raw)
        {
            var s = cell != null ? cell.Occupant : null;
            if (s == null || !s.isActiveAndEnabled) continue;
            tilePositions.Add(s.transform.position);

            if (!sortingResolved)
            {
                var sr = s.GetComponentInChildren<SpriteRenderer>();
                if (sr != null)
                {
                    sortingLayerId = sr.sortingLayerID;
                    sortingOrder = sr.sortingOrder + sortingOffset;
                    sortingResolved = true;
                }
            }
        }
    }

    private void MarkCovered(Vector3 origin, float cx, float cy, int w, int h)
    {
        System.Array.Clear(covered, 0, covered.Length);
        foreach (var pos in tilePositions)
        {
            float fx = (pos.x - origin.x) / cx;
            float fy = (pos.y - origin.y) / cy;
            int x0 = Mathf.FloorToInt(fx), y0 = Mathf.FloorToInt(fy);
            for (int x = x0; x <= x0 + 1; x++)
            for (int y = y0; y <= y0 + 1; y++)
            {
                if (x < 0 || y < 0 || x >= w || y >= h) continue;
                if (Mathf.Abs(fx - x) < overlapRadius && Mathf.Abs(fy - y) < overlapRadius)
                    covered[x, y] = true;
            }
        }
    }

    private Plate CreatePlate(int x, int y)
    {
        var go = new GameObject($"Blocked_{x}_{y}");
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = blockedSprite;
        if (sortingResolved) { sr.sortingLayerID = sortingLayerId; sr.sortingOrder = sortingOrder; }
        return new Plate { sr = sr, alpha = 1f };
    }

    private float SpriteUnits()
    {
        var b = blockedSprite.bounds.size;
        return Mathf.Max(0.0001f, Mathf.Max(b.x, b.y));
    }

    private static float EaseOut(float t) => 1f - (1f - t) * (1f - t);

    private void ClearPlates()
    {
        if (plates == null) return;
        foreach (var p in plates)
            if (p != null && p.sr != null) Destroy(p.sr.gameObject);
        plates = null;
    }

    private void OnDisable()
    {
        // Plates are rebuilt on demand; hide them while the overlay is off.
        if (plates == null) return;
        foreach (var p in plates)
            if (p != null && p.sr != null) p.sr.gameObject.SetActive(false);
    }
}
