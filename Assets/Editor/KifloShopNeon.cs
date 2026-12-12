#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Shop Neon Makeover: golden casino meets Miami neon.
/// - ShopScreen gets the animated synthwave backdrop (Kiflo/UI/NeonBackdrop) and a pink neon tube
///   around the screen edge.
/// - The SHOP title becomes a flickering pink/cyan neon sign ringed with chasing gold marquee bulbs.
/// - Offer cards: shiny gold bevelled cards with a neon tube edge (alternating pink / cyan), gold Buy.
/// - Reroll is neon cyan, Leave neon pink. Cards and buttons catch a shine that sweeps across the
///   screen (Kiflo/UI/Shiny). Sparkles twinkle over the offers.
/// Safe to re-run. The slot theme skips the shop once this has been applied, and re-applies this
/// instead, so Arrange UI / Make It Pop won't undo it.
/// </summary>
public static class KifloShopNeon
{
    private const string Folder = "Assets/Art/UI/Shop";
    private const string ThemeFolder = "Assets/Art/UI/Theme";
    private const string FontMatFolder = "Assets/Fonts/Materials";
    private const string ShopSlotPrefab = "Assets/Prefabs/ShopOfferSlot.prefab";

    private static readonly Color Pink = new Color(1f, 0.25f, 0.75f);
    private static readonly Color Cyan = new Color(0.2f, 0.9f, 1f);
    private static readonly Color GoldBtn = new Color(1f, 0.78f, 0.22f);
    private static readonly Color GoldText = new Color(1f, 0.84f, 0.35f);
    private static readonly Color Cream = new Color(1f, 0.89f, 0.95f);

    // [MenuItem("Kiflo/Shop Neon Makeover")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    /// <summary>True once the shop screen in the open scene has had the makeover.</summary>
    public static bool IsApplied(Transform shopScreen) => shopScreen != null && shopScreen.GetComponent<ShopNeonFX>() != null;

    public static string Apply()
    {
        var card = ImportSprite($"{Folder}/ui_card_gold.png", new Vector4(56, 56, 56, 56));
        var edge = ImportSprite($"{Folder}/neon_edge.png", new Vector4(64, 64, 64, 64));
        var bulb = ImportSprite($"{Folder}/bulb.png", Vector4.zero);
        var button = ImportSprite($"{ThemeFolder}/ui_button.png", new Vector4(40, 40, 40, 40));
        var star = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/UI/fx_ui_star.png");
        if (card == null || edge == null || bulb == null || button == null)
            return $"[Kiflo] Shop neon: sprites missing in {Folder} / {ThemeFolder}.";

        var shiny = GetMaterial($"{Folder}/Shop Shiny.mat", "Kiflo/UI/Shiny");
        var backdrop = GetMaterial($"{Folder}/Shop Neon Backdrop.mat", "Kiflo/UI/NeonBackdrop");
        var neonText = NeonTextMaterial();

        var shopUi = Object.FindFirstObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        Transform shop = null;
        if (shopUi != null)
        {
            var panel = new SerializedObject(shopUi).FindProperty("shopPanel");
            var panelGo = panel != null ? panel.objectReferenceValue as GameObject : null;
            shop = panelGo != null ? panelGo.transform : null;
        }
        if (shop == null)
        {
            foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (c.isRootCanvas && c.transform.Find("ShopScreen") != null) { shop = c.transform.Find("ShopScreen"); break; }
        }
        if (shop == null) return "[Kiflo] Shop neon: no ShopScreen found in the open scene.";

        // --- Backdrop
        if (shop.TryGetComponent(out Image bg))
        {
            Undo.RecordObject(bg, "Shop neon");
            bg.sprite = null;
            bg.type = Image.Type.Simple;
            bg.color = Color.white;
            bg.material = backdrop;
        }
        var oldFrame = shop.Find("ThemeFrame");
        if (oldFrame != null) Undo.DestroyObjectImmediate(oldFrame.gameObject);
        var screenEdge = EnsureNeonEdge(shop, "NeonFrame", edge, new Vector2(-4f, -4f), false);
        screenEdge.GetComponent<Image>().pixelsPerUnitMultiplier = 0.7f;

        // --- Title, coins
        var title = shop.Find("Title")?.GetComponent<TMP_Text>();
        if (title != null)
        {
            Undo.RecordObject(title, "Shop neon");
            if (neonText != null) title.fontSharedMaterial = neonText;
            title.enableVertexGradient = false;
            title.color = new Color(1f, 0.9f, 0.98f);
        }
        var coins = shop.Find("CoinText")?.GetComponent<TMP_Text>();
        if (coins != null) { Undo.RecordObject(coins, "Shop neon"); coins.enableVertexGradient = false; coins.color = GoldText; }

        // --- Buttons
        SkinButton(shop.Find("RerollButton")?.GetComponent<Button>(), button, shiny, Cyan);
        SkinButton(shop.Find("LeaveButton")?.GetComponent<Button>(), button, shiny, Pink);

        // --- Runtime FX
        var fx = shop.GetComponent<ShopNeonFX>();
        if (fx == null) fx = Undo.AddComponent<ShopNeonFX>(shop.gameObject);
        var so = new SerializedObject(fx);
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("offersRoot").objectReferenceValue = shop.Find("Offers") as RectTransform;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("sparkleSprite").objectReferenceValue = star;
        so.ApplyModifiedProperties();

        string prefab = SkinOfferPrefab(card, edge, button, shiny);

        EditorSceneManager.MarkSceneDirty(shop.gameObject.scene);
        return "[Kiflo] Shop neon makeover: synthwave backdrop, neon SHOP sign with marquee bulbs, " +
               "neon screen edge, cyan Reroll / pink Leave. " + prefab + " Save the scene (Ctrl+S).";
    }

