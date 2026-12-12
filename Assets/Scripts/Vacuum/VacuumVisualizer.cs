using DG.Tweening;
using UnityEngine;

/// <summary>
/// Placeholder Vacuum visual - no art/shader dependency, same philosophy as the other placeholder
/// visualizers. Draws a tiny top-down robot-vacuum (round body, darker ring, near-black intake
/// hole, a blinking status light) built from runtime-generated circle sprites, that drives in from
/// the left, glides tile to tile, and on each stop punches in a little while a ring of dust motes
/// gets pulled into the intake - the real tile is simultaneously shrinking into the same spot (see
/// MatchResolver.TriggerVacuum / Symbol.PlayMergeInto), so the body is sorted ABOVE the symbols and
/// reads as swallowing it. When it's done, it drives off the right side of the board.
///
/// Drop this on any always-loaded object (e.g. next to the other placeholder visualizers) and it
/// just works - it listens for the Vacuum* events over EventBus. Nothing else in the codebase
/// references this class - when real VFX are ready, delete or disable this component and hook the
/// same events from the new system instead.
/// </summary>
public class VacuumVisualizer : MonoBehaviour
{
    [Header("Body")]
    [SerializeField] private Color bodyColor = new Color(0.25f, 0.75f, 0.8f, 1f);
    [SerializeField] private Color ringColor = new Color(0.12f, 0.35f, 0.4f, 1f);
    [SerializeField] private Color holeColor = new Color(0.04f, 0.06f, 0.08f, 1f);
    [SerializeField] private Color lightColor = new Color(0.4f, 1f, 0.5f, 1f);
    [Tooltip("Diameter of the vacuum body in world units. Should be a bit smaller than one board cell so the tile visibly dwarfs it as it gets swallowed.")]
    [Min(0.05f)] [SerializeField] private float bodySize = 0.6f;
    [Tooltip("How hard the body squashes when it slurps a tile (0 = no punch).")]
    [Range(0f, 0.6f)] [SerializeField] private float suckPunchAmount = 0.25f;

    [Header("Dust Motes")]
    [SerializeField] private Color dustColor = new Color(0.85f, 0.95f, 1f, 0.9f);
    [Min(0)] [SerializeField] private int dustPerSuck = 8;
    [Tooltip("How far out (world units) the dust motes start before being pulled into the intake.")]
    [Min(0.1f)] [SerializeField] private float dustStartRadius = 0.7f;
    [Min(0.01f)] [SerializeField] private float dustSize = 0.09f;

