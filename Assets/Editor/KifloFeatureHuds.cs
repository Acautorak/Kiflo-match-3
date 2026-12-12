#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Feature HUDs: gives every madness mode its own in-play casino HUD and makes sure no old
/// UI overlaps or peeks through while a mode runs.
/// - Kebab Karnage / Tile Grab: gold plaque in the TOP band (name, time left, big live count, timer
///   bar). The normal top HUD steps aside while it shows. Tile Collector's old banner is retired.
/// - Free Spins: TOP band plaque with TOTAL WIN counting up + a pip per spin; the SPIN bar keeps the
///   bottom band and reads "3 SPINS LEFT".
/// - Disco: plaque in the BOTTOM band in place of the bonus-objectives line (faded out meanwhile):
///   multiplier, rainbow countdown, party points. Score and goal stay visible.
/// - Cookie Smash: cookie centred with tap pips + "TAP TAP TAP!"; on break a cream fortune slip, a
///   gold reward card and COLLECT! (which used to stay switched off). Fortune pool assigned.
/// The plaques live inside the HUD bands, which ScreenFit pins to the board's edges, so they never
/// cover the board. Safe to re-run; the slot theme re-applies it after Arrange UI / Make It Pop.
/// </summary>
public static class KifloFeatureHuds
{
    private const string ShopFolder = "Assets/Art/UI/Shop";
    private const string ThemeFolder = "Assets/Art/UI/Theme";
    private const string FortunePoolPath = "Assets/Prefabs/Cookie/FortuneTextPool.asset";
    private const string RootName = "FeatureHuds";

    private static readonly Color Cream = new Color(1f, 0.9f, 0.95f);

    [MenuItem("Kiflo/Feature HUDs")]
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    public static bool IsApplied(Transform canvasRoot) =>
        canvasRoot != null && canvasRoot.Find(RootName) != null;