    private static string SkinOfferPrefab(Sprite card, Sprite edge, Sprite button, Material shiny)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(ShopSlotPrefab) == null) return "Shop card prefab not found.";
        var contents = PrefabUtility.LoadPrefabContents(ShopSlotPrefab);
        try
        {
            if (contents.TryGetComponent(out Image bg))
            {
                bg.sprite = card;
                bg.type = Image.Type.Sliced;
                bg.pixelsPerUnitMultiplier = 1f;
                bg.color = Color.white;
                bg.material = shiny;
            }
            EnsureNeonEdge(contents.transform, "NeonEdge", edge, new Vector2(-22f, -22f), true);

            foreach (var b in contents.GetComponentsInChildren<Button>(true))
                SkinButton(b, button, shiny, GoldBtn);

            foreach (var t in contents.GetComponentsInChildren<TMP_Text>(true))
            {
                if (t.GetComponentInParent<Button>() != null) continue; // button labels stay white
                string n = t.name.ToLowerInvariant();
                t.enableVertexGradient = false;
                if (n.Contains("price")) t.color = GoldText;
                else if (n.Contains("title")) t.color = Color.white;
                else t.color = new Color(Cream.r, Cream.g, Cream.b, t.color.a);
            }
            PrefabUtility.SaveAsPrefabAsset(contents, ShopSlotPrefab);
            return "Offer cards: shiny gold with neon edges, gold Buy.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    /// <summary>A neon tube Image stretched around `parent` (drawn first, so behind its content).</summary>
    public static RectTransform EnsureNeonEdge(Transform parent, string name, Sprite edge, Vector2 inset, bool alternate)
    {
        var existing = parent.Find(name) as RectTransform;
        RectTransform rt;
        if (existing != null) rt = existing;
        else
        {
            var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
            if (parent.gameObject.scene == EditorSceneManager.GetActiveScene())
                Undo.RegisterCreatedObjectUndo(go, "Neon edge"); // not for prefab contents
            rt = (RectTransform)go.transform;
            rt.SetParent(parent, false);
        }
        rt.SetSiblingIndex(0);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = inset;
        rt.offsetMax = -inset;
        var img = rt.GetComponent<Image>();
        if (img == null) img = rt.gameObject.AddComponent<Image>();
        img.sprite = edge;
        img.type = Image.Type.Sliced;
        img.fillCenter = false;
        img.raycastTarget = false;
        img.color = Pink;
        var le = rt.GetComponent<LayoutElement>();
        if (le == null) le = rt.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        var pulse = rt.GetComponent<NeonPulse>();
        if (pulse == null) pulse = rt.gameObject.AddComponent<NeonPulse>();
        var pso = new SerializedObject(pulse);
        pso.FindProperty("alternateByParentIndex").boolValue = alternate;
        pso.ApplyModifiedPropertiesWithoutUndo();
        return rt;
    }

    private static void SkinButton(Button b, Sprite sprite, Material shiny, Color color)
    {
        if (b == null || !(b.targetGraphic is Image img)) return;
        Undo.RecordObject(img, "Shop neon");
        img.sprite = sprite;
        img.type = Image.Type.Sliced;
        float h = ((RectTransform)b.transform).rect.height;
        img.pixelsPerUnitMultiplier = Mathf.Max(1f, 88f / Mathf.Max(1f, h));
        img.color = color;
        img.material = shiny;
        foreach (var label in b.GetComponentsInChildren<TMP_Text>(true))
        {
            Undo.RecordObject(label, "Shop neon");
            label.enableVertexGradient = false;
            label.color = Color.white;
        }
    }

    private static Material NeonTextMaterial() =>
        NeonTextMaterial("Neon", new Color(1f, 0.2f, 0.7f, 1f), new Color(1f, 0.25f, 0.75f, 0.9f), new Color(0.15f, 0.9f, 1f, 0.75f));

    /// <summary>A glowing neon TMP material ("&lt;font&gt; - style") from the default font. Shared with the HUD makeover.</summary>
    public static Material NeonTextMaterial(string style, Color outline, Color glow, Color underlay)
    {
        var font = TMP_Settings.defaultFontAsset;
        var sdf = Shader.Find("TextMeshPro/Distance Field");
        if (font == null || sdf == null) return null;
        string name = $"{font.name} - {style}";
        string path = $"{FontMatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(font.material);
        mat.shader = font.material.shader;
        mat.CopyPropertiesFromMaterial(font.material);
        mat.shaderKeywords = new string[0];
        mat.shader = sdf;
        mat.name = name;

        mat.SetColor("_FaceColor", Color.white);
        mat.SetFloat("_FaceDilate", 0.08f);
        mat.SetFloat("_OutlineWidth", 0.16f);
        mat.SetColor("_OutlineColor", outline);
        mat.EnableKeyword("GLOW_ON");
        mat.SetColor("_GlowColor", glow);
        mat.SetFloat("_GlowOffset", 0.2f);
        mat.SetFloat("_GlowInner", 0.1f);
        mat.SetFloat("_GlowOuter", 0.7f);
        mat.SetFloat("_GlowPower", 0.85f);
        mat.EnableKeyword("UNDERLAY_ON");
        mat.SetColor("_UnderlayColor", underlay);
        mat.SetFloat("_UnderlayOffsetX", 0.6f);
        mat.SetFloat("_UnderlayOffsetY", -0.6f);
        mat.SetFloat("_UnderlayDilate", 0.25f);
        mat.SetFloat("_UnderlaySoftness", 0.15f);
        ShaderUtilities.UpdateShaderRatios(mat);

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    public static Material GetMaterial(string path, string shaderName)
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat != null) return mat;
        var shader = Shader.Find(shaderName);
        if (shader == null) { Debug.LogWarning($"[Kiflo] Shader '{shaderName}' not found."); return null; }
        mat = new Material(shader) { name = System.IO.Path.GetFileNameWithoutExtension(path) };
        AssetDatabase.CreateAsset(mat, path);
        return mat;
    }

    public static Sprite ImportSprite(string path, Vector4 border)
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
