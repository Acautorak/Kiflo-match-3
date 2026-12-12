#if UNITY_EDITOR
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Feature Neon Makeover: the casino treatment for the six madness features, each with its
/// own colour identity (Kebab fire, Free Spins royal purple, Tile Grab teal, Disco magenta,
/// Cookie amber, Lucky Ticket green - all on gold).
/// - Intro / feature panels: the plum dim becomes a spinning sunburst backdrop with rising
///   sparkles (Kiflo/UI/FeatureSplash); the title is a neon sign in the feature's colours that
///   slams in, bursts stars and wears chasing marquee bulbs (FeatureSplashFX); a short subtitle
///   says what to do; the button is shiny gold with a real label instead of "'Continue".
/// - While a feature runs: neon screen edge + chasing bulbs (FeatureModeFrame). The name/timer plaque
///   for each mode comes from Kiflo > Feature HUDs, inside the HUD bands, so nothing sits on the board.
/// - When it ends: a big neon stamp slams in ("KEBABS SMASHED!", "SPINS COMPLETE!", ...).
/// - The four pausing intros now wait 4 s before auto-continuing (was 2.5 s) so the copy can be read.
/// Safe to re-run. The slot theme re-applies it after Arrange UI / Make It Pop.
/// </summary>
public static class KifloFeatureNeon
{
    private const string FeatureFolder = "Assets/Art/UI/Features";
    private const string ShopFolder = "Assets/Art/UI/Shop";
    private const string ThemeFolder = "Assets/Art/UI/Theme";
    private const string FrameName = "FeatureFrame";
    private const float IntroReadSeconds = 4f;

    private static readonly Color Cream = new Color(1f, 0.9f, 0.95f);
    private static readonly Color GoldBtn = new Color(1f, 0.78f, 0.22f);

    private class Def
    {
        public string id, name, panel, title, subtitle, button, banner, win, lose;
        public Color a, b, c;
        public float intensity = 1f;
        public bool restoreTitle;
    }

    private static readonly Def[] Defs =
    {
        new Def { id = "kebab_karnage", name = "Kebab", panel = "KebabPanel",
            title = "KEBAB KARNAGE!", subtitle = "Kebabs are falling from the sky - tap them to smash them before they land!",
            button = "LET'S GO!", banner = "", win = "KEBABS SMASHED!", lose = "KEBAB'D!",
            a = new Color(1f, 0.42f, 0.08f), b = new Color(1f, 0.12f, 0.08f), c = new Color(1f, 0.85f, 0.3f) },
        new Def { id = "free_spins", name = "Free Spins", panel = "SpinsIntroPanel",
            title = "FREE SPINS!", subtitle = "Hit SPIN and watch the reels go wild!",
            button = "SPIN IT!", banner = "", win = "SPINS COMPLETE!", lose = "SPINS COMPLETE!",
            a = new Color(0.6f, 0.25f, 1f), b = new Color(1f, 0.78f, 0.2f), c = new Color(1f, 0.95f, 0.7f) },
        new Def { id = "tile_collector", name = "Tile Grab", panel = "CollectTilesPanel",
            title = "TILE GRAB!", subtitle = "Tap tiles to grab them - quick, the clock is ticking!",
            button = "GRAB 'EM!", banner = "", win = "TILES GRABBED!", lose = "TILES GRABBED!",
            a = new Color(0.1f, 0.9f, 0.85f), b = new Color(0.55f, 1f, 0.3f), c = new Color(0.85f, 1f, 1f) },
        new Def { id = "disco_dance_disco", name = "Disco", panel = "DiscoPanel",
            title = "DISCO DANCE DISCO!", subtitle = "Bonus points on every match while the music plays!",
            button = "DANCE!", banner = "", win = "WHAT A PARTY!", lose = "WHAT A PARTY!",
            a = new Color(1f, 0.2f, 0.8f), b = new Color(0.25f, 0.85f, 1f), c = new Color(1f, 0.9f, 1f) },
        new Def { id = "cookie_smash", name = "Cookie", panel = "CookiePanel",
            title = "SMASH THE COOKIE!", subtitle = null,
            button = "COLLECT!", banner = "", win = "FORTUNE FOUND!", lose = "FORTUNE FOUND!", // full-screen panel already titled - no banner
            a = new Color(1f, 0.68f, 0.25f), b = new Color(0.75f, 0.35f, 0.12f), c = new Color(1f, 0.92f, 0.7f),
            intensity = 0.6f, restoreTitle = true }, // its title doubles as the fortune text later
        new Def { id = "lucky_scratch_ticket", name = "Lucky Ticket", panel = "LuckyTicketPanel",
            title = "SCRATCH & WIN!", subtitle = null,
            button = "CASH OUT", banner = "", win = "TICKET CASHED!", lose = "BETTER LUCK NEXT TIME!", // LuckyTicketFX swaps it to COLLECT! at the end
            a = new Color(0.25f, 1f, 0.45f), b = new Color(1f, 0.82f, 0.25f), c = new Color(0.9f, 1f, 0.85f),
            intensity = 0.6f },
    };

