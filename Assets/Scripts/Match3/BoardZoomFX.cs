using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Slot-style cloud burst for the board zoom (driven by ScreenFit when a smaller board starts or ends):
/// - Zoom in: billowing cloud walls rush in from both screen sides and pile up on the board's frame
///   lines, then a ring of puffs and gold sparkles bursts off the frame as the zoom lands.
/// - Zoom out: puffs burst from the frame lines out to the screen edges.
/// Screen-space UI on its own overlay layer (above the HUD, below popups), so the camera zoom
/// doesn't affect it. Sprites load from Resources/KifloFX, so it needs no setup. Unscaled time.
/// </summary>
public class BoardZoomFX : MonoBehaviour
{
    [SerializeField] private Sprite cloudSprite;
    [SerializeField] private Sprite sparkleSprite;
    [SerializeField] private int cloudsPerSide = 14;
    [Tooltip("Scales every particle count (lower for weaker phones).")]
    [SerializeField, Range(0f, 2f)] private float density = 1f;
    [SerializeField] private Color[] cloudTints =
    {
        Color.white, new Color(1f, 0.92f, 0.97f), new Color(0.95f, 0.92f, 1f), new Color(1f, 0.95f, 0.9f)
    };
    [SerializeField] private Color sparkleColor = new Color(1f, 0.85f, 0.4f);

    private class P
    {
        public Image img;
        public Vector2 pos, vel;
        public float drag, life, maxLife, delay, size0, size1, spin, peakAlpha;
        public Color color;
    }

    private readonly List<P> live = new List<P>();
    private readonly Stack<Image> pool = new Stack<Image>();
    private RectTransform layer;

    private void Awake()
    {
        if (cloudSprite == null) cloudSprite = LoadSprite("KifloFX/zoom_cloud");
        if (sparkleSprite == null) sparkleSprite = LoadSprite("KifloFX/zoom_sparkle");
    }

