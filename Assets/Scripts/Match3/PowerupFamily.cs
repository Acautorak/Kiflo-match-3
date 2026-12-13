using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Build families. Every powerup belongs to one, and the family decides its color everywhere it
/// shows up (shop cards, the map's active-powerups bar, Cookie Smash, Lucky Ticket rewards).
/// Values are explicit so reordering the enum never reshuffles assets.
/// </summary>
public enum PowerupFamily
{
    None = 0,
    /// <summary>Blue - Chain Lightning.</summary>
    Storm = 1,
    /// <summary>Orange - Ignite, Last Bonfire.</summary>
    Pyro = 2,
    /// <summary>Purple - Meteors, UFO, Magnet, Combine.</summary>
    Cosmic = 3,
    /// <summary>Gold - Tension Spin, Wonky Quartet, Score Increase.</summary>
    Fortune = 4,
    /// <summary>Green - Heal, Max Health, Grace Moves, the color Hearts.</summary>
    Vitality = 5,
    /// <summary>Red - bad outcomes (e.g. a Damage scratch panel). Not used by powerups.</summary>
    Hazard = 6,
}

/// <summary>Colors, names and shared UI sprites for powerup families. Tweak the palette here.</summary>
public static class PowerupFamilyStyle
{
    public static Color ColorOf(PowerupFamily family)
    {
        switch (family)
        {
            case PowerupFamily.Storm: return new Color(0.25f, 0.72f, 1f);
            case PowerupFamily.Pyro: return new Color(1f, 0.45f, 0.16f);
            case PowerupFamily.Cosmic: return new Color(0.72f, 0.44f, 1f);
            case PowerupFamily.Fortune: return new Color(1f, 0.82f, 0.25f);
            case PowerupFamily.Vitality: return new Color(0.32f, 1f, 0.55f);
            case PowerupFamily.Hazard: return new Color(1f, 0.18f, 0.3f);
            default: return new Color(0.87f, 0.86f, 0.93f);
        }
    }

    /// <summary>Upper-case display name, e.g. "STORM". Empty for None.</summary>
    public static string NameOf(PowerupFamily family) =>
        family == PowerupFamily.None ? "" : family.ToString().ToUpperInvariant();

    /// <summary>"RRGGBB" for TMP rich text.</summary>
    public static string HexOf(PowerupFamily family) => ColorUtility.ToHtmlStringRGB(ColorOf(family));

    /// <summary>Colored family name for rich text, e.g. "&lt;color=#40B8FF&gt;STORM&lt;/color&gt;". Empty for None.</summary>
    public static string Tag(PowerupFamily family) =>
        family == PowerupFamily.None ? "" : $"<color=#{HexOf(family)}>{NameOf(family)}</color>";

    /// <summary>Wraps text in the family's color.</summary>
    public static string Colorize(string text, PowerupFamily family) => $"<color=#{HexOf(family)}>{text}</color>";

    // ---------------------------------------------------------------- shared sprites

    private static Sprite roundedFill, roundedRing;

    /// <summary>White rounded rectangle, 9-sliced - tint it with Image.color.</summary>
    public static Sprite RoundedFill => roundedFill != null ? roundedFill : (roundedFill = MakeRounded(64, 18f, 0f));

    /// <summary>White rounded outline, 9-sliced - tint it with Image.color.</summary>
    public static Sprite RoundedRing => roundedRing != null ? roundedRing : (roundedRing = MakeRounded(64, 18f, 5f));

    private static Sprite MakeRounded(int size, float radius, float ringWidth)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            name = ringWidth > 0f ? "PowerupRoundedRing" : "PowerupRoundedFill",
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            hideFlags = HideFlags.HideAndDontSave
        };
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            // Signed distance to a rounded box filling the texture (< 0 inside).
            float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
            float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
            float d = new Vector2(Mathf.Max(qx, 0f), Mathf.Max(qy, 0f)).magnitude
                      + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
            if (ringWidth > 0f) d = Mathf.Abs(d + ringWidth * 0.5f) - ringWidth * 0.5f;
            float a = Mathf.Clamp01(0.5f - d);
            px[y * size + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
        }
        tex.SetPixels32(px);
        tex.Apply(false, true);
        float b = radius + 2f;
        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        sprite.name = tex.name;
        sprite.hideFlags = HideFlags.HideAndDontSave;
        return sprite;
    }
}

/// <summary>
/// Finds a PowerupDefinition by its asset name (the id PlayerRunStats stores owned levels under).
/// Searches every loaded PowerupDefinition - the shop's pool keeps them all loaded during a run.
/// </summary>
public static class PowerupLookup
{
    private static Dictionary<string, PowerupDefinition> cache;

    public static PowerupDefinition Find(string id)
    {
        if (string.IsNullOrEmpty(id)) return null;
        if (cache != null && cache.TryGetValue(id, out var hit) && hit != null) return hit;
        Rebuild();
        return cache.TryGetValue(id, out var found) ? found : null;
    }

    private static void Rebuild()
    {
        cache = new Dictionary<string, PowerupDefinition>();
        foreach (var p in Resources.FindObjectsOfTypeAll<PowerupDefinition>())
            if (p != null && !cache.ContainsKey(p.name)) cache[p.name] = p;
    }
}