    [MenuItem("Kiflo/Feature Neon Makeover")]
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    /// <summary>The neon title material of one feature (created if needed) - shared with the Lucky Ticket makeover.</summary>
    public static Material ThemeTextMaterial(string featureId)
    {
        foreach (var d in Defs)
            if (d.id == featureId) return NeonFor(d);
        return null;
    }

    private static Material NeonFor(Def d) => KifloShopNeon.NeonTextMaterial($"Feature {d.name}",
        new Color(d.b.r * 0.5f, d.b.g * 0.5f, d.b.b * 0.5f, 1f),
        new Color(d.a.r, d.a.g, d.a.b, 0.9f),
        new Color(d.b.r * 0.3f, d.b.g * 0.3f, d.b.b * 0.3f, 0.75f));

    public static bool IsApplied(Transform canvasRoot) =>
        canvasRoot != null && canvasRoot.Find(FrameName)?.GetComponent<FeatureModeFrame>() != null;

    public static string Apply()
    {
        var card = KifloShopNeon.ImportSprite($"{ShopFolder}/ui_card_gold.png", new Vector4(56, 56, 56, 56));
        var edge = KifloShopNeon.ImportSprite($"{ShopFolder}/neon_edge.png", new Vector4(64, 64, 64, 64));
        var bulb = KifloShopNeon.ImportSprite($"{ShopFolder}/bulb.png", Vector4.zero);
        var button = KifloShopNeon.ImportSprite($"{ThemeFolder}/ui_button.png", new Vector4(40, 40, 40, 40));
        var star = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/UI/fx_ui_star.png");
        var ring = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/UI/fx_ui_ring.png");
        if (card == null || edge == null || bulb == null || button == null)
            return "[Kiflo] Feature neon: gold card / neon edge / bulb / button sprites missing in Assets/Art/UI/Shop and Theme.";
        if (Shader.Find("Kiflo/UI/FeatureSplash") == null)
            return "[Kiflo] Feature neon: shader Kiflo/UI/FeatureSplash not found - let Unity finish importing Assets/Shaders first.";

        var root = FindUiRoot();
        if (root == null) return "[Kiflo] Feature neon: no Canvas with HUD_Top in the open scene.";

        EnsureFolder(FeatureFolder);
        var shiny = KifloShopNeon.GetMaterial($"{ShopFolder}/Shop Shiny.mat", "Kiflo/UI/Shiny");
        var log = new StringBuilder("[Kiflo] Feature neon makeover:\n");
        var themes = new FeatureTheme[Defs.Length];

        for (int i = 0; i < Defs.Length; i++)
        {
            var d = Defs[i];
            var neon = NeonFor(d);
            themes[i] = new FeatureTheme
            {
                featureId = d.id, bannerTitle = d.banner, outroWin = d.win, outroLose = d.lose,
                primary = d.a, secondary = d.b, highlight = d.c, titleMaterial = neon
            };

            var panel = root.Find(d.panel) as RectTransform;
            if (panel == null) { log.AppendLine($"  ! {d.panel} not found - skipped"); continue; }
            log.AppendLine("  " + SkinPanel(panel, d, neon, bulb, star, button, shiny));
        }

        log.AppendLine("  " + SkinInFeatureHud(root, themes));
        log.AppendLine("  " + SetupFrame(root, themes, edge, bulb, card, star, ring, shiny));

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return log.Append("  Save the scene (Ctrl+S).").ToString();
    }

    // ------------------------------------------------------------------ panels

