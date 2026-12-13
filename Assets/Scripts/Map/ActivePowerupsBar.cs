using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Strip on the map screen showing every powerup the player owns this run: one chip per powerup,
/// framed in its family color (see PowerupFamilyStyle) with its icon and level. Tap a chip to read
/// what it does in the info line above the chips; tap it again to go back to the hint.
///
/// MapScreenUI builds one automatically along the bottom of the map panel (see
/// MapScreenUI.autoBuildPowerupsBar) and calls Refresh() whenever the map opens. Consumables
/// (repeatable powerups like Heal) aren't shown - they aren't "active".
/// </summary>
public class ActivePowerupsBar : MonoBehaviour
{
    [SerializeField] private RectTransform chipRow;
    [SerializeField] private TMP_Text infoText;

    [Header("Look")]
    [Min(20f)] [SerializeField] private float maxChipSize = 92f;
    [Min(0f)] [SerializeField] private float chipSpacing = 14f;
    [SerializeField] private Color chipFillBase = new Color(0.09f, 0.03f, 0.11f, 0.95f);
    [Range(0f, 1f)] [SerializeField] private float chipFillTint = 0.22f;
    [Min(1f)] [SerializeField] private float selectedScale = 1.12f;
    [SerializeField] private Color infoColor = new Color(0.86f, 0.82f, 0.95f, 0.8f);

    [Header("Text")]
    [SerializeField] private string hintText = "ACTIVE POWERUPS  ·  tap one for details";
    [SerializeField] private string emptyText = "No powerups yet  ·  shops sell them";

    private class Chip
    {
        public PowerupDefinition def;
        public int level;
        public RectTransform rt;
    }

    private readonly List<Chip> chips = new List<Chip>();
    private Chip selected;
    private PlayerRunStats stats;
    private TMP_Text fontSource;

    // ---------------------------------------------------------------- building

    /// <summary>Builds a bar under `parent` between the given anchors. `fontSource` (optional) lends
    /// its font so the bar matches the rest of the screen.</summary>
    public static ActivePowerupsBar Create(RectTransform parent, Vector2 anchorMin, Vector2 anchorMax, TMP_Text fontSource)
    {
        var go = new GameObject("ActivePowerupsBar", typeof(RectTransform)) { layer = parent.gameObject.layer };
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        rt.anchorMin = anchorMin;
        rt.anchorMax = anchorMax;
        rt.offsetMin = rt.offsetMax = Vector2.zero;

        var bg = go.AddComponent<Image>();
        bg.sprite = PowerupFamilyStyle.RoundedFill;
        bg.type = Image.Type.Sliced;
        bg.color = new Color(0.05f, 0.01f, 0.07f, 0.72f);
        bg.raycastTarget = false;

        var bar = go.AddComponent<ActivePowerupsBar>();
        bar.fontSource = fontSource;

        var info = NewText("Info", rt, fontSource);
        Stretch(info.rectTransform, new Vector2(0.03f, 0.64f), new Vector2(0.97f, 0.97f));
        info.alignment = TextAlignmentOptions.Center;
        info.enableAutoSizing = true;
        info.fontSizeMin = 14f;
        info.fontSizeMax = 30f;
        info.color = bar.infoColor;
        bar.infoText = info;

        var row = new GameObject("Chips", typeof(RectTransform)) { layer = go.layer };
        var rowRt = (RectTransform)row.transform;
        rowRt.SetParent(rt, false);
        Stretch(rowRt, new Vector2(0.02f, 0.06f), new Vector2(0.98f, 0.62f));
        bar.chipRow = rowRt;

        go.transform.SetAsLastSibling(); // draw over the map scroll area
        return bar;
    }

    private void OnEnable()
    {
        EventBus.Subscribe<PlayerStatsChangedEvent>(HandleStatsChanged);
        Refresh();
    }

    private void OnDisable() => EventBus.Unsubscribe<PlayerStatsChangedEvent>(HandleStatsChanged);

    private void HandleStatsChanged(PlayerStatsChangedEvent evt)
    {
        if (isActiveAndEnabled) Refresh();
    }

    private void OnRectTransformDimensionsChange()
    {
        if (chips.Count > 0) LayoutChips();
    }

    // ---------------------------------------------------------------- content

    /// <summary>Rebuilds the chips from PlayerRunStats' owned levels.</summary>
    public void Refresh()
    {
        if (chipRow == null) return;
        if (stats == null) stats = FindAnyObjectByType<PlayerRunStats>();

        string keepSelected = selected != null && selected.def != null ? selected.def.name : null;
        foreach (var c in chips)
            if (c.rt != null) Destroy(c.rt.gameObject);
        chips.Clear();
        selected = null;

        var owned = new List<(PowerupDefinition def, int level)>();
        if (stats != null)
        {
            foreach (var entry in stats.PowerupLevels)
            {
                if (entry.level <= 0) continue;
                var def = PowerupLookup.Find(entry.id);
                if (def == null || def.repeatable) continue; // consumables aren't "active"
                owned.Add((def, entry.level));
            }
        }

        // Group by family, then alphabetically, so builds read as blocks of color.
        owned.Sort((a, b) =>
        {
            int f = ((int)a.def.family).CompareTo((int)b.def.family);
            return f != 0 ? f : string.CompareOrdinal(a.def.title, b.def.title);
        });

        foreach (var (def, level) in owned)
        {
            var chip = BuildChip(def, level);
            chips.Add(chip);
            if (def.name == keepSelected) selected = chip;
        }

        LayoutChips();
        UpdateInfo();
    }