    public static string Apply()
    {
        var card = KifloShopNeon.ImportSprite($"{ShopFolder}/ui_card_gold.png", new Vector4(56, 56, 56, 56));
        var edge = KifloShopNeon.ImportSprite($"{ShopFolder}/neon_edge.png", new Vector4(64, 64, 64, 64));
        var bulb = KifloShopNeon.ImportSprite($"{ShopFolder}/bulb.png", Vector4.zero);
        var plain = KifloShopNeon.ImportSprite($"{ThemeFolder}/ui_card.png", new Vector4(56, 56, 56, 56));
        var star = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/UI/fx_ui_star.png");
        if (card == null || edge == null || bulb == null)
            return "[Kiflo] Feature HUDs: gold card / neon edge / bulb sprites missing in Assets/Art/UI/Shop.";

        var root = FindUiRoot() as RectTransform;
        if (root == null) return "[Kiflo] Feature HUDs: no Canvas with HUD_Top in the open scene.";
        var hudTop = root.Find("HUD_Top") as RectTransform;
        var hudBottom = root.Find("HUD_Bottom") as RectTransform;

        var shiny = KifloShopNeon.GetMaterial($"{ShopFolder}/Shop Shiny.mat", "Kiflo/UI/Shiny");
        var gold = KifloShopNeon.NeonTextMaterial("Neon Gold",
            new Color(0.55f, 0.25f, 0f, 1f), new Color(1f, 0.6f, 0.1f, 0.85f), new Color(0.35f, 0.1f, 0f, 0.6f));
        var log = new StringBuilder("[Kiflo] Feature HUDs:\n");

        // Container: full-screen, never blocks input, drawn above the HUD bands.
        var container = Ensure(root, RootName);
        Stretch(container);
        container.SetSiblingIndex(Mathf.Min(root.childCount - 1, IndexAfter(root, "HUD_Bottom")));
        var cg = container.GetComponent<CanvasGroup>();
        if (cg == null) cg = Undo.AddComponent<CanvasGroup>(container.gameObject);
        cg.blocksRaycasts = false;
        cg.interactable = false;

        var top = new List<GameObject>();
        var bottom = new List<GameObject>();

        var kebab = Hud<KebabHud>(container, "KebabHud", "kebab_karnage", "KEBAB KARNAGE", hudTop, new Vector2(0.06f, 0.94f),
            new Color(1f, 0.42f, 0.08f), new Color(1f, 0.12f, 0.08f), new Color(1f, 0.85f, 0.3f), card, edge, bulb, star, shiny, gold);
        top.Add(kebab.gameObject);
        var tile = Hud<TileGrabHud>(container, "TileGrabHud", "tile_collector", "TILE GRAB", hudTop, new Vector2(0.06f, 0.94f),
            new Color(0.1f, 0.9f, 0.85f), new Color(0.55f, 1f, 0.3f), new Color(0.85f, 1f, 1f), card, edge, bulb, star, shiny, gold);
        top.Add(tile.gameObject);
        var spins = Hud<FreeSpinsHud>(container, "FreeSpinsHud", "free_spins", "FREE SPINS", hudTop, new Vector2(0.06f, 0.94f),
            new Color(0.6f, 0.25f, 1f), new Color(1f, 0.78f, 0.2f), new Color(1f, 0.95f, 0.7f), card, edge, bulb, star, shiny, gold);
        top.Add(spins.gameObject);
        var disco = Hud<DiscoHud>(container, "DiscoHud", "disco_dance_disco", "DISCO FEVER", hudBottom, new Vector2(0.02f, 0.47f),
            new Color(1f, 0.2f, 0.8f), new Color(0.25f, 0.85f, 1f), new Color(1f, 0.9f, 1f), card, edge, bulb, star, shiny, gold);
        log.AppendLine("  Plaques: Kebab Karnage, Tile Grab, Free Spins (top band); Disco (bottom band)");

        // Disco: the objectives line fades out under its plaque.
        var objectives = root.Find("HUD_Bottom/ObjectivesText");
        if (objectives != null)
        {
            var ocg = objectives.GetComponent<CanvasGroup>();
            if (ocg == null) ocg = Undo.AddComponent<CanvasGroup>(objectives.gameObject);
            var dso = new SerializedObject(disco.GetComponent<DiscoHud>());
            var arr = dso.FindProperty("fadeWhileShown");
            arr.arraySize = 1;
            arr.GetArrayElementAtIndex(0).objectReferenceValue = ocg;
            dso.ApplyModifiedProperties();
        }

        // Free Spins: the top band steps aside for its plaque too (the SPIN bar already covers the bottom).
        var spinsPanel = root.Find("FreeSpinsPanel");
        if (spinsPanel != null) top.Add(spinsPanel.gameObject);
        var spinsUi = spinsPanel != null ? spinsPanel.GetComponent<FreeSpinsUI>() : null;
        if (spinsUi != null)
        {
            var so = new SerializedObject(spinsUi);
            so.FindProperty("spinsRemainingFormat").stringValue = "{0} SPINS LEFT";
            so.ApplyModifiedProperties();
        }

        // Tile Collector: its old top-band banner is replaced by the plaque.
        var tilePanel = root.Find("TileCollectPanel");
        if (tilePanel != null)
            foreach (Transform c in tilePanel)
                if (c.GetComponent<TMP_Text>() != null && c.gameObject.activeSelf)
                {
                    Undo.RecordObject(c.gameObject, "Feature HUDs");
                    c.gameObject.SetActive(false);
                }

        int added = Watch(hudTop, top) + Watch(hudBottom, bottom);
        log.AppendLine($"  Normal HUD steps aside for them ({added} new watcher(s) on HUD_Top/HUD_Bottom); old Tile Collector banner retired");
        log.AppendLine("  Free Spins counter now reads \"3 SPINS LEFT\"; Disco fades the objectives line while it shows");

        log.AppendLine("  " + SetupCookie(root, card, plain, bulb, star, shiny));

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return log.Append("  Save the scene (Ctrl+S).").ToString();
    }

    // ------------------------------------------------------------------ plaques

