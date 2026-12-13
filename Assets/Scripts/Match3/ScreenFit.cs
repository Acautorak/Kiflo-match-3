using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Makes the game fit any screen shape without cutting anything off (itch.io on phones, tablets,
/// desktop fullscreen...). Lives on the main camera.
/// - Camera: at the reference shape (9:16) and anything wider it keeps its designed size; on
///   narrower/taller screens it zooms out just enough that the full board width still fits.
/// - HUD: the top and bottom HUD bands are pinned to the board's actual top and bottom edges on
///   screen, so the goal/score sit right above the board and the meter/hearts right below it,
///   whatever the screen shape.
/// - Background: grows (never shrinks) to keep covering the whole view when the camera zooms out.
/// The canvas itself should use Canvas Scaler "Expand" (set by Kiflo > Fit To Any Screen) so the
/// UI layout always fits too.
/// </summary>
[DefaultExecutionOrder(-50)]
[RequireComponent(typeof(Camera))]
public class ScreenFit : MonoBehaviour
{
    [SerializeField] private Board board;
    [SerializeField] private RectTransform hudTop;
    [SerializeField] private RectTransform hudBottom;
    [SerializeField] private SpriteRenderer background;
    [Tooltip("The screen shape the game was laid out for (width, height).")]
    [SerializeField] private Vector2 referenceResolution = new Vector2(1080f, 1920f);
    [SerializeField] private bool pinHudToBoard = true;
    [Tooltip("Always keep at least this much room (in cells) for the HUD above and below the board's frame. " +
             "On wide screens (tablets, a wide Game view) the camera pulls back a little instead of letting " +
             "the board push the goal plaque off the top.")]
    [SerializeField] private float minHudRoomCells = 1.45f;

    [Header("Smaller boards (e.g. 6x8)")]
    [Tooltip("Zoom in on smaller boards so their frame lands exactly where the full board's frame is - the tiles come out bigger.")]
    [SerializeField] private bool zoomSmallBoards = true;
    [Tooltip("Frame + panel around the cells, in cells (BoardBackdrop padding + frame outset).")]
    [SerializeField] private float framePaddingCells = 0.42f;
    [Tooltip("Room the HUD needs above and below the board, in cells - limits how far a tall small board can zoom.")]
    [SerializeField] private float hudBandCells = 1.6f;
    [Tooltip("Wait after the stage starts (map fading out) before zooming.")]
    [SerializeField] private float zoomDelay = 0.35f;
    [SerializeField] private float zoomDuration = 0.95f;
    [Tooltip("Pull back a little first, as a wind-up, before punching in.")]
    [Range(0f, 0.15f)] [SerializeField] private float zoomWindUp = 0.05f;
    [SerializeField] private bool cloudBurst = true;

    private Camera cam;
    private float refOrtho;
    private Vector3 bgBaseScale;
    private int lastW, lastH;
    private float lastOrtho;

    // Zoom: 1 = full board framing; below 1 = closer in. Animated between stages.
    private float zoom = 1f, zoomFrom = 1f, zoomTo = 1f, zoomTarget = 1f, zoomT = 1f, zoomWait;
    private bool zoomInitialised, impactPlayed;
    private BoardZoomFX fx;

    private void Awake()
    {
        cam = GetComponent<Camera>();
        refOrtho = cam.orthographicSize;
        fx = GetComponent<BoardZoomFX>();
        if (fx == null) fx = gameObject.AddComponent<BoardZoomFX>();
        if (background != null) bgBaseScale = background.transform.localScale;
    }

    private void LateUpdate()
    {
        if (board == null) board = FindFirstObjectByType<Board>();

        float aspect = Screen.height > 0 ? (float)Screen.width / Screen.height : 1f;
        float refAspect = referenceResolution.x / Mathf.Max(1f, referenceResolution.y);
        float baseOrtho = aspect < refAspect ? refOrtho * refAspect / aspect : refOrtho;
        baseOrtho = Mathf.Max(baseOrtho, OrthoForHudRoom());
        UpdateZoom(baseOrtho, aspect);
        float ortho = baseOrtho * zoom;

        if (Screen.width != lastW || Screen.height != lastH || !Mathf.Approximately(ortho, lastOrtho))
        {
            lastW = Screen.width;
            lastH = Screen.height;
            lastOrtho = ortho;
            cam.orthographicSize = ortho;
            CoverWithBackground(ortho, aspect);
        }

        if (pinHudToBoard && board != null && board.Width > 0 && board.Height > 0) PinHud();
    }

    /// <summary>Ortho size that leaves minHudRoomCells above and below the full board's frame.</summary>
    private float OrthoForHudRoom()
    {
        if (board == null || board.Height <= 0 || minHudRoomCells <= 0f) return 0f;
        Vector3 b = board.GridToWorldPosition(0, 0);
        Vector3 t = board.GridToWorldPosition(0, board.Height - 1);
        float cell = board.Height > 1 ? Mathf.Abs(t.y - b.y) / (board.Height - 1) : 1f;
        float extra = cell * (0.5f + framePaddingCells + minHudRoomCells);
        float top = Mathf.Max(t.y, b.y) + extra;
        float bottom = Mathf.Min(t.y, b.y) - extra;
        float camY = transform.position.y;
        return Mathf.Max(top - camY, camY - bottom);
    }

    // ------------------------------------------------------------------ smaller-board zoom

    /// <summary>How far in to zoom for the current play area: its frame lands where the full
    /// board's frame is (left/right), unless it's so tall the HUD would run out of room.</summary>
    private float DesiredZoom()
    {
        if (!zoomSmallBoards || board == null || board.Width <= 0 || board.Height <= 0) return 1f;
        var a = board.PlayArea;
        if (a.width >= board.Width && a.height >= board.Height) return 1f;
        float pad = framePaddingCells * 2f, hud = hudBandCells * 2f;
        float byWidth = (a.width + pad) / (board.Width + pad);
        float byHeight = (a.height + pad + hud) / (board.Height + pad + hud);
        return Mathf.Clamp(Mathf.Max(byWidth, byHeight), 0.4f, 1f);
    }

    private void UpdateZoom(float baseOrtho, float aspect)
    {
        float desired = DesiredZoom();
        if (!zoomInitialised)
        {
            // First frame (fresh start or resumed save): just be there, no animation.
            zoom = zoomFrom = zoomTo = zoomTarget = desired;
            zoomInitialised = board != null;
            return;
        }

        if (!Mathf.Approximately(desired, zoomTarget))
        {
            zoomTarget = desired;
            zoomFrom = zoom;
            zoomTo = desired;
            zoomT = 0f;
            zoomWait = zoomDelay;
            impactPlayed = false;
        }
        if (zoomT >= 1f) return;

        float dt = Time.unscaledDeltaTime;
        if (zoomWait > 0f)
        {
            zoomWait -= dt;
            if (zoomWait <= 0f && cloudBurst && fx != null)
            {
                // Clouds aim at the full board's frame lines - where the frame ends up either way.
                float cell = board.Width > 1
                    ? Mathf.Abs(board.GridToWorldPosition(1, 0).x - board.GridToWorldPosition(0, 0).x) : 1f;
                float frameHalf = (board.Width + framePaddingCells * 2f) * 0.5f * cell;   // world units
                float half = frameHalf / Mathf.Max(0.01f, baseOrtho * aspect) * 0.5f;     // fraction of the screen width
                float left = 0.5f - half, right = 0.5f + half; // the board is centred horizontally
                if (zoomTo < zoomFrom) fx.PlayZoomIn(left, right, zoomDuration, zoomDuration * 0.35f);
                else fx.PlayZoomOut(left, right, zoomDuration);
            }
            return;
        }

        zoomT = Mathf.Min(1f, zoomT + dt / Mathf.Max(0.05f, zoomDuration));
        float t = zoomT;
        const float windUpPart = 0.2f;
        bool zoomingIn = zoomTo < zoomFrom;
        float windUp = zoomingIn ? zoomFrom * (1f + zoomWindUp) : zoomFrom * (1f - zoomWindUp * 0.5f);
        if (t < windUpPart)
        {
            float k = t / windUpPart;
            zoom = Mathf.Lerp(zoomFrom, windUp, 1f - (1f - k) * (1f - k));        // ease out into the wind-up
        }
        else
        {
            float k = (t - windUpPart) / (1f - windUpPart);
            zoom = Mathf.LerpUnclamped(windUp, zoomTo, EaseOutBack(k, 1.6f));    // punch in with a bounce
        }
        if (zoomT >= 1f) zoom = zoomTo;
    }

    private static float EaseOutBack(float x, float s)
    {
        float k = x - 1f;
        return 1f + (s + 1f) * k * k * k + s * k * k;
    }

    private void PinHud()
    {
        var area = board.PlayArea; // pin to the board actually in play (smaller boards too)
        Vector3 bottomCell = board.GridToWorldPosition(area.xMin, area.yMin);
        Vector3 topCell = board.GridToWorldPosition(area.xMin, area.yMax - 1);
        float cellH = area.height > 1 ? Mathf.Abs(topCell.y - bottomCell.y) / (area.height - 1) : 1f;
        float top = Mathf.Max(topCell.y, bottomCell.y) + cellH * 0.5f;
        float bottom = Mathf.Min(topCell.y, bottomCell.y) - cellH * 0.5f;

        float vTop = Mathf.Clamp01(cam.WorldToViewportPoint(new Vector3(bottomCell.x, top, 0f)).y);
        float vBottom = Mathf.Clamp01(cam.WorldToViewportPoint(new Vector3(bottomCell.x, bottom, 0f)).y);

        if (hudTop != null && !Mathf.Approximately(hudTop.anchorMin.y, vTop))
            hudTop.anchorMin = new Vector2(hudTop.anchorMin.x, vTop);
        if (hudBottom != null && !Mathf.Approximately(hudBottom.anchorMax.y, vBottom))
            hudBottom.anchorMax = new Vector2(hudBottom.anchorMax.x, vBottom);
    }

    private void CoverWithBackground(float ortho, float aspect)
    {
        if (background == null || background.sprite == null) return;
        Vector2 need = new Vector2(ortho * 2f * aspect, ortho * 2f);
        Vector2 have = background.sprite.bounds.size;
        if (have.x <= 0f || have.y <= 0f) return;

        // How much of the view does it cover at its designed scale, centred where it is?
        Vector2 offset = (Vector2)(background.transform.position - cam.transform.position);
        Vector2 extra = new Vector2(Mathf.Abs(offset.x), Mathf.Abs(offset.y)) * 2f;
        float k = Mathf.Max((need.x + extra.x) / (have.x * Mathf.Abs(bgBaseScale.x)),
                            (need.y + extra.y) / (have.y * Mathf.Abs(bgBaseScale.y)), 1f);
        background.transform.localScale = new Vector3(bgBaseScale.x * k, bgBaseScale.y * k, bgBaseScale.z);
    }
}
