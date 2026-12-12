using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Golden-casino / Miami-neon life for the shop screen (sits on ShopScreen):
/// - a ring of gold marquee bulbs around the neon SHOP sign, chasing like a casino marquee,
/// - the neon sign flickers now and then, like a real tube,
/// - little gold and white sparkles twinkle over the offers.
/// The synthwave backdrop, shine sweeps and neon card edges are materials/NeonPulse; this only adds
/// what needs a script. Everything runs on unscaled time. Set up by Kiflo > Shop Neon Makeover.
/// </summary>
[DisallowMultipleComponent]
public class ShopNeonFX : MonoBehaviour
{
    [SerializeField] private TMP_Text titleText;
    [SerializeField] private RectTransform offersRoot;
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private Sprite sparkleSprite;

    [Header("Marquee")]
    [SerializeField] private int bulbCount = 26;
    [Tooltip("Gap between the sign's text box and the bulbs.")]
    [SerializeField] private Vector2 marqueePadding = new Vector2(40f, 14f);
    [SerializeField] private float bulbSize = 22f;
    [SerializeField] private float chaseSpeed = 9f;
    [SerializeField] private Color bulbOn = new Color(1f, 0.88f, 0.45f);
    [SerializeField] private Color bulbOff = new Color(0.5f, 0.28f, 0.1f);
    [SerializeField] private Color bulbHalo = new Color(1f, 0.6f, 0.15f, 0.65f);

    [Header("Neon flicker")]
    [SerializeField] private Vector2 flickerEvery = new Vector2(2.5f, 6f);

    [Header("Sparkles")]
    [SerializeField] private Vector2 sparkleEvery = new Vector2(0.18f, 0.5f);
    [SerializeField] private Vector2 sparkleSize = new Vector2(22f, 46f);

    private class Bulb { public RectTransform rt; public Image core, halo; }
    private readonly List<Bulb> bulbs = new List<Bulb>();
    private RectTransform marquee;
    private Vector2 builtFor;
    private float nextFlicker, flickerT = -1f, baseAlpha = 1f, nextSparkle;
    private readonly List<(Image img, float t)> sparkles = new List<(Image, float)>();
    private readonly Stack<Image> sparklePool = new Stack<Image>();

    private void OnEnable()
    {
        nextFlicker = Time.unscaledTime + Random.Range(flickerEvery.x, flickerEvery.y);
        if (titleText != null) baseAlpha = titleText.alpha;
    }

    private void OnDisable()
    {
        if (titleText != null) titleText.alpha = baseAlpha;
    }

    private void Update()
    {
        float t = Time.unscaledTime, dt = Time.unscaledDeltaTime;
        UpdateMarquee(t);
        UpdateFlicker(t);
        UpdateSparkles(t, dt);
    }

    // ------------------------------------------------------------- marquee

    private void UpdateMarquee(float t)
    {
        if (titleText == null || bulbSprite == null) return;
        var tr = titleText.rectTransform;
        // Ring the actual text, not the (possibly screen-wide) text box.
        Vector2 text = titleText.GetPreferredValues(titleText.text);
        text = Vector2.Min(text, tr.rect.size);
        Vector2 size = text + marqueePadding * 2f;
        if (marquee == null || (size - builtFor).sqrMagnitude > 1f) BuildMarquee(tr, size);

        int step = Mathf.FloorToInt(t * chaseSpeed);
        for (int i = 0; i < bulbs.Count; i++)
        {
            bool on = (i + step) % 3 == 0;
            var b = bulbs[i];
            b.core.color = on ? bulbOn : bulbOff;
            b.core.rectTransform.sizeDelta = Vector2.one * (on ? bulbSize : bulbSize * 0.72f);
            b.halo.enabled = on;
        }
    }

