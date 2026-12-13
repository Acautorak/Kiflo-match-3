using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// A gold casino plaque that hugs a text (the in-game goal): resizes to the text whenever it
/// changes, sits centred behind it, and is ringed with small chasing marquee bulbs.
/// The plaque's own look (gold card, shine, neon edge) comes from its Image/material and children.
/// Set up by Kiflo > HUD Neon Makeover.
/// </summary>
[DisallowMultipleComponent]
[RequireComponent(typeof(RectTransform))]
public class NeonPlaque : MonoBehaviour
{
    [SerializeField] private TMP_Text target;
    [Tooltip("Space between the text and the plaque edge.")]
    [SerializeField] private Vector2 padding = new Vector2(56f, 20f);
    [SerializeField] private Vector2 minSize = new Vector2(320f, 90f);
    [Tooltip("Room kept between the plaque and the top of its parent (the HUD band / screen edge) for the neon edge and bulbs.")]
    [SerializeField] private float edgeRoom = 30f;

    [Header("Marquee bulbs")]
    [SerializeField] private Sprite bulbSprite;
    [SerializeField] private float bulbSpacing = 46f;
    [SerializeField] private float bulbSize = 15f;
    [SerializeField] private float chaseSpeed = 6f;
    [SerializeField] private Color bulbOn = new Color(1f, 0.88f, 0.45f);
    [SerializeField] private Color bulbOff = new Color(0.5f, 0.28f, 0.1f);
    [SerializeField] private Color bulbHalo = new Color(1f, 0.6f, 0.15f, 0.6f);

    private RectTransform rt;
    private CanvasGroup group;
    private Vector2 size, bulbsFor;
    private RectTransform bulbRoot;
    private readonly List<(Image core, Image halo)> bulbs = new List<(Image, Image)>();

    private void Awake() => rt = (RectTransform)transform;

    private void LateUpdate()
    {
        if (target == null) return;

        // The plaque is a sibling of its text, so it doesn't vanish when the text is switched off
        // (e.g. Free Spins / Lucky Ticket hide the goal) - fade it with the text instead of leaving
        // an empty gold box behind.
        if (group == null)
        {
            group = GetComponent<CanvasGroup>();
            if (group == null) group = gameObject.AddComponent<CanvasGroup>(); // explicit: ?? skips Unity's fake-null
        }
        float want = target.gameObject.activeInHierarchy && !string.IsNullOrEmpty(target.text) ? 1f : 0f;
        group.alpha = Mathf.MoveTowards(group.alpha, want, Time.unscaledDeltaTime * 6f);
        group.blocksRaycasts = false;
        if (want == 0f) return;

        var trt = target.rectTransform;
        Vector3 centre = trt.localPosition + (Vector3)Vector2.Scale(trt.rect.center, trt.localScale); // plaque is a sibling of the text
        Vector2 box = trt.rect.size;

        // Fit inside the text's box AND below the top of the parent (HUD band), leaving room for the
        // neon edge + bulbs - the band shrinks when the board is tall, and the plaque used to poke
        // off the top of the screen.
        float maxH = box.y;
        if (rt.parent is RectTransform prt) maxH = Mathf.Min(maxH, 2f * (prt.rect.yMax - edgeRoom - centre.y));
        maxH = Mathf.Max(maxH, 36f);
        float maxW = Mathf.Max(box.x, minSize.x);

        // The text auto-sizes inside the plaque's padding (margins), so it can never run past the
        // plaque's edges.
        float padY = Mathf.Min(padding.y, maxH * 0.2f);
        var margin = new Vector4(padding.x, Mathf.Max(0f, (box.y - maxH) * 0.5f) + padY, padding.x,
                                 Mathf.Max(0f, (box.y - maxH) * 0.5f) + padY);
        if ((target.margin - margin).sqrMagnitude > 0.25f) target.margin = margin;

        // Hug what's actually rendered (re-checked every frame: auto-size changes with the band).
        Vector2 tb = target.textBounds.size;
        size = new Vector2(Mathf.Clamp(tb.x + padding.x * 2f, minSize.x, maxW),
                           Mathf.Clamp(tb.y + padY * 2f, Mathf.Min(minSize.y, maxH), maxH));

        // Centre on the text (snap to 8-unit steps so bulbs don't rebuild every digit).
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.localPosition = centre;
        Vector2 snapped = new Vector2(Mathf.Min(Mathf.Ceil(size.x / 8f) * 8f, maxW), Mathf.Min(Mathf.Ceil(size.y / 8f) * 8f, maxH));
        rt.sizeDelta = snapped;
        if ((snapped - bulbsFor).sqrMagnitude > 1f) BuildBulbs(snapped);

        int step = Mathf.FloorToInt(Time.unscaledTime * chaseSpeed);
        for (int i = 0; i < bulbs.Count; i++)
        {
            bool on = (i + step) % 3 == 0;
            bulbs[i].core.color = on ? bulbOn : bulbOff;
            bulbs[i].core.rectTransform.sizeDelta = Vector2.one * (on ? bulbSize : bulbSize * 0.7f);
            bulbs[i].halo.enabled = on;
        }
    }

    private void BuildBulbs(Vector2 s)
    {
        bulbsFor = s;
        if (bulbSprite == null) return;
        if (bulbRoot == null)
        {
            var go = new GameObject("Bulbs", typeof(RectTransform));
            go.layer = gameObject.layer;
            bulbRoot = (RectTransform)go.transform;
            bulbRoot.SetParent(transform, false);
            var le = go.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
        }
        bulbRoot.SetAsLastSibling();
        bulbRoot.anchorMin = bulbRoot.anchorMax = new Vector2(0.5f, 0.5f);
        bulbRoot.sizeDelta = s;
        bulbRoot.anchoredPosition = Vector2.zero;

        foreach (var b in bulbs) if (b.core != null) Destroy(b.core.transform.parent.gameObject);
        bulbs.Clear();

        float w = s.x, h = s.y, per = 2f * (w + h);
        int n = Mathf.Max(8, Mathf.RoundToInt(per / Mathf.Max(10f, bulbSpacing)));
        for (int i = 0; i < n; i++)
        {
            float d = (i + 0.5f) / n * per;
            Vector2 p;
            if (d < w) p = new Vector2(-w / 2f + d, h / 2f);
            else if ((d -= w) < h) p = new Vector2(w / 2f, h / 2f - d);
            else if ((d -= h) < w) p = new Vector2(w / 2f - d, -h / 2f);
            else { d -= w; p = new Vector2(-w / 2f, -h / 2f + d); }

            var holder = new GameObject("Bulb", typeof(RectTransform));
            holder.layer = gameObject.layer;
            var hrt = (RectTransform)holder.transform;
            hrt.SetParent(bulbRoot, false);
            hrt.anchoredPosition = p;
            hrt.sizeDelta = Vector2.one * bulbSize;
            var halo = NewImage(hrt, bulbSize * 2.4f, bulbHalo);
            var core = NewImage(hrt, bulbSize, bulbOn);
            bulbs.Add((core, halo));
        }
    }

    private Image NewImage(RectTransform parent, float s, Color c)
    {
        var go = new GameObject("img", typeof(RectTransform));
        go.layer = gameObject.layer;
        var r = (RectTransform)go.transform;
        r.SetParent(parent, false);
        r.sizeDelta = Vector2.one * s;
        var img = go.AddComponent<Image>();
        img.sprite = bulbSprite;
        img.color = c;
        img.raycastTarget = false;
        return img;
    }
}
