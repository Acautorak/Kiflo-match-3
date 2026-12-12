using System;
using DG.Tweening;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Drag-to-reveal foil for one scratch panel. Generates its own Texture2D at Awake - a metallic
/// scratch-card foil (two-tone diagonal sheen, fine stripes and glitter specks, built from
/// foilColor / foilColorB) - then clears alpha in a soft circular stamp wherever the pointer drags
/// across it, via Unity UI's IPointerDownHandler/IDragHandler (not Physics2D.OverlapPointAll like
/// KebabKarnageManager's tap detection - that approach exists there because falling asteroids are
/// world-space colliders that can overlap each other; this is a plain UI element, so the standard
/// EventSystem drag interfaces are simpler and already handle canvas scaling/camera correctly).
///
/// Percentage-scratched is tracked on a separate, much coarser boolean grid (revealGridSize x
/// revealGridSize, e.g. 12x12) rather than by counting actual texture pixels every frame - a
/// finger stroke only needs to trip a handful of coarse cells to count as "this area is done",
/// and checking 144 bools is far cheaper than scanning a 128x128 texture on every drag event.
///
/// Once the threshold is crossed the rest of the foil peels away (quick fade + swell) rather than
/// vanishing in one frame. OnScratched reports every stamp (panel-local point) so effects can throw
/// foil flakes from under the finger - see LuckyTicketFX.
/// </summary>
[RequireComponent(typeof(RectTransform))]
public class ScratchSurface : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
{
    [Header("Foil")]
    [Tooltip("The RawImage showing the scratchable foil texture - assign one on this GameObject or a child. Auto-found if left empty.")]
    [SerializeField] private RawImage foilImage;
    [Tooltip("Foil colours - the generated foil runs a diagonal metallic sheen between these two. Alpha is what gets scratched away.")]
    [SerializeField] private Color foilColor = new Color(0.86f, 0.87f, 0.9f, 1f);
    [SerializeField] private Color foilColorB = new Color(0.6f, 0.62f, 0.68f, 1f);
    [Tooltip("How many glitter specks sparkle in the foil (0 = plain).")]
    [Range(0f, 0.2f)]
    [SerializeField] private float glitter = 0.06f;
    [Tooltip("Resolution of the generated scratch texture - higher = smoother stamps but more per-drag work. 96-160 is plenty for a phone-sized ticket panel.")]
    [Range(32, 256)]
    [SerializeField] private int textureResolution = 128;
    [Tooltip("Objects that must stay drawn ON TOP of the foil (e.g. the window's gold frame). The foil " +
             "is moved to the end of its siblings at Awake so the reward never shows through; these " +
             "are moved after it.")]
    [SerializeField] private Transform[] keepAbove;

    [Header("Brush")]
    [Tooltip("Radius of each scratch stamp, in texture pixels.")]
    [SerializeField] private int brushRadius = 10;

    [Header("Reveal")]
    [Tooltip("Fraction of the coarse reveal grid that must be scratched before the panel auto-completes and locks in.")]
    [Range(0.1f, 1f)]
    [SerializeField] private float revealThreshold = 0.55f;
    [Tooltip("Side length of the coarse boolean grid used to track percentage scratched - independent of textureResolution, kept low for performance.")]
    [Range(4, 32)]
    [SerializeField] private int revealGridSize = 12;
    [Tooltip("How long the remaining foil takes to peel away once revealed. 0 = instant.")]
    [Min(0f)]
    [SerializeField] private float peelDuration = 0.28f;

    /// <summary>Fired exactly once - either the moment enough of the surface has been scratched,
    /// or when RevealFully() is called directly (skip button / mode timeout).</summary>
    public event Action OnFullyRevealed;

    /// <summary>Every scratch stamp, as a point in this panel's local space.</summary>
    public event Action<Vector2> OnScratched;

    public bool IsRevealed { get; private set; }
    /// <summary>0-1 fraction of the coarse reveal grid scratched so far.</summary>
    public float RevealedFraction { get; private set; }

    private Texture2D scratchTexture;
    private Color32[] pixels;
    private Color32[] foilBase;
    private bool[] revealGrid;
    private int revealedCellCount;
    private RectTransform rectTransform;
    private bool inputLocked;
    private Tween peelTween;