    private static RectTransform Hud<T>(RectTransform container, string name, string featureId, string title,
        RectTransform band, Vector2 region, Color a, Color b, Color c,
        Sprite card, Sprite edge, Sprite bulb, Sprite star, Material shiny, Material valueMat) where T : ModeHudBase
    {
        var holder = Ensure(container, name);
        Stretch(holder);
        var content = Ensure(holder, "Content");
        Stretch(content);
        if (content.gameObject.activeSelf) { Undo.RecordObject(content.gameObject, "Feature HUDs"); content.gameObject.SetActive(false); }

        var hud = holder.GetComponent<T>();
        if (hud == null) hud = Undo.AddComponent<T>(holder.gameObject);
        var so = new SerializedObject(hud);
        so.FindProperty("featureId").stringValue = featureId;
        so.FindProperty("content").objectReferenceValue = content;
        so.FindProperty("band").objectReferenceValue = band;
        so.FindProperty("bandRegion").vector2Value = region;
        so.FindProperty("primary").colorValue = a;
        so.FindProperty("secondary").colorValue = b;
        so.FindProperty("highlight").colorValue = c;
        so.FindProperty("title").stringValue = title;
        so.FindProperty("cardSprite").objectReferenceValue = card;
        so.FindProperty("edgeSprite").objectReferenceValue = edge;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("starSprite").objectReferenceValue = star;
        so.FindProperty("shinyMaterial").objectReferenceValue = shiny;
        so.FindProperty("titleMaterial").objectReferenceValue = KifloFeatureNeon.ThemeTextMaterial(featureId);
        so.FindProperty("valueMaterial").objectReferenceValue = valueMat;
        so.ApplyModifiedProperties();
        return content;
    }

    /// <summary>Adds objects to a band's HudAutoHide watch list (keeps what's there). Returns how many were new.</summary>
    private static int Watch(RectTransform band, List<GameObject> objects)
    {
        if (band == null || objects.Count == 0) return 0;
        var hide = band.GetComponent<HudAutoHide>();
        if (hide == null) return 0;
        var so = new SerializedObject(hide);
        var list = so.FindProperty("hideWhileActive");
        var existing = new HashSet<Object>();
        for (int i = 0; i < list.arraySize; i++) existing.Add(list.GetArrayElementAtIndex(i).objectReferenceValue);
        int added = 0;
        foreach (var go in objects)
        {
            if (go == null || existing.Contains(go)) continue;
            list.arraySize++;
            list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = go;
            added++;
        }
        so.ApplyModifiedProperties();
        return added;
    }

    // ------------------------------------------------------------------ cookie