    private static string SkinPanel(RectTransform panel, Def d, Material neon, Sprite bulb, Sprite star, Sprite button, Material shiny)
    {
        // Backdrop: the panel's own Image keeps its sprite/colour (the slot theme's plum dim) and
        // gets this feature's splash material on top.
        var bg = panel.GetComponent<Image>();
        if (bg != null)
        {
            var mat = SplashMaterial(d);
            Undo.RecordObject(bg, "Feature neon");
            bg.material = mat;
        }

        // Title = first text that isn't part of a button or the cookie/powerup bits.
        // Button = the panel's own Continue-style button (named "...Button"), not e.g. a scratch card.
        TMP_Text title = null;
        Button btn = null, anyBtn = null;
        foreach (Transform c in panel)
        {
            if (c.name == "Cookie" || c.name == "PowerupButton" || c.name == "Subtitle") continue;
            if (c.TryGetComponent(out Button b))
            {
                if (btn == null && c.name.Contains("Button")) btn = b;
                if (anyBtn == null) anyBtn = b;
                continue;
            }
            if (title == null && c.TryGetComponent(out TMP_Text t)) title = t;
        }
        if (btn == null) btn = anyBtn;

        if (title != null)
        {
            Undo.RecordObject(title, "Feature neon");
            title.text = d.title;
            if (neon != null) title.fontSharedMaterial = neon;
            title.enableVertexGradient = false;
            title.color = Color.white;
            EditorUtility.SetDirty(title);
        }

        string sub = "";
        if (title != null && !string.IsNullOrEmpty(d.subtitle))
        {
            EnsureSubtitle(panel, title, d.subtitle);
            sub = ", subtitle";
        }
        else
        {
            var old = panel.Find("Subtitle");
            if (old != null) Undo.DestroyObjectImmediate(old.gameObject);
        }

        if (btn != null) SkinButton(btn, button, shiny, d.button);

        // Runtime splash
        var fx = panel.GetComponent<FeatureSplashFX>();
        if (fx == null) fx = Undo.AddComponent<FeatureSplashFX>(panel.gameObject);
        var so = new SerializedObject(fx);
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("backdrop").objectReferenceValue = bg;
        so.FindProperty("primary").colorValue = d.a;
        so.FindProperty("secondary").colorValue = d.b;
        so.FindProperty("highlight").colorValue = d.c;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("starSprite").objectReferenceValue = star;
        so.FindProperty("restoreTitleOnEnable").boolValue = d.restoreTitle;
        so.ApplyModifiedProperties();

        // Give the pausing intros time to be read.
        string wait = "";
        foreach (var mb in panel.GetComponents<MonoBehaviour>())
        {
            if (mb == null) continue;
            var mso = new SerializedObject(mb);
            var p = mso.FindProperty("autoDismissAfter");
            if (p == null || p.propertyType != SerializedPropertyType.Float) continue;
            if (p.floatValue > 0f && p.floatValue < IntroReadSeconds)
            {
                p.floatValue = IntroReadSeconds;
                mso.ApplyModifiedProperties();
                wait = $", auto-continue {IntroReadSeconds:0}s";
            }
        }

        return $"{d.panel}: {d.title} sunburst, neon title + marquee{sub}, gold '{d.button}' button{wait}";
    }