    private void Awake()
    {
        rectTransform = (RectTransform)transform;
        if (foilImage == null) foilImage = GetComponentInChildren<RawImage>();

        // Unity UI renders children in sibling order - later siblings draw on top. If the
        // reward icon/text happen to sit later in the hierarchy than the foil, they'd render
        // over it and the foil would never be visible even though its texture is scratching
        // correctly underneath. Forcing this to the last sibling makes the foil always render
        // on top regardless of how a given panel prefab's hierarchy was authored - then anything
        // in keepAbove (the frame) goes back on top of the foil.
        if (foilImage != null) foilImage.transform.SetAsLastSibling();
        if (keepAbove != null)
            foreach (var t in keepAbove)
                if (t != null && t.parent == (foilImage != null ? foilImage.transform.parent : null)) t.SetAsLastSibling();

        BuildFoilBase();
        BuildTexture();
    }

    /// <summary>The foil's look, generated once: diagonal two-tone sheen + fine stripes + glitter.</summary>
    private void BuildFoilBase()
    {
        int n = textureResolution;
        foilBase = new Color32[n * n];
        var rng = new System.Random(GetInstanceID());
        for (int y = 0; y < n; y++)
        {
            for (int x = 0; x < n; x++)
            {
                float u = x / (float)(n - 1), v = y / (float)(n - 1);
                float d = (u + v) * 0.5f;
                // two broad sheen bands + a soft edge darkening
                float sheen = 0.5f + 0.5f * Mathf.Sin(d * Mathf.PI * 3.2f + 0.6f);
                sheen = Mathf.Pow(sheen, 1.6f);
                Color c = Color.Lerp(foilColorB, foilColor, sheen);
                float stripe = 0.94f + 0.06f * Mathf.Sin((u - v) * n * 1.1f);
                float edge = Mathf.Min(Mathf.Min(u, 1f - u), Mathf.Min(v, 1f - v));
                float vignette = Mathf.Lerp(0.82f, 1f, Mathf.Clamp01(edge * 8f));
                c *= stripe * vignette;
                if (rng.NextDouble() < glitter)
                {
                    float g = 0.5f + 0.5f * (float)rng.NextDouble();
                    c = Color.Lerp(c, Color.white, g);
                }
                c.a = 1f;
                foilBase[y * n + x] = c;
            }
        }
    }

    private void BuildTexture()
    {
        if (scratchTexture == null)
        {
            scratchTexture = new Texture2D(textureResolution, textureResolution, TextureFormat.RGBA32, false)
            {
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
        }

        if (pixels == null || pixels.Length != foilBase.Length) pixels = new Color32[foilBase.Length];
        Array.Copy(foilBase, pixels, foilBase.Length);
        scratchTexture.SetPixels32(pixels);
        scratchTexture.Apply(false);

        revealGrid = new bool[revealGridSize * revealGridSize];
        revealedCellCount = 0;
        IsRevealed = false;
        inputLocked = false;
        RevealedFraction = 0f;

        peelTween?.Kill();
        if (foilImage != null)
        {
            foilImage.texture = scratchTexture;
            var c = foilImage.color; c.a = 1f; foilImage.color = c;
            foilImage.rectTransform.localScale = Vector3.one;
        }
    }

    /// <summary>Call before reusing a pooled/instantiated panel for a new ticket - resets the
    /// foil back to fully opaque and unlocks input.</summary>
    public void ResetSurface() => BuildTexture();

    public void OnPointerDown(PointerEventData eventData) => TryScratchAt(eventData);
    public void OnDrag(PointerEventData eventData) => TryScratchAt(eventData);
    public void OnPointerUp(PointerEventData eventData) { }

    private void TryScratchAt(PointerEventData eventData)
    {
        if (inputLocked || IsRevealed) return;
        // Map against the foil itself (it may be inset inside a frame), so stamps land under the finger.
        var area = foilImage != null ? foilImage.rectTransform : rectTransform;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(area, eventData.position, eventData.pressEventCamera, out var localPoint))
            return;

        Rect rect = area.rect;
        float u = Mathf.InverseLerp(rect.xMin, rect.xMax, localPoint.x);
        float v = Mathf.InverseLerp(rect.yMin, rect.yMax, localPoint.y);
        if (u < 0f || u > 1f || v < 0f || v > 1f) return; // drag moved outside this panel's bounds

        int px = Mathf.Clamp(Mathf.RoundToInt(u * (textureResolution - 1)), 0, textureResolution - 1);
        int py = Mathf.Clamp(Mathf.RoundToInt(v * (textureResolution - 1)), 0, textureResolution - 1);
        StampBrush(px, py);
        MarkRevealGridCell(u, v);
        OnScratched?.Invoke(area == rectTransform ? localPoint : (Vector2)rectTransform.InverseTransformPoint(area.TransformPoint(localPoint)));

        RevealedFraction = revealedCellCount / (float)revealGrid.Length;
        if (RevealedFraction >= revealThreshold) RevealFully();
    }

