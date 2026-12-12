#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Apply Slot Theme to UI: re-skins the UI to match the plum board.
/// - Full screens (map, shop, run summary, run complete): the board's plum panel + its charcoal frame.
/// - Dims (Game Over, feature intros, Lucky Ticket): plum panel, slightly see-through.
/// - Cards (tutorial popup, shop offers): plum card with charcoal frame and a gold inner line.
/// - Buttons: glossy slot buttons - hot orange by default, gold SPIN, green Buy, magenta Reroll,
///   dark red Leave.
/// - Text: the old cool blue-grey body text turns warm cream; the Bold text material gets a plum outline.
/// Runs automatically at the end of Arrange UI and Make It Pop, so the theme survives re-running them.
/// </summary>
public static class KifloSlotTheme
{
    private const string ThemeFolder = "Assets/Art/UI/Theme";
    private const string BoardFolder = "Assets/Art/Board";
    private const string ShopSlotPrefab = "Assets/Prefabs/ShopOfferSlot.prefab";

    public static readonly Color Orange = new Color(1f, 0.52f, 0.12f);
    public static readonly Color GoldBtn = new Color(1f, 0.78f, 0.22f);
    public static readonly Color Green = new Color(0.35f, 0.8f, 0.35f);
    public static readonly Color Magenta = new Color(0.85f, 0.3f, 0.75f);
    public static readonly Color DarkRed = new Color(0.62f, 0.2f, 0.22f);
    private static readonly Color Cream = new Color(1f, 0.89f, 0.92f);
    private static readonly Color PlumDim = new Color(0.14f, 0.03f, 0.08f, 0.8f);
    private static readonly Color PlumOutline = new Color(0.17f, 0.04f, 0.1f, 1f);

    private static readonly string[] FullScreens = { "MapPanel", "ShopScreen", "RunSummaryPanel/Root", "RunCompletePanel" };
    private static readonly (string path, float alpha)[] Dims =
    {
        ("Game Over", 0.9f), ("KebabPanel", 0.9f), ("SpinsIntroPanel", 0.9f), ("CollectTilesPanel", 0.9f),
        ("DiscoPanel", 0.9f), ("CookiePanel", 0.9f), ("LuckyTicketPanel", 0.75f)
    };
    private static readonly HashSet<string> SkipButtons = new HashSet<string> { "PowerupButton" };

    private static Sprite panel, frame, card, button;

    // [MenuItem("Kiflo/Apply Slot Theme to UI")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void ApplyMenu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    /// <summary>Applies the theme to the open scene + shop card prefab. Returns a log summary.</summary>
    public static string Apply()
    {
        var log = new StringBuilder("[Kiflo] Slot theme:\n");
        panel = ImportSprite($"{BoardFolder}/board_panel.png", Vector4.zero);
        frame = ImportSprite($"{BoardFolder}/board_frame.png", new Vector4(72, 72, 72, 72));
        card = ImportSprite($"{ThemeFolder}/ui_card.png", new Vector4(56, 56, 56, 56));
        button = ImportSprite($"{ThemeFolder}/ui_button.png", new Vector4(40, 40, 40, 40));
        if (panel == null || frame == null || card == null || button == null)
            return log.Append("  ! Theme sprites missing - run Set Up Board Backdrop first (it brings the board panel/frame) and check Assets/Art/UI/Theme.").ToString();

        var root = FindUiRoot();
        if (root == null) return log.Append("  ! No Canvas with HUD_Top found in the open scene.").ToString();

        int screens = 0, dims = 0, buttons = 0, texts = 0;
        var shopScreen = root.Find("ShopScreen");
        bool shopIsNeon = KifloShopNeon.IsApplied(shopScreen); // the neon makeover owns the shop's look
        var mapPanel = root.Find("MapPanel");
        bool mapIsNeon = KifloMapCutout.IsApplied(mapPanel);

        foreach (var path in FullScreens)
        {
            if (shopIsNeon && path == "ShopScreen") continue;
            if (mapIsNeon && path == "MapPanel") continue;
            if (SkinScreen(root.Find(path), 1f, true)) screens++;
        }
        foreach (var (path, alpha) in Dims)
            if (SkinScreen(root.Find(path), alpha, false)) dims++;

        // Tutorial popup: plum dim behind, framed card.
        var popup = Object.FindFirstObjectByType<PopupView>(FindObjectsInactive.Include);
        if (popup != null)
        {
            var modal = popup.transform.Find("Modal");
            if (modal != null && modal.TryGetComponent(out Image dim)) { Undo.RecordObject(dim, "Theme"); dim.color = PlumDim; }
            var cardT = popup.transform.Find("Modal/Panel");
            if (cardT != null && cardT.TryGetComponent(out Image cardImg)) SkinCard(cardImg, 1f);

            var pb = new SerializedObject(popup).FindProperty("button").objectReferenceValue as Component;
            if (pb != null && pb.TryGetComponent(out Button popupBtn)) { SkinButton(popupBtn, Orange); buttons++; }
        }

        // Every other button on the canvas.
        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            if (SkipButtons.Contains(b.name)) continue;
            if (popup != null && b.transform.IsChildOf(popup.transform)) continue; // done above
            if (shopIsNeon && b.transform.IsChildOf(shopScreen)) continue;
            if (mapIsNeon && b.transform.IsChildOf(mapPanel)) continue;
            if (!(b.targetGraphic is Image)) continue;
            SkinButton(b, ButtonColor(b.name));
            buttons++;
        }