    private static Material SplashMaterial(Def d)
    {
        string path = $"{FeatureFolder}/Feature Splash {d.name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(Shader.Find("Kiflo/UI/FeatureSplash")) { name = $"Feature Splash {d.name}" };
        mat.shader = Shader.Find("Kiflo/UI/FeatureSplash");
        mat.SetColor("_ColorA", d.a);
        mat.SetColor("_ColorB", d.b);
        mat.SetColor("_ColorC", d.c);
        mat.SetFloat("_Intensity", d.intensity);
        mat.SetVector("_Center", new Vector4(0.5f, 0.85f, 0f, 0f));
        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void EnsureSubtitle(RectTransform panel, TMP_Text title, string text)
    {
        var t = panel.Find("Subtitle") as RectTransform;
        TMP_Text sub;
        if (t == null)
        {
            var go = new GameObject("Subtitle", typeof(RectTransform)) { layer = 5 };
            Undo.RegisterCreatedObjectUndo(go, "Feature subtitle");
            t = (RectTransform)go.transform;
            t.SetParent(panel, false);
            sub = go.AddComponent<TextMeshProUGUI>();
        }
        else
        {
            sub = t.GetComponent<TMP_Text>();
            if (sub == null) sub = t.gameObject.AddComponent<TextMeshProUGUI>();
        }

        t.SetSiblingIndex(title.transform.GetSiblingIndex() + 1); // right under the title

        // Hang it just below the title's box.
        var tr = title.rectTransform;
        float top = tr.anchorMin.y < tr.anchorMax.y - 0.01f ? tr.anchorMin.y - 0.005f : 0.775f;
        t.anchorMin = new Vector2(0f, Mathf.Max(0f, top - 0.085f));
        t.anchorMax = new Vector2(1f, top);
        t.pivot = new Vector2(0.5f, 1f);
        t.offsetMin = new Vector2(90f, 0f);
        t.offsetMax = new Vector2(-90f, 0f);

        Undo.RecordObject(sub, "Feature subtitle");
        sub.text = text;
        sub.font = title.font;
        sub.fontSharedMaterial = title.font != null ? title.font.material : sub.fontSharedMaterial;
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 30f;
        sub.fontSizeMax = 48f;
        sub.fontStyle = FontStyles.Bold;
        sub.alignment = TextAlignmentOptions.Top;
        sub.color = Cream;
        sub.enableVertexGradient = false;
        sub.raycastTarget = false;
        var le = t.GetComponent<LayoutElement>();
        if (le == null) le = t.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        EditorUtility.SetDirty(sub);
    }

    private static void SkinButton(Button b, Sprite sprite, Material shiny, string label)
    {
        if (b.targetGraphic is Image img)
        {
            Undo.RecordObject(img, "Feature neon");
            img.sprite = sprite;
            img.type = Image.Type.Sliced;
            float h = ((RectTransform)b.transform).rect.height;
            img.pixelsPerUnitMultiplier = Mathf.Max(1f, 88f / Mathf.Max(1f, h));
            img.color = GoldBtn;
            img.material = shiny;
        }
        foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
        {
            Undo.RecordObject(t, "Feature neon");
            if (!string.IsNullOrEmpty(label)) t.text = label;
            t.enableVertexGradient = false;
            t.color = Color.white;
            EditorUtility.SetDirty(t);
            break; // the button's label
        }
    }

    // ------------------------------------------------------------------ in-feature HUD bits

    private static string SkinInFeatureHud(Transform root, FeatureTheme[] themes)
    {
        int n = 0;
        var spins = root.Find("FreeSpinsPanel/FreeSpinsRemaining")?.GetComponent<TMP_Text>();
        var spinsTheme = System.Array.Find(themes, x => x.featureId == "free_spins");
        if (spins != null && spinsTheme?.titleMaterial != null)
        {
            Undo.RecordObject(spins, "Feature neon");
            spins.fontSharedMaterial = spinsTheme.titleMaterial;
            spins.enableVertexGradient = false;
            spins.color = Color.white;
            n++;
        }

        var tile = root.Find("TileCollectPanel");
        var tileTheme = System.Array.Find(themes, x => x.featureId == "tile_collector");
        if (tile != null && tileTheme?.titleMaterial != null)
            foreach (Transform c in tile)
            {
                if (!c.TryGetComponent(out TMP_Text t)) continue;
                Undo.RecordObject(t, "Feature neon");
                t.text = "TAP TO GRAB!";
                t.fontSharedMaterial = tileTheme.titleMaterial;
                t.enableVertexGradient = false;
                t.color = Color.white;
                n++;
                break;
            }
        return $"In-feature HUD: {n} label(s) in neon (spins left, TAP TO GRAB!)";
    }

    // ------------------------------------------------------------------ frame

    private static string SetupFrame(Transform root, FeatureTheme[] themes, Sprite edge, Sprite bulb, Sprite card,
                                     Sprite star, Sprite ring, Material shiny)
    {
        var t = root.Find(FrameName) as RectTransform;
        if (t == null)
        {
            var go = new GameObject(FrameName, typeof(RectTransform)) { layer = 5 };
            Undo.RegisterCreatedObjectUndo(go, "Feature frame");
            t = (RectTransform)go.transform;
            t.SetParent(root, false);
        }
        t.SetAsLastSibling();
        t.anchorMin = Vector2.zero;
        t.anchorMax = Vector2.one;
        t.offsetMin = t.offsetMax = Vector2.zero;
        t.localScale = Vector3.one;

        var frame = t.GetComponent<FeatureModeFrame>();
        if (frame == null) frame = Undo.AddComponent<FeatureModeFrame>(t.gameObject);
        var so = new SerializedObject(frame);
        var arr = so.FindProperty("themes");
        arr.arraySize = themes.Length;
        for (int i = 0; i < themes.Length; i++)
        {
            var e = arr.GetArrayElementAtIndex(i);
            var th = themes[i];
            e.FindPropertyRelative("featureId").stringValue = th.featureId;
            e.FindPropertyRelative("bannerTitle").stringValue = th.bannerTitle;
            e.FindPropertyRelative("outroWin").stringValue = th.outroWin;
            e.FindPropertyRelative("outroLose").stringValue = th.outroLose;
            e.FindPropertyRelative("primary").colorValue = th.primary;
            e.FindPropertyRelative("secondary").colorValue = th.secondary;
            e.FindPropertyRelative("highlight").colorValue = th.highlight;
            e.FindPropertyRelative("titleMaterial").objectReferenceValue = th.titleMaterial;
        }
        so.FindProperty("edgeSprite").objectReferenceValue = edge;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("cardSprite").objectReferenceValue = card;
        so.FindProperty("starSprite").objectReferenceValue = star;
        so.FindProperty("ringSprite").objectReferenceValue = ring;
        so.FindProperty("shinyMaterial").objectReferenceValue = shiny;
        so.ApplyModifiedProperties();
        return $"{FrameName}: neon edge, chasing bulbs and name banner while a feature runs; outro stamp when it ends ({themes.Length} themes)";
    }

    // ------------------------------------------------------------------ utils

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        string parent = System.IO.Path.GetDirectoryName(path).Replace('\\', '/');
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, System.IO.Path.GetFileName(path));
    }

    private static Transform FindUiRoot()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("HUD_Top") != null) return c.transform;
        return null;
    }
}
#endif