    /// <summary>Clears alpha to 0 in a circle around (cx, cy) and re-uploads the texture.</summary>
    private void StampBrush(int cx, int cy)
    {
        int minX = Mathf.Clamp(cx - brushRadius, 0, textureResolution - 1);
        int maxX = Mathf.Clamp(cx + brushRadius, 0, textureResolution - 1);
        int minY = Mathf.Clamp(cy - brushRadius, 0, textureResolution - 1);
        int maxY = Mathf.Clamp(cy + brushRadius, 0, textureResolution - 1);
        int radiusSqr = brushRadius * brushRadius;

        for (int y = minY; y <= maxY; y++)
        {
            int rowOffset = y * textureResolution;
            int dy = y - cy;
            for (int x = minX; x <= maxX; x++)
            {
                int dx = x - cx;
                if (dx * dx + dy * dy > radiusSqr) continue;
                Color32 c = pixels[rowOffset + x];
                c.a = 0;
                pixels[rowOffset + x] = c;
            }
        }

        scratchTexture.SetPixels32(pixels);
        scratchTexture.Apply(false);
    }

    private void MarkRevealGridCell(float u, float v)
    {
        int gx = Mathf.Clamp(Mathf.FloorToInt(u * revealGridSize), 0, revealGridSize - 1);
        int gy = Mathf.Clamp(Mathf.FloorToInt(v * revealGridSize), 0, revealGridSize - 1);
        int index = gy * revealGridSize + gx;
        if (revealGrid[index]) return;
        revealGrid[index] = true;
        revealedCellCount++;
    }

    /// <summary>Locks the panel and peels the rest of the foil away - used internally once the
    /// threshold is crossed, and externally by a "reveal all" / skip button or a mode timeout
    /// (see LuckyScratchTicketManager.RevealAllRemaining). OnFullyRevealed fires immediately so
    /// game logic isn't delayed by the animation.</summary>
    public void RevealFully()
    {
        if (IsRevealed) return;
        IsRevealed = true;
        inputLocked = true;
        RevealedFraction = 1f;

        if (foilImage != null && peelDuration > 0f && isActiveAndEnabled)
        {
            var img = foilImage;
            peelTween?.Kill();
            peelTween = DOTween.Sequence()
                .Join(DOVirtual.Float(1f, 0f, peelDuration, a => { var c = img.color; c.a = a; img.color = c; }))
                .Join(img.rectTransform.DOScale(1.12f, peelDuration).SetEase(Ease.OutQuad))
                .OnComplete(ClearFoil);
        }
        else
        {
            ClearFoil();
        }

        OnFullyRevealed?.Invoke();
    }

    private void ClearFoil()
    {
        for (int i = 0; i < pixels.Length; i++)
        {
            Color32 c = pixels[i];
            c.a = 0;
            pixels[i] = c;
        }
        scratchTexture.SetPixels32(pixels);
        scratchTexture.Apply(false);
        if (foilImage != null) foilImage.rectTransform.localScale = Vector3.one;
    }

    private void OnDestroy()
    {
        peelTween?.Kill();
        if (scratchTexture != null) Destroy(scratchTexture);
    }
}