    private static Sprite LoadSprite(string path)
    {
        var s = Resources.Load<Sprite>(path);
        if (s != null) return s;
        var tex = Resources.Load<Texture2D>(path);
        return tex != null ? Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f), 100f) : null;
    }

    /// <summary>Clouds rush in from the screen sides to the frame lines (0-1 across the screen),
    /// then burst off the frame at `impactDelay` seconds.</summary>
    public void PlayZoomIn(float leftX01, float rightX01, float duration, float impactDelay)
    {
        if (!EnsureLayer()) return;
        var r = layer.rect;
        float xl = Mathf.Lerp(r.xMin, r.xMax, leftX01), xr = Mathf.Lerp(r.xMin, r.xMax, rightX01);
        int n = Count(cloudsPerSide);
        for (int side = -1; side <= 1; side += 2)
        {
            float edge = side < 0 ? r.xMin : r.xMax;
            float line = side < 0 ? xl : xr;
            for (int i = 0; i < n; i++)
            {
                // Mostly just off-screen on its side, a few already peeking in.
                var start = new Vector2(edge + side * Random.Range(-60f, 140f), Mathf.Lerp(r.yMin, r.yMax, Random.Range(0.12f, 0.9f)));
                float dist = Mathf.Abs(line - start.x) + Random.Range(-20f, 80f);
                float speed = dist * Random.Range(2.6f, 3.4f);      // with drag 3 this travels ~dist
                Cloud(start, new Vector2(-side * speed, Random.Range(-40f, 40f)), 3f,
                    Random.Range(0.75f, 1.1f) * duration + 0.3f, Random.Range(0f, 0.12f),
                    Random.Range(220f, 360f), Random.Range(320f, 480f), 0.95f);
            }
        }
        Burst(xl, xr, impactDelay, outward: true, strength: 1f);
    }

    /// <summary>Puffs burst from the frame lines out to the screen edges.</summary>
    public void PlayZoomOut(float leftX01, float rightX01, float duration)
    {
        if (!EnsureLayer()) return;
        var r = layer.rect;
        float xl = Mathf.Lerp(r.xMin, r.xMax, leftX01), xr = Mathf.Lerp(r.xMin, r.xMax, rightX01);
        Burst(xl, xr, 0f, outward: true, strength: 1.6f);
    }

    private void Burst(float xl, float xr, float delay, bool outward, float strength)
    {
        var r = layer.rect;
        int puffs = Count(Mathf.RoundToInt(10 * strength));
        int sparks = Count(Mathf.RoundToInt(14 * strength));
        for (int side = -1; side <= 1; side += 2)
        {
            float line = side < 0 ? xl : xr;
            float dir = outward ? side : -side;
            for (int i = 0; i < puffs; i++)
            {
                var p = new Vector2(line + Random.Range(-30f, 30f), Mathf.Lerp(r.yMin, r.yMax, Random.Range(0.15f, 0.88f)));
                Cloud(p, new Vector2(dir * Random.Range(500f, 1100f) * strength, Random.Range(-120f, 220f)), 2.2f,
                    Random.Range(0.7f, 1.1f), delay + Random.Range(0f, 0.06f),
                    Random.Range(120f, 200f), Random.Range(260f, 380f), 0.9f);
            }
            for (int i = 0; i < sparks; i++)
            {
                var p = new Vector2(line, Mathf.Lerp(r.yMin, r.yMax, Random.Range(0.15f, 0.88f)));
                Spawn(sparkleSprite, p, new Vector2(dir * Random.Range(300f, 900f), Random.Range(-200f, 400f)), 2f,
                    Random.Range(0.5f, 0.8f), delay + Random.Range(0f, 0.08f), Random.Range(30f, 60f), 6f,
                    Random.Range(-540f, 540f), 1f, Random.value < 0.7f ? sparkleColor : Color.white);
            }
        }
    }

    private void Cloud(Vector2 pos, Vector2 vel, float drag, float life, float delay, float size0, float size1, float alpha)
    {
        var tint = cloudTints != null && cloudTints.Length > 0 ? cloudTints[Random.Range(0, cloudTints.Length)] : Color.white;
        Spawn(cloudSprite, pos, vel, drag, life, delay, size0, size1, Random.Range(-25f, 25f), alpha, tint);
    }

    private void Spawn(Sprite sprite, Vector2 pos, Vector2 vel, float drag, float life, float delay,
        float size0, float size1, float spin, float alpha, Color color)
    {
        if (sprite == null) return;
        var img = pool.Count > 0 ? pool.Pop() : NewImage();
        img.sprite = sprite;
        img.color = new Color(color.r, color.g, color.b, 0f);
        img.gameObject.SetActive(true);
        img.rectTransform.SetAsLastSibling();
        img.rectTransform.anchoredPosition = pos;
        img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, Random.Range(-12f, 12f));
        img.rectTransform.localScale = new Vector3(Random.value < 0.5f ? -1f : 1f, 1f, 1f);
        img.rectTransform.sizeDelta = SizeFor(sprite, size0);
        live.Add(new P { img = img, pos = pos, vel = vel, drag = drag, life = 0f, maxLife = Mathf.Max(0.05f, life),
            delay = delay, size0 = size0, size1 = size1, spin = spin, peakAlpha = alpha, color = color });
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            if (p.img == null) { live.RemoveAt(i); continue; }
            if (p.delay > 0f) { p.delay -= dt; continue; }

            p.life += dt;
            float t = p.life / p.maxLife;
            if (t >= 1f)
            {
                p.img.gameObject.SetActive(false);
                pool.Push(p.img);
                live.RemoveAt(i);
                continue;
            }
            p.vel *= 1f / (1f + p.drag * dt);
            p.pos += p.vel * dt;
            var rt = p.img.rectTransform;
            rt.anchoredPosition = p.pos;
            rt.localRotation *= Quaternion.Euler(0f, 0f, p.spin * dt);
            float grow = 1f - (1f - t) * (1f - t);                 // billow out fast, then ease
            rt.sizeDelta = SizeFor(p.img.sprite, Mathf.Lerp(p.size0, p.size1, grow));
            float a = t < 0.15f ? t / 0.15f : 1f - Mathf.Pow((t - 0.15f) / 0.85f, 1.6f);
            var c = p.color; c.a = p.peakAlpha * Mathf.Clamp01(a);
            p.img.color = c;
        }
    }

    private static Vector2 SizeFor(Sprite s, float width)
    {
        float aspect = s != null && s.rect.width > 0f ? s.rect.height / s.rect.width : 1f;
        return new Vector2(width, width * aspect);
    }

    private int Count(int n) => Mathf.Max(1, Mathf.RoundToInt(n * density));

    private Image NewImage()
    {
        var go = new GameObject("puff", typeof(RectTransform));
        go.layer = 5;
        go.transform.SetParent(layer, false);
        var img = go.AddComponent<Image>();
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        return img;
    }

    private bool EnsureLayer()
    {
        if (layer != null) return true;
        Canvas root = null;
        foreach (var c in FindObjectsByType<Canvas>(FindObjectsSortMode.None))
            if (c.isRootCanvas && c.renderMode == RenderMode.ScreenSpaceOverlay) { root = c; if (c.transform.Find("HUD_Top") != null) break; }
        if (root == null) return false;

        var go = new GameObject("ZoomFXLayer", typeof(RectTransform)) { layer = 5 };
        layer = (RectTransform)go.transform;
        layer.SetParent(root.transform, false);
        layer.anchorMin = Vector2.zero;
        layer.anchorMax = Vector2.one;
        layer.offsetMin = layer.offsetMax = Vector2.zero;
        var canvas = go.AddComponent<Canvas>();
        canvas.overrideSorting = true;
        canvas.sortingOrder = 70; // above the HUD and meter FX (60), below popups (100)
        var g = go.AddComponent<CanvasGroup>();
        g.blocksRaycasts = false;
        g.interactable = false;
        return true;
    }
}