    private static string SetupCookie(RectTransform root, Sprite card, Sprite plain, Sprite bulb, Sprite star, Material shiny)
    {
        var panel = root.Find("CookiePanel") as RectTransform;
        var manager = Object.FindFirstObjectByType<CookieSmashManager>(FindObjectsInactive.Include);
        var fortunePanel = panel != null ? panel.GetComponent<CookieFortunePanel>() : null;
        if (panel == null || manager == null || fortunePanel == null) return "Cookie: CookiePanel / CookieSmashManager not found - skipped.";

        var font = TMP_Settings.defaultFontAsset;
        var title = panel.Find("Cookie Text")?.GetComponent<TMP_Text>();
        if (title != null) font = title.font;
        var neon = KifloFeatureNeon.ThemeTextMaterial("cookie_smash");

        // Cookie: centred, a bit smaller so pips + hint fit under it.
        var cookie = panel.Find("Cookie") as RectTransform;
        if (cookie != null)
        {
            Undo.RecordObject(cookie, "Feature HUDs");
            cookie.anchorMin = cookie.anchorMax = cookie.pivot = new Vector2(0.5f, 0.5f);
            cookie.anchoredPosition = new Vector2(0f, 60f);
            cookie.sizeDelta = new Vector2(720f, 720f);
        }

        var pips = Ensure(panel, "TapPips");
        Place(pips, new Vector2(0f, -370f), new Vector2(600f, 40f));
        var hint = Text(panel, "TapHint", font, neon);
        Place(hint.rectTransform, new Vector2(0f, -440f), new Vector2(800f, 80f));
        hint.text = "TAP TAP TAP!";
        hint.fontSize = 58f;
        hint.enableAutoSizing = false;
        hint.color = Color.white;

        // Fortune slip: cream paper card with the fortune in brown.
        var slip = Ensure(panel, "FortuneSlip");
        Place(slip, new Vector2(0f, 200f), new Vector2(900f, 320f));
        var slipImg = Img(slip.gameObject);
        slipImg.sprite = plain != null ? plain : card;
        slipImg.type = Image.Type.Sliced;
        slipImg.color = new Color(1f, 0.95f, 0.84f, 1f);
        slipImg.material = null;
        slipImg.raycastTarget = false;
        var slipText = Text(slip, "FortuneText", font, font != null ? font.material : null);
        var srt = slipText.rectTransform;
        srt.anchorMin = Vector2.zero; srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(60f, 40f); srt.offsetMax = new Vector2(-60f, -40f);
        slipText.text = "A match made today sweetens tomorrow.";
        slipText.enableAutoSizing = true;
        slipText.fontSizeMin = 30f;
        slipText.fontSizeMax = 58f;
        slipText.fontStyle = FontStyles.Bold | FontStyles.Italic;
        slipText.textWrappingMode = TextWrappingModes.Normal;
        slipText.color = new Color(0.36f, 0.18f, 0.06f, 1f);
        slip.gameObject.SetActive(false);

        // Reward card (the powerup section): gold card, icon left, title + description right.
        var reward = panel.Find("PowerupButton") as RectTransform;
        if (reward != null)
        {
            Undo.RecordObject(reward, "Feature HUDs");
            Place(reward, new Vector2(0f, -170f), new Vector2(900f, 260f));
            var rimg = reward.GetComponent<Image>();
            if (rimg == null) rimg = Undo.AddComponent<Image>(reward.gameObject);
            Undo.RecordObject(rimg, "Feature HUDs");
            rimg.sprite = card;
            rimg.type = Image.Type.Sliced;
            rimg.color = Color.white;
            rimg.material = shiny;
            rimg.raycastTarget = false;
            Band(reward.Find("Image") as RectTransform, 0.04f, 0.27f, 0.12f, 0.88f);
            var icon = reward.Find("Image")?.GetComponent<Image>();
            if (icon != null) { Undo.RecordObject(icon, "Feature HUDs"); icon.preserveAspect = true; }
            var rt = reward.Find("Title")?.GetComponent<TMP_Text>();
            if (rt != null)
            {
                Band(rt.rectTransform, 0.31f, 0.96f, 0.5f, 0.9f);
                Undo.RecordObject(rt, "Feature HUDs");
                rt.alignment = TextAlignmentOptions.Left;
                rt.enableAutoSizing = true; rt.fontSizeMin = 30f; rt.fontSizeMax = 50f;
                rt.textWrappingMode = TextWrappingModes.NoWrap;
                rt.overflowMode = TextOverflowModes.Ellipsis;
                rt.enableVertexGradient = false;
                rt.color = new Color(0.36f, 0.16f, 0.02f, 1f);
            }
            var rd = reward.Find("Descriprion")?.GetComponent<TMP_Text>();
            if (rd != null)
            {
                Band(rd.rectTransform, 0.31f, 0.96f, 0.1f, 0.5f);
                Undo.RecordObject(rd, "Feature HUDs");
                rd.alignment = TextAlignmentOptions.TopLeft;
                rd.enableAutoSizing = true; rd.fontSizeMin = 22f; rd.fontSizeMax = 34f;
                rd.textWrappingMode = TextWrappingModes.Normal;
                rd.overflowMode = TextOverflowModes.Ellipsis;
                rd.enableVertexGradient = false;
                rd.color = new Color(0.28f, 0.12f, 0.04f, 1f);
            }
            reward.gameObject.SetActive(false);
        }

        // The fortune goes on the slip now (it used to overwrite the screen title).
        var fso = new SerializedObject(fortunePanel);
        fso.FindProperty("fortuneText").objectReferenceValue = slipText;
        fso.ApplyModifiedProperties();

        // Fortunes: the pool was never assigned, so every fortune read "...".
        var pool = AssetDatabase.LoadAssetAtPath<FortuneTextPool>(FortunePoolPath);
        if (pool == null)
        {
            EnsureFolder("Assets/Prefabs/Cookie");
            pool = ScriptableObject.CreateInstance<FortuneTextPool>();
            pool.fortunes = new[]
            {
                "A match made today sweetens tomorrow.",
                "The board favors the bold swap.",
                "Fortune crumbles for those who wait too long.",
                "A cascade is coming - be ready to catch it.",
                "Three of a kind is a good start. Five is destiny.",
                "Your next combo will be legendary.",
                "Luck is just a well-placed swap.",
                "The kebabs fear you. As they should.",
                "Big wins hide behind small moves.",
                "Today the reels spin in your favour.",
                "Someone near you is about to say 'just one more run'.",
                "Crumbs today, jackpot tomorrow.",
            };
            AssetDatabase.CreateAsset(pool, FortunePoolPath);
        }
        var mso = new SerializedObject(manager);
        var poolProp = mso.FindProperty("fortuneTextPool");
        if (poolProp != null && poolProp.objectReferenceValue == null)
        {
            poolProp.objectReferenceValue = pool;
            mso.ApplyModifiedProperties();
        }

        var button = panel.Find("ContinueButton")?.GetComponent<Button>();
        if (button != null)
        {
            var brt = (RectTransform)button.transform;
            Undo.RecordObject(brt, "Feature HUDs");
            Place(brt, new Vector2(0f, -470f), new Vector2(560f, 170f));
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { Undo.RecordObject(label, "Feature HUDs"); label.text = "COLLECT!"; }
            button.gameObject.SetActive(false);
        }

        var fx = panel.GetComponent<CookieSmashFX>();
        if (fx == null) fx = Undo.AddComponent<CookieSmashFX>(panel.gameObject);
        var so = new SerializedObject(fx);
        so.FindProperty("manager").objectReferenceValue = manager;
        so.FindProperty("cookie").objectReferenceValue = cookie;
        so.FindProperty("title").objectReferenceValue = title;
        so.FindProperty("pipsRoot").objectReferenceValue = pips;
        so.FindProperty("hint").objectReferenceValue = hint;
        so.FindProperty("fortuneSlip").objectReferenceValue = slip;
        so.FindProperty("rewardCard").objectReferenceValue = reward;
        so.FindProperty("collectButton").objectReferenceValue = button;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("starSprite").objectReferenceValue = star;
        so.ApplyModifiedProperties();

        EditorUtility.SetDirty(hint);
        EditorUtility.SetDirty(slipText);
        return "Cookie: centred cookie + tap pips + TAP TAP TAP!, fortune slip, gold reward card, COLLECT! now appears, fortune pool assigned";
    }