    private void BuildMarquee(RectTransform title, Vector2 size)
    {
        builtFor = size;
        if (marquee == null)
        {
            var go = new GameObject("Marquee", typeof(RectTransform));
            go.layer = gameObject.layer;
            marquee = (RectTransform)go.transform;
            marquee.SetParent(title, false); // moves/scales with the sign
        }
        marquee.anchorMin = marquee.anchorMax = new Vector2(0.5f, 0.5f);
        marquee.pivot = new Vector2(0.5f, 0.5f);
        marquee.anchoredPosition = Vector2.zero;
        marquee.sizeDelta = size;

        foreach (var b in bulbs) if (b.rt != null) Destroy(b.rt.gameObject);
        bulbs.Clear();

        float w = size.x, h = size.y, per = 2f * (w + h);
        for (int i = 0; i < bulbCount; i++)
        {
            float s = (i + 0.5f) / bulbCount * per;
            Vector2 p;
            if (s < w) p = new Vector2(-w / 2f + s, h / 2f);
            else if ((s -= w) < h) p = new Vector2(w / 2f, h / 2f - s);
            else if ((s -= h) < w) p = new Vector2(w / 2f - s, -h / 2f);
            else { s -= w; p = new Vector2(-w / 2f, -h / 2f + s); }

            var go = new GameObject("Bulb", typeof(RectTransform));
            go.layer = gameObject.layer;
            var rt = (RectTransform)go.transform;
            rt.SetParent(marquee, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = p;
            rt.sizeDelta = Vector2.one * bulbSize;
            var halo = NewImage("Halo", rt, bulbSize * 2.4f, bulbHalo);
            var core = NewImage("Core", rt, bulbSize, bulbOn);
            bulbs.Add(new Bulb { rt = rt, core = core, halo = halo });
        }
    }

    private Image NewImage(string name, RectTransform parent, float size, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.sizeDelta = Vector2.one * size;
        var img = go.AddComponent<Image>();
        img.sprite = bulbSprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    // ------------------------------------------------------------- neon flicker

    private void UpdateFlicker(float t)
    {
        if (titleText == null) return;
        if (flickerT < 0f && t >= nextFlicker) flickerT = 0f;
        if (flickerT < 0f) return;

        flickerT += Time.unscaledDeltaTime;
        // on - dip - on - deeper dip - on, over ~0.3s
        float a = flickerT < 0.05f ? 0.35f : flickerT < 0.1f ? 1f : flickerT < 0.17f ? 0.55f : flickerT < 0.21f ? 0.2f : 1f;
        titleText.alpha = baseAlpha * a;
        if (flickerT > 0.3f)
        {
            flickerT = -1f;
            titleText.alpha = baseAlpha;
            nextFlicker = t + Random.Range(flickerEvery.x, flickerEvery.y);
        }
    }

    // ------------------------------------------------------------- sparkles

    private void UpdateSparkles(float t, float dt)
    {
        if (sparkleSprite != null && offersRoot != null && t >= nextSparkle)
        {
            nextSparkle = t + Random.Range(sparkleEvery.x, sparkleEvery.y);
            var r = offersRoot.rect;
            var img = sparklePool.Count > 0 ? sparklePool.Pop() : CreateSparkle();
            img.gameObject.SetActive(true);
            img.rectTransform.SetAsLastSibling();
            img.rectTransform.anchoredPosition = new Vector2(Random.Range(r.xMin, r.xMax), Random.Range(r.yMin, r.yMax));
            img.color = Random.value < 0.6f ? new Color(1f, 0.85f, 0.4f) : Color.white;
            sparkles.Add((img, 0f));
        }

        for (int i = sparkles.Count - 1; i >= 0; i--)
        {
            var (img, age) = sparkles[i];
            age += dt;
            const float life = 0.6f;
            if (age >= life || img == null)
            {
                if (img != null) { img.gameObject.SetActive(false); sparklePool.Push(img); }
                sparkles.RemoveAt(i);
                continue;
            }
            float k = Mathf.Sin(age / life * Mathf.PI);
            float size = Mathf.Lerp(sparkleSize.x, sparkleSize.y, k) * k;
            img.rectTransform.sizeDelta = new Vector2(size, size);
            img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, age * 180f);
            var c = img.color; c.a = k; img.color = c;
            sparkles[i] = (img, age);
        }
    }

    private Image CreateSparkle()
    {
        var go = new GameObject("Sparkle", typeof(RectTransform));
        go.layer = gameObject.layer;
        var rt = (RectTransform)go.transform;
        rt.SetParent(offersRoot, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        var img = go.AddComponent<Image>();
        img.sprite = sparkleSprite;
        img.raycastTarget = false;
        var le = go.AddComponent<LayoutElement>();
        le.ignoreLayout = true; // don't get arranged by the offers' layout group
        return img;
    }
}