    private Chip BuildChip(PowerupDefinition def, int level)
    {
        Color fam = def.FamilyColor;

        var go = new GameObject(def.name, typeof(RectTransform)) { layer = gameObject.layer };
        var rt = (RectTransform)go.transform;
        rt.SetParent(chipRow, false);
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);

        // Body: dark rounded tile with a hint of the family color. Doubles as the tap target.
        var fill = go.AddComponent<Image>();
        fill.sprite = PowerupFamilyStyle.RoundedFill;
        fill.type = Image.Type.Sliced;
        fill.color = Color.Lerp(chipFillBase, fam, chipFillTint);

        var chip = new Chip { def = def, level = level, rt = rt };
        var button = go.AddComponent<Button>();
        button.transition = Selectable.Transition.None;
        button.targetGraphic = fill;
        button.onClick.AddListener(() => Select(chip));

        // Family-colored neon frame that breathes (NeonPulse).
        var ring = NewImage("Frame", rt, PowerupFamilyStyle.RoundedRing, fam);
        ring.type = Image.Type.Sliced;
        Stretch(ring.rectTransform, Vector2.zero, Vector2.one);
        ring.gameObject.AddComponent<NeonPulse>().SetColor(fam);

        if (def.icon != null)
        {
            var icon = NewImage("Icon", rt, def.icon, Color.white);
            icon.preserveAspect = true;
            Stretch(icon.rectTransform, new Vector2(0.16f, 0.16f), new Vector2(0.84f, 0.84f));
        }
        else
        {
            var letter = NewText("Initial", rt, fontSource);
            Stretch(letter.rectTransform, Vector2.zero, Vector2.one);
            letter.alignment = TextAlignmentOptions.Center;
            letter.enableAutoSizing = true;
            letter.fontSizeMax = 60f;
            letter.text = string.IsNullOrEmpty(def.title) ? "?" : def.title.Substring(0, 1);
            letter.color = fam;
        }

        // Level pill in the bottom-right corner: family color, dark text.
        bool maxed = level >= def.LevelCount;
        var pill = NewImage("Level", rt, PowerupFamilyStyle.RoundedFill, fam);
        pill.type = Image.Type.Sliced;
        pill.pixelsPerUnitMultiplier = 2f; // tighter corners on a small pill
        Stretch(pill.rectTransform, new Vector2(maxed ? 0.32f : 0.46f, -0.1f), new Vector2(1.08f, 0.3f));
        var pillText = NewText("Text", pill.rectTransform, fontSource);
        Stretch(pillText.rectTransform, Vector2.zero, Vector2.one);
        pillText.alignment = TextAlignmentOptions.Center;
        pillText.enableAutoSizing = true;
        pillText.fontSizeMin = 8f;
        pillText.fontSizeMax = 24f;
        pillText.fontStyle = FontStyles.Bold;
        pillText.color = new Color(0.08f, 0.02f, 0.1f);
        pillText.text = maxed ? "MAX" : $"Lv{level}";

        return chip;
    }

    private void LayoutChips()
    {
        if (chipRow == null || chips.Count == 0) return;
        var r = chipRow.rect;
        int n = chips.Count;
        float size = Mathf.Min(maxChipSize, r.height, (r.width - chipSpacing * (n - 1)) / n);
        size = Mathf.Max(8f, size);
        float total = n * size + (n - 1) * chipSpacing;
        float x = -total * 0.5f + size * 0.5f;
        foreach (var c in chips)
        {
            c.rt.sizeDelta = new Vector2(size, size);
            c.rt.anchoredPosition = new Vector2(x, 0f);
            c.rt.localScale = Vector3.one * (c == selected ? selectedScale : 1f);
            x += size + chipSpacing;
        }
    }

    private void Select(Chip chip)
    {
        selected = selected == chip ? null : chip;
        LayoutChips();
        UpdateInfo();
    }

    private void UpdateInfo()
    {
        if (infoText == null) return;
        if (selected == null || selected.def == null)
        {
            infoText.text = chips.Count == 0 ? emptyText : hintText;
            return;
        }

        var d = selected.def;
        string level = selected.level >= d.LevelCount ? "MAX" : $"Lv {selected.level}/{d.LevelCount}";
        infoText.text = $"<b>{PowerupFamilyStyle.Colorize(d.title, d.family)}</b>  {level}  " +
                        $"<size=75%>{PowerupFamilyStyle.Tag(d.family)}</size>\n" +
                        $"<size=85%>{d.DescriptionForLevel(selected.level)}</size>";
    }

    // ---------------------------------------------------------------- helpers

    private static Image NewImage(string name, RectTransform parent, Sprite sprite, Color color)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent, false);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static TextMeshProUGUI NewText(string name, RectTransform parent, TMP_Text fontSource)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = parent.gameObject.layer };
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (fontSource != null && fontSource.font != null)
        {
            t.font = fontSource.font;
            t.fontSharedMaterial = fontSource.fontSharedMaterial;
        }
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.richText = true;
        return t;
    }

    private static void Stretch(RectTransform rt, Vector2 min, Vector2 max)
    {
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