    [Header("Sorting")]
    [Tooltip("Sorting layer everything here renders on. Set this to a layer AT OR ABOVE your symbol sprites - the vacuum needs to draw over the tile it's swallowing.")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 120;

    private Sprite circleSprite;
    private GameObject current;
    private Transform currentBody;

    private void Awake() => circleSprite = BuildCircleSprite(64);

    private void OnEnable()
    {
        EventBus.Subscribe<VacuumStartedEvent>(OnStarted);
        EventBus.Subscribe<VacuumMoveEvent>(OnMove);
        EventBus.Subscribe<VacuumSuckEvent>(OnSuck);
        EventBus.Subscribe<VacuumFinishedEvent>(OnFinished);
    }

    private void OnDisable()
    {
        EventBus.Unsubscribe<VacuumStartedEvent>(OnStarted);
        EventBus.Unsubscribe<VacuumMoveEvent>(OnMove);
        EventBus.Unsubscribe<VacuumSuckEvent>(OnSuck);
        EventBus.Unsubscribe<VacuumFinishedEvent>(OnFinished);
    }

    private void OnStarted(VacuumStartedEvent evt)
    {
        if (current != null) Destroy(current); // a previous proc's exit tween may still be running - just drop it

        current = new GameObject("Vacuum (placeholder)");
        current.transform.SetParent(transform, worldPositionStays: true);
        current.transform.position = evt.EntryWorld;

        var body = new GameObject("Body");
        body.transform.SetParent(current.transform, worldPositionStays: false);
        currentBody = body.transform;

        AddCircle(body.transform, "Shell", Vector3.zero, bodySize, bodyColor, 0);
        AddCircle(body.transform, "Ring", Vector3.zero, bodySize * 0.55f, ringColor, 1);
        AddCircle(body.transform, "Hole", Vector3.zero, bodySize * 0.4f, holeColor, 2);
        var statusLight = AddCircle(body.transform, "Light", new Vector3(bodySize * 0.28f, bodySize * 0.28f, 0f), bodySize * 0.12f, lightColor, 3);

        // Blinking status light - purely for charm.
        statusLight.DOFade(0.25f, 0.3f).SetLoops(-1, LoopType.Yoyo).SetEase(Ease.InOutSine);
    }

    private void OnMove(VacuumMoveEvent evt)
    {
        if (current == null) return;
        current.transform.DOKill();
        current.transform.DOMove(evt.ToWorld, Mathf.Max(0.02f, evt.Duration)).SetEase(Ease.InOutSine);
    }

    private void OnSuck(VacuumSuckEvent evt)
    {
        if (currentBody != null)
        {
            currentBody.DOKill();
            currentBody.localScale = Vector3.one;
            if (suckPunchAmount > 0f)
                currentBody.DOPunchScale(new Vector3(suckPunchAmount, -suckPunchAmount * 0.8f, 0f), Mathf.Max(0.05f, evt.Duration), 6, 0.6f);
        }

        SpawnDust(evt.TileWorld, Mathf.Max(0.05f, evt.Duration));
    }

    private void OnFinished(VacuumFinishedEvent evt)
    {
        if (current == null) return;

        var leaving = current;
        current = null;
        currentBody = null;

        leaving.transform.DOKill();
        leaving.transform.DOMove(evt.ExitWorld, Mathf.Max(0.02f, evt.Duration))
            .SetEase(Ease.InQuad)
            .OnComplete(() => { if (leaving != null) Destroy(leaving); });
    }

    /// <summary>A ring of small motes starting around the intake and getting pulled into it while
    /// shrinking away - staggered slightly so it reads as a swirl of suction rather than one pop.</summary>
    private void SpawnDust(Vector3 intakeWorld, float duration)
    {
        for (int i = 0; i < dustPerSuck; i++)
        {
            float angle = (i / (float)Mathf.Max(1, dustPerSuck)) * Mathf.PI * 2f + Random.Range(-0.3f, 0.3f);
            float radius = dustStartRadius * Random.Range(0.7f, 1.1f);
            var start = intakeWorld + new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0f) * radius;

            var go = new GameObject("VacuumDust (placeholder)");
            go.transform.SetParent(transform, worldPositionStays: true);
            go.transform.position = start;
            go.transform.localScale = Vector3.one * dustSize * Random.Range(0.7f, 1.3f);

            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = circleSprite;
            sr.color = dustColor;
            sr.sortingLayerName = sortingLayerName;
            sr.sortingOrder = sortingOrder + 4;

            float delay = Random.Range(0f, duration * 0.3f);
            float flight = duration * 0.7f;

            go.transform.DOMove(intakeWorld, flight).SetDelay(delay).SetEase(Ease.InQuad);
            go.transform.DOScale(0f, flight).SetDelay(delay).SetEase(Ease.InQuad)
                .OnComplete(() => { if (go != null) Destroy(go); });
        }
    }

    private SpriteRenderer AddCircle(Transform parent, string objectName, Vector3 localPos, float diameter, Color color, int orderOffset)
    {
        var go = new GameObject(objectName);
        go.transform.SetParent(parent, worldPositionStays: false);
        go.transform.localPosition = localPos;
        go.transform.localScale = Vector3.one * diameter;

        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = circleSprite;
        sr.color = color;
        sr.sortingLayerName = sortingLayerName;
        sr.sortingOrder = sortingOrder + orderOffset;
        return sr;
    }

    /// <summary>A white anti-aliased circle exactly 1 world unit across (pixels-per-unit = texture
    /// size), generated at runtime so this needs no texture asset. Tint/scale it per use.</summary>
    private static Sprite BuildCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        float radius = size * 0.5f;
        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - radius;
                float dy = y + 0.5f - radius;
                float distance = Mathf.Sqrt(dx * dx + dy * dy);
                pixels[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(radius - distance));
            }

        tex.SetPixels(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0f, 0f, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
