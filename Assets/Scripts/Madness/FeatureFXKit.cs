using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One madness feature's casino identity: colours, the neon title material, and its copy for the
/// in-feature banner and the outro stamp. Filled in by Kiflo > Feature Neon Makeover.
/// </summary>
[Serializable]
public class FeatureTheme
{
    [Tooltip("Matches the feature manager's FeatureId, e.g. \"kebab_karnage\".")]
    public string featureId;
    [Tooltip("Shown on the banner while the feature runs. Leave empty for no banner (e.g. a full-screen feature panel that has its own title).")]
    public string bannerTitle = "FEATURE";
    [Tooltip("Slams onto the screen when the feature ends.")]
    public string outroWin = "FEATURE COMPLETE!";
    [Tooltip("Used instead when the feature ends with survived = false (Kebab Karnage, Lucky Ticket).")]
    public string outroLose = "SO CLOSE!";
    public Color primary = new Color(1f, 0.42f, 0.08f);
    public Color secondary = new Color(1f, 0.12f, 0.08f);
    public Color highlight = new Color(1f, 0.85f, 0.3f);
    [Tooltip("Neon TMP material for this feature's titles (same font as the default TMP font).")]
    public Material titleMaterial;
}

/// <summary>
/// A ring of chasing casino marquee bulbs around a rectangle (usually a title's text). Plain
/// helper owned by FeatureSplashFX / FeatureModeFrame - not a component. Unscaled time.
/// </summary>
public class MarqueeRing
{
    private class Bulb { public RectTransform rt; public Image core, halo; }

    private readonly List<Bulb> bulbs = new List<Bulb>();
    private RectTransform root;
    private Vector2 builtFor;
    private readonly Sprite sprite;
    private readonly int layer;

    public int Count = 22;
    public float BulbSize = 20f;
    public float ChaseSpeed = 9f;
    public Color On = new Color(1f, 0.9f, 0.5f);
    public Color Off = new Color(0.45f, 0.24f, 0.1f);
    public Color Halo = new Color(1f, 0.6f, 0.15f, 0.65f);

    public MarqueeRing(Sprite bulbSprite, int uiLayer)
    {
        sprite = bulbSprite;
        layer = uiLayer;
    }

    /// <summary>Keeps the ring sized to `size`, centred on `parent`, and steps the chase.</summary>
    public void Update(RectTransform parent, Vector2 size, float time)
    {
        if (sprite == null || parent == null) return;
        if (root == null || root.parent != parent || (size - builtFor).sqrMagnitude > 4f) Build(parent, size);

        int step = Mathf.FloorToInt(time * ChaseSpeed);
        for (int i = 0; i < bulbs.Count; i++)
        {
            bool on = (i + step) % 3 == 0;
            var b = bulbs[i];
            b.core.color = on ? On : Off;
            b.core.rectTransform.sizeDelta = Vector2.one * (on ? BulbSize : BulbSize * 0.72f);
            b.halo.enabled = on;
        }
    }

    public void SetVisible(bool visible)
    {
        if (root != null) root.gameObject.SetActive(visible);
    }

    private void Build(RectTransform parent, Vector2 size)
    {
        builtFor = size;
        if (root == null || root.parent != parent)
        {
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            var go = new GameObject("Marquee", typeof(RectTransform)) { layer = layer };
            root = (RectTransform)go.transform;
            root.SetParent(parent, false);
            var le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }
        root.anchorMin = root.anchorMax = root.pivot = new Vector2(0.5f, 0.5f);
        root.anchoredPosition = Vector2.zero;
        root.sizeDelta = size;
        root.localScale = Vector3.one;

        foreach (var b in bulbs) if (b.rt != null) UnityEngine.Object.Destroy(b.rt.gameObject);
        bulbs.Clear();

        float w = size.x, h = size.y, per = 2f * (w + h);
        for (int i = 0; i < Count; i++)
        {
            float s = (i + 0.5f) / Count * per;
            Vector2 p;
            if (s < w) p = new Vector2(-w / 2f + s, h / 2f);
            else if ((s -= w) < h) p = new Vector2(w / 2f, h / 2f - s);
            else if ((s -= h) < w) p = new Vector2(w / 2f - s, -h / 2f);
            else { s -= w; p = new Vector2(-w / 2f, -h / 2f + s); }

            var go = new GameObject("Bulb", typeof(RectTransform)) { layer = layer };
            var rt = (RectTransform)go.transform;
            rt.SetParent(root, false);
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = p;
            rt.sizeDelta = Vector2.one * BulbSize;
            var halo = FeatureFXKit.NewImage("Halo", rt, sprite, BulbSize * 2.4f, Halo, layer);
            var core = FeatureFXKit.NewImage("Core", rt, sprite, BulbSize, On, layer);
            bulbs.Add(new Bulb { rt = rt, core = core, halo = halo });
        }
    }
}