        // HUD: Madness meter track in deep plum.
        var madTrack = root.Find("HUD_Bottom/MadnessBar");
        if (madTrack != null && madTrack.TryGetComponent(out Image mt))
        {
            Undo.RecordObject(mt, "Theme");
            mt.color = new Color(0.2f, 0.05f, 0.12f, 0.9f);
        }

        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true)) if (WarmText(t)) texts++;

        log.AppendLine($"  {screens} full screen(s) and {dims} dim(s) on the plum panel, {buttons} button(s), {texts} text colour(s) warmed");
        log.AppendLine("  " + (shopIsNeon ? "Shop: neon makeover re-applied." : SkinShopPrefab()));
        log.AppendLine("  " + RetintBoldMaterial());
        if (shopIsNeon) KifloShopNeon.Apply();
        if (KifloHudNeon.IsApplied(root)) KifloHudNeon.Apply(); // keep the game-screen neon too
        if (KifloFeatureNeon.IsApplied(root)) KifloFeatureNeon.Apply(); // and the madness features' casino look
        if (KifloLuckyTicket.IsApplied(root)) KifloLuckyTicket.Apply(); // and the Lucky Ticket scratch card
        if (KifloFeatureHuds.IsApplied(root)) KifloFeatureHuds.Apply(); // and the in-play mode HUDs (re-adds their auto-hide watchers)
        if (mapIsNeon) KifloMapCutout.Apply();
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return log.Append("  Save the scene (Ctrl+S).").ToString();
    }

    private static Color ButtonColor(string name)
    {
        if (name == "FreeSpinsButton") return GoldBtn; // the SPIN button itself, not the intro's Continue
        if (name.Contains("Reroll")) return Magenta;
        if (name.Contains("Leave")) return DarkRed;
        if (name.Contains("Buy")) return Green;
        return Orange;
    }

    // ------------------------------------------------------------------ pieces

    private static bool SkinScreen(Transform t, float alpha, bool addFrame)
    {
        if (t == null || !t.TryGetComponent(out Image img)) return false;
        Undo.RecordObject(img, "Theme");
        img.sprite = panel;
        img.type = Image.Type.Simple;
        img.preserveAspect = false;
        img.color = new Color(1f, 1f, 1f, alpha);

        var existing = t.Find("ThemeFrame");
        if (!addFrame)
        {
            if (existing != null) Undo.DestroyObjectImmediate(existing.gameObject);
            return true;
        }
        RectTransform fr;
        if (existing != null) fr = (RectTransform)existing;
        else
        {
            var go = new GameObject("ThemeFrame", typeof(RectTransform)) { layer = 5 };
            Undo.RegisterCreatedObjectUndo(go, "Theme frame");
            fr = (RectTransform)go.transform;
            fr.SetParent(t, false);
        }
        fr.SetSiblingIndex(0); // behind the screen's content
        fr.anchorMin = Vector2.zero; fr.anchorMax = Vector2.one;
        fr.offsetMin = new Vector2(14f, 14f); fr.offsetMax = new Vector2(-14f, -14f);
        var fi = fr.GetComponent<Image>();
        if (fi == null) fi = Undo.AddComponent<Image>(fr.gameObject);
        fi.sprite = frame;
        fi.type = Image.Type.Sliced;
        fi.pixelsPerUnitMultiplier = 0.75f;
        fi.fillCenter = false;
        fi.raycastTarget = false;
        fi.color = Color.white;
        return true;
    }

    private static void SkinCard(Image img, float alpha)
    {
        Undo.RecordObject(img, "Theme");
        img.sprite = card;
        img.type = Image.Type.Sliced;
        img.pixelsPerUnitMultiplier = 1f;
        img.color = new Color(1f, 1f, 1f, alpha);
    }

    private static void SkinButton(Button b, Color color)
    {
        if (!(b.targetGraphic is Image img)) return;
        Undo.RecordObject(img, "Theme");
        Undo.RecordObject(b, "Theme");
        img.sprite = button;
        img.type = Image.Type.Sliced;
        float h = ((RectTransform)b.transform).rect.height;
        img.pixelsPerUnitMultiplier = Mathf.Max(1f, 88f / Mathf.Max(1f, h)); // keep the round ends on short buttons
        img.color = color;
        var c = b.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(1.0f, 0.95f, 0.9f, 1f);
        c.pressedColor = new Color(0.75f, 0.7f, 0.7f, 1f);
        c.selectedColor = Color.white;
        c.disabledColor = new Color(0.5f, 0.45f, 0.48f, 0.7f);
        b.colors = c;

        foreach (var label in b.GetComponentsInChildren<TMP_Text>(true))
        {
            if (label.enableVertexGradient) continue;
            Undo.RecordObject(label, "Theme");
            label.color = new Color(1f, 1f, 1f, label.color.a);
        }
    }

    /// <summary>Cool blue-grey (the old navy theme's body text) -> warm cream, same brightness/alpha.</summary>
    private static bool WarmText(TMP_Text t)
    {
        if (t.enableVertexGradient) return false;
        var c = t.color;
        bool coolGrey = c.b > c.r + 0.03f && c.r > 0.5f && c.g > 0.5f;
        if (!coolGrey) return false;
        Undo.RecordObject(t, "Theme");
        float k = Mathf.Max(c.r, Mathf.Max(c.g, c.b));
        t.color = new Color(Cream.r * k, Cream.g * k, Cream.b * k, c.a);
        return true;
    }

    private static string SkinShopPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ShopSlotPrefab) == null) return "Shop card prefab not found.";
        var contents = PrefabUtility.LoadPrefabContents(ShopSlotPrefab);
        try
        {
            if (contents.TryGetComponent(out Image bg)) SkinCard(bg, 1f);
            foreach (var b in contents.GetComponentsInChildren<Button>(true)) SkinButton(b, ButtonColor(b.name));
            foreach (var t in contents.GetComponentsInChildren<TMP_Text>(true)) WarmText(t);
            PrefabUtility.SaveAsPrefabAsset(contents, ShopSlotPrefab);
            return "Shop offer cards: framed plum card, green Buy button.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    private static string RetintBoldMaterial()
    {
        int n = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fonts/Materials" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (!path.EndsWith(" - Bold.mat")) continue;
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (m == null || !m.HasProperty("_OutlineColor")) continue;
            Undo.RecordObject(m, "Theme");
            m.SetColor("_OutlineColor", PlumOutline);
            EditorUtility.SetDirty(m);
            n++;
        }
        return n > 0 ? "Bold text outline: plum." : "Bold text material not found (run Make It Pop) - skipped.";
    }

    // ------------------------------------------------------------------ helpers

    private static Transform FindUiRoot()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("HUD_Top") != null) return c.transform;
        return null;
    }

    private static Sprite ImportSprite(string path, Vector4 border)
    {
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        bool changed = importer.textureType != TextureImporterType.Sprite || settings.spriteMeshType != SpriteMeshType.FullRect ||
                       settings.spriteBorder != border || importer.mipmapEnabled || !Mathf.Approximately(importer.spritePixelsPerUnit, 100f);
        if (changed)
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 100f;
            importer.mipmapEnabled = false;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.ReadTextureSettings(settings);
            settings.spriteMeshType = SpriteMeshType.FullRect;
            settings.spriteBorder = border;
            importer.SetTextureSettings(settings);
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