    // ------------------------------------------------------------------ helpers

    private static RectTransform Ensure(Transform parent, string name)
    {
        var t = parent.Find(name) as RectTransform;
        if (t != null) return t;
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        Undo.RegisterCreatedObjectUndo(go, "Feature HUDs");
        t = (RectTransform)go.transform;
        t.SetParent(parent, false);
        return t;
    }

    private static Image Img(GameObject go)
    {
        var img = go.GetComponent<Image>();
        if (img == null) img = Undo.AddComponent<Image>(go);
        else Undo.RecordObject(img, "Feature HUDs");
        return img;
    }

    private static TextMeshProUGUI Text(Transform parent, string name, TMP_FontAsset font, Material mat)
    {
        var rt = Ensure(parent, name);
        var t = rt.GetComponent<TextMeshProUGUI>();
        if (t == null) t = Undo.AddComponent<TextMeshProUGUI>(rt.gameObject);
        else Undo.RecordObject(t, "Feature HUDs");
        if (font != null) t.font = font;
        if (mat != null) t.fontSharedMaterial = mat;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.enableVertexGradient = false;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
    }

    private static void Band(RectTransform rt, float xMin, float xMax, float yMin, float yMax)
    {
        if (rt == null) return;
        Undo.RecordObject(rt, "Feature HUDs");
        rt.anchorMin = new Vector2(xMin, yMin);
        rt.anchorMax = new Vector2(xMax, yMax);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    private static int IndexAfter(Transform root, string sibling)
    {
        var s = root.Find(sibling);
        return s != null ? s.GetSiblingIndex() + 1 : root.childCount - 1;
    }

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