/// <summary>
/// Pooled UI star/sparkle burst: images fly out from a point, spin, shrink and fade. Plain
/// helper (call Update every frame). Unscaled time. Pooled images live under `parent` and are
/// switched off when idle, so a panel's UIPanelTween never picks them up as content.
/// </summary>
public class UIStarBurst
{
    private struct P { public Image img; public Vector2 vel; public float age, life, size, spin; }

    private readonly List<P> live = new List<P>();
    private readonly Stack<Image> pool = new Stack<Image>();
    private readonly RectTransform parent;
    private readonly Sprite sprite;
    private readonly int layer;
    public float Gravity = -900f;

    public UIStarBurst(RectTransform parent, Sprite sprite, int uiLayer)
    {
        this.parent = parent;
        this.sprite = sprite;
        layer = uiLayer;
    }

    /// <summary>Throws `count` stars out from `origin` (parent-local), tinted from `colors`.</summary>
    public void Burst(Vector2 origin, int count, Color[] colors, float speed = 900f, float size = 56f)
    {
        if (sprite == null || parent == null) return;
        for (int i = 0; i < count; i++)
        {
            var img = pool.Count > 0 ? pool.Pop() : Create();
            if (img == null) continue;
            img.gameObject.SetActive(true);
            img.rectTransform.SetAsLastSibling();
            img.rectTransform.anchoredPosition = origin;
            img.color = colors != null && colors.Length > 0 ? colors[UnityEngine.Random.Range(0, colors.Length)] : Color.white;
            float a = (i + UnityEngine.Random.value * 0.6f) / count * Mathf.PI * 2f;
            float v = speed * UnityEngine.Random.Range(0.45f, 1f);
            live.Add(new P
            {
                img = img,
                vel = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * v,
                life = UnityEngine.Random.Range(0.6f, 1.05f),
                size = size * UnityEngine.Random.Range(0.6f, 1.25f),
                spin = UnityEngine.Random.Range(-540f, 540f)
            });
        }
    }

    public void Update(float dt)
    {
        for (int i = live.Count - 1; i >= 0; i--)
        {
            var p = live[i];
            p.age += dt;
            if (p.img == null || p.age >= p.life)
            {
                if (p.img != null) { p.img.gameObject.SetActive(false); pool.Push(p.img); }
                live.RemoveAt(i);
                continue;
            }
            p.vel *= Mathf.Exp(-2.2f * dt);
            p.vel.y += Gravity * dt * 0.35f;
            var rt = p.img.rectTransform;
            rt.anchoredPosition += p.vel * dt;
            float k = p.age / p.life;
            float s = p.size * (k < 0.15f ? k / 0.15f : 1f - (k - 0.15f) / 0.85f * 0.7f);
            rt.sizeDelta = new Vector2(s, s);
            rt.localRotation = Quaternion.Euler(0f, 0f, p.spin * p.age);
            var c = p.img.color; c.a = k < 0.7f ? 1f : 1f - (k - 0.7f) / 0.3f; p.img.color = c;
            live[i] = p;
        }
    }

    public void Clear()
    {
        foreach (var p in live) if (p.img != null) { p.img.gameObject.SetActive(false); pool.Push(p.img); }
        live.Clear();
    }

    private Image Create()
    {
        var img = FeatureFXKit.NewImage("Star", parent, sprite, 40f, Color.white, layer);
        img.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
        return img;
    }
}

public static class FeatureFXKit
{
    public static Image NewImage(string name, RectTransform parent, Sprite sprite, float size, Color color, int layer)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = layer };
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = Vector2.one * size;
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    /// <summary>Size of a TMP text's actual glyphs (not its possibly screen-wide box).</summary>
    public static Vector2 TextSize(TMP_Text text)
    {
        if (text == null) return Vector2.zero;
        Vector2 s = text.GetPreferredValues(text.text, text.rectTransform.rect.width, 0f);
        return Vector2.Min(s, text.rectTransform.rect.size + new Vector2(0f, 400f));
    }

    public static Color WithAlpha(Color c, float a) { c.a = a; return c; }
}
