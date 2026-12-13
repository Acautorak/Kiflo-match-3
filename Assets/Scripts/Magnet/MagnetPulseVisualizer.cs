using System.Collections;
using DG.Tweening;
using UnityEngine;

/// <summary>
/// Magnet Pulse, kept simple: the painted horseshoe magnet hovers over the landing cell with a
/// soft glow behind that tile, the flying tile leaves one smooth red-to-blue trail (on the
/// resolver's InOutSine path), and when it lands the magnet gives a little tug down and the
/// glow flares once. Listens to MagnetPulseFlightEvent over EventBus.
/// </summary>
public class MagnetPulseVisualizer : MonoBehaviour
{
    [Header("Colours")]
    [SerializeField] private Color northColor = new Color(1f, 0.25f, 0.35f, 1f);
    [SerializeField] private Color southColor = new Color(0.3f, 0.55f, 1f, 1f);
    [SerializeField] private Color glowColor = new Color(0.85f, 0.45f, 1f, 1f);

    [Header("Trail")]
    [Min(0.01f)] [SerializeField] private float trailWidth = 0.22f;
    [Tooltip("How far (in 0..1 of the flight) the trail's tail lags the tile.")]
    [Range(0.05f, 1f)] [SerializeField] private float tailLag = 0.45f;
    [Min(2)] [SerializeField] private int trailPoints = 16;

    [Header("Magnet & glow")]
    [Tooltip("Magnet width in world units (about one cell).")]
    [Min(0.1f)] [SerializeField] private float magnetSize = 0.9f;
    [Min(0.1f)] [SerializeField] private float glowSize = 1.6f;
    [Tooltip("Optional: replaces the painted magnet.")]
    [SerializeField] private Sprite magnetSprite;

    [Header("Sorting")]
    [SortingLayer] [SerializeField] private string sortingLayerName = "Default";
    [SerializeField] private int sortingOrder = 50;
    [Tooltip("Order for the glow behind the landing tile: above the tile backgrounds, below the symbol art.")]
    [SerializeField] private int behindSortingOrder = -1;

    private Material TrailFlow => KifloVFXKit.EnergyLine(EnergyMode.Flow, 6f, new Vector2(5f, 2f), 3f, 0.1f, 1.8f);

    private void OnEnable() => EventBus.Subscribe<MagnetPulseFlightEvent>(OnFlight);
    private void OnDisable() => EventBus.Unsubscribe<MagnetPulseFlightEvent>(OnFlight);

    private void OnFlight(MagnetPulseFlightEvent evt)
    {
        float d = Mathf.Max(0.05f, evt.Duration);
        StartCoroutine(Trail(evt.FromWorld, evt.ToWorld, d));
        StartCoroutine(Landing(evt.ToWorld, d));
    }

    private static float InOutSine(float x) => -(Mathf.Cos(Mathf.PI * x) - 1f) * 0.5f;

    // ------------------------------------------------------------------ trail

    private IEnumerator Trail(Vector3 from, Vector3 to, float duration)
    {
        var root = new GameObject("MagnetTrail").transform;
        root.SetParent(transform, false);
        var glow = KifloVFXKit.MakeLine(root, "Glow", glowColor, trailWidth * 2.2f, sortingLayerName, sortingOrder, TrailFlow);
        var body = KifloVFXKit.MakeLine(root, "Body", Color.white, trailWidth, sortingLayerName, sortingOrder + 1, TrailFlow);
        var g = new Gradient();
        g.SetKeys(new[] { new GradientColorKey(southColor, 0f), new GradientColorKey(northColor, 1f) },
                  new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 1f) });
        body.colorGradient = g;
        var pts = new Vector3[trailPoints];

        float total = duration * (1f + tailLag), t = 0f;
        while (t < total)
        {
            float head = InOutSine(Mathf.Clamp01(t / duration));
            float tail = InOutSine(Mathf.Clamp01((t - duration * tailLag) / duration));
            Vector3 a = Vector3.LerpUnclamped(from, to, tail), b = Vector3.LerpUnclamped(from, to, head);
            for (int i = 0; i < pts.Length; i++) pts[i] = Vector3.Lerp(a, b, i / (float)(pts.Length - 1));
            glow.positionCount = body.positionCount = pts.Length;
            glow.SetPositions(pts);
            body.SetPositions(pts);

            float fade = t > duration ? 1f - (t - duration) / (duration * tailLag) : 1f;
            glow.startColor = KifloVFXKit.WithAlpha(glowColor, 0f);
            glow.endColor = KifloVFXKit.WithAlpha(glowColor, 0.5f * fade);
            body.widthMultiplier = Mathf.Lerp(0.5f, 1f, fade);
            t += Time.deltaTime;
            yield return null;
        }
        Destroy(root.gameObject);
    }

    // ------------------------------------------------------------------ magnet + glow

    private IEnumerator Landing(Vector3 at, float duration)
    {
        var root = new GameObject("MagnetLanding").transform;
        root.SetParent(transform, false);
        root.position = at;

        var glow = KifloVFXKit.MakeSprite(root, "Glow", KifloVFXKit.Glow, KifloVFXKit.WithAlpha(glowColor, 0f), Vector3.zero, Vector2.one * glowSize, sortingLayerName, behindSortingOrder, true);
        glow.DOFade(0.7f, Mathf.Min(0.2f, duration * 0.5f)).SetLink(glow.gameObject);

        SpriteRenderer magnet = null;
        var art = magnetSprite != null ? magnetSprite : KifloVFXKit.Art("magnet");
        float scale = magnetSize * KifloVFXKit.UnitScale(art);
        Vector3 hover = new Vector3(0f, magnetSize * 0.75f, 0f);
        if (art != null)
        {
            magnet = KifloVFXKit.MakeSprite(root, "Magnet", art, Color.white, hover, Vector2.zero, sortingLayerName, sortingOrder + 5, false);
            magnet.transform.DOScale(scale, 0.16f).SetEase(Ease.OutBack, 2f).SetLink(magnet.gameObject);
        }

        // Hover with a gentle bob while the tile flies in.
        float t = 0f;
        while (t < duration)
        {
            if (magnet != null) magnet.transform.localPosition = hover + Vector3.up * (0.03f * Mathf.Sin(t * 10f));
            glow.transform.localScale = Vector3.one * glowSize * (1f + 0.06f * Mathf.Sin(t * 12f));
            t += Time.deltaTime;
            yield return null;
        }

        // Landed: a little tug down, the glow flares once, then everything fades.
        var seq = DOTween.Sequence().SetLink(root.gameObject);
        seq.Append(glow.transform.DOScale(glowSize * 1.35f, 0.12f).SetEase(Ease.OutCubic));
        seq.Join(glow.DOFade(1f, 0.08f));
        if (magnet != null)
        {
            seq.Join(magnet.transform.DOLocalMoveY(hover.y - 0.18f, 0.08f).SetEase(Ease.InQuad));
            seq.Append(magnet.transform.DOLocalMoveY(hover.y, 0.12f).SetEase(Ease.OutQuad));
            seq.Join(magnet.transform.DOScale(0f, 0.22f).SetEase(Ease.InBack).SetDelay(0.05f));
        }
        seq.Insert(0.12f, glow.DOFade(0f, 0.3f).SetEase(Ease.InQuad));
        seq.OnComplete(() => Destroy(root.gameObject));
    }
}
