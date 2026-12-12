using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu: Kiflo > Make It Pop
///
/// Slot-machine style polish for text and effects:
///
/// TEXT - five material presets for the game font (named "&lt;font&gt; - Title" etc., so they also
/// appear in TextMeshPro's Material Preset dropdown), saved in Assets/Fonts/Materials:
///   Title       - chunky gold candy look: thick dark outline, drop shadow, glossy bevel and an
///                 animated shine sweep (Kiflo/TMP Slot Text shader). Feature titles, map, shop.
///   Title World - the same for 3D text in the world (combo popups); shine scaled to world units.
///   Danger      - red glow + outline + shine. Game Over, boss line, SOLD.
///   Bold        - white with a crisp dark outline and drop shadow. Goal, buttons, prices, popup titles.
///   Soft        - just a soft drop shadow. Body text, descriptions, objectives, muted lines.
/// ...and assigns them by role, adds gold/red colour gradients, and TextJuice motion (titles drop
/// in letter by letter and bob, call-to-action buttons breathe, the goal pops when it changes).
///
/// EFFECTS - particle textures + materials (Assets/Art/FX) and a MatchFX object in the scene that
/// bursts matched tiles, specials, combos, coins, hearts and stage clears.
///
/// Run Set Up Game Font, Arrange UI and Set Up Boss Stages first (this styles what they built).
/// Safe to run again. Scene changes undo with Ctrl+Z; materials and prefabs are saved directly.
/// </summary>
public static class KifloMakeItPop
{
    private const string FontAssetPath = "Assets/Fonts/MPLUSRounded1c-Bold SDF.asset";
    private const string FontMatFolder = "Assets/Fonts/Materials";
    private const string FxFolder = "Assets/Art/FX";
    private const string FxMatFolder = "Assets/Art/FX/Materials";
    private const string ComboPrefabPath = "Assets/Prefabs/ComboPopupText.prefab";

    private static readonly VertexGradient GoldGradient = new VertexGradient(
        new Color(1f, 0.96f, 0.62f), new Color(1f, 0.96f, 0.62f), new Color(1f, 0.64f, 0.14f), new Color(1f, 0.64f, 0.14f));

    private enum Juice { None, TitleEntrance, TitleWave, Pop, Pulse, EntranceOnChange }

    private static StringBuilder log;
    private static TMP_FontAsset font;
    private static Material title, titleWorld, danger, bold, soft;
    private static int styled, skippedFont;

    // [MenuItem("Kiflo/Make It Pop")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Run()
    {
        log = new StringBuilder("[KifloMakeItPop] Done:\n");
        styled = skippedFont = 0;

        font = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(FontAssetPath);
        if (font == null) font = TMP_Settings.defaultFontAsset;
        if (font == null || font.material == null)
        {
            Debug.LogError("[KifloMakeItPop] No game font asset found - run Kiflo > Set Up Game Font first.");
            return;
        }

        EnsureFolder(FontMatFolder);
        EnsureFolder(FxMatFolder);
        BuildFontMaterials();
        var fx = BuildFxMaterials();

        Undo.SetCurrentGroupName("Make It Pop");
        int group = Undo.GetCurrentGroup();
        StyleScene();
        StylePrefabs();
        SetupMatchFx(fx);
        log.AppendLine(KifloSlotTheme.Apply()); // keep the plum slot theme after restyling text
        Undo.CollapseUndoOperations(group);

        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkAllScenesDirty();
        log.AppendLine($"  Styled {styled} text(s)" + (skippedFont > 0 ? $"; skipped {skippedFont} that use a different font" : ""));
        Debug.Log(log.ToString());
    }

    // ================================================================= Font materials

    private static void BuildFontMaterials()
    {
        var slot = Shader.Find("Kiflo/TMP Slot Text");
        var sdf = Shader.Find("TextMeshPro/Distance Field");
        if (slot == null) log.AppendLine("  ! Shader 'Kiflo/TMP Slot Text' not found/compiled - Title/Danger fall back to TMP Distance Field (no shine)");
        if (slot == null) slot = sdf;

        title = FontMaterial("Title", slot, m =>
        {
            Set(m, "_FaceDilate", 0.08f);
            Outline(m, 0.24f, new Color(0.28f, 0.09f, 0.02f, 1f));
            Underlay(m, new Color(0f, 0f, 0f, 0.75f), 0.5f, -0.8f, 0.25f, 0.15f);
            Bevel(m);
            Shine(m, 35f, 1100f, 700f);
        });
        titleWorld = FontMaterial("Title World", slot, m =>
        {
            Set(m, "_FaceDilate", 0.08f);
            Outline(m, 0.24f, new Color(0.28f, 0.09f, 0.02f, 1f));
            Underlay(m, new Color(0f, 0f, 0f, 0.75f), 0.5f, -0.8f, 0.25f, 0.15f);
            Bevel(m);
            Shine(m, 0.35f, 11f, 7f);
        });
        danger = FontMaterial("Danger", slot, m =>
        {
            Set(m, "_FaceDilate", 0.05f);
            Outline(m, 0.2f, new Color(0.3f, 0f, 0.04f, 1f));
            Underlay(m, new Color(0f, 0f, 0f, 0.7f), 0.4f, -0.7f, 0.2f, 0.2f);
            m.EnableKeyword("GLOW_ON");
            SetColor(m, "_GlowColor", new Color(1f, 0.15f, 0.2f, 0.6f));
            Set(m, "_GlowOffset", 0.1f);
            Set(m, "_GlowInner", 0.05f);
            Set(m, "_GlowOuter", 0.35f);
            Set(m, "_GlowPower", 0.7f);
            Shine(m, 35f, 1100f, 700f);
            SetColor(m, "_ShineColor", new Color(1f, 0.85f, 0.85f, 0.6f));
        });
        bold = FontMaterial("Bold", sdf, m =>
        {
            Outline(m, 0.18f, new Color(0.1f, 0.04f, 0.18f, 1f));
            Underlay(m, new Color(0f, 0f, 0f, 0.7f), 0.3f, -0.6f, 0.15f, 0.25f);
        });
        soft = FontMaterial("Soft", sdf, m =>
        {
            Outline(m, 0f, Color.black);
            Underlay(m, new Color(0f, 0f, 0f, 0.55f), 0.25f, -0.45f, 0f, 0.5f);
        });
        log.AppendLine($"  Font materials: Title, Title World, Danger, Bold, Soft in {FontMatFolder}");
    }

    private static Material FontMaterial(string style, Shader shader, System.Action<Material> setup)
    {
        string name = $"{font.name} - {style}";
        string path = $"{FontMatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        bool isNew = mat == null;
        if (isNew) mat = new Material(font.material);

        // Always start from the font's own material so the atlas and SDF settings match.
        mat.shader = font.material.shader;
        mat.CopyPropertiesFromMaterial(font.material);
        mat.shaderKeywords = new string[0];
        mat.shader = shader;
        mat.name = name;
        setup(mat);
        ShaderUtilities.UpdateShaderRatios(mat);

        if (isNew) AssetDatabase.CreateAsset(mat, path);
        else EditorUtility.SetDirty(mat);
        return mat;
    }

    private static void Outline(Material m, float width, Color color)
    {
        Set(m, "_OutlineWidth", width);
        SetColor(m, "_OutlineColor", color);
        Set(m, "_OutlineSoftness", 0f);
    }

    private static void Underlay(Material m, Color color, float x, float y, float dilate, float softness)
    {
        m.EnableKeyword("UNDERLAY_ON");
        SetColor(m, "_UnderlayColor", color);
        Set(m, "_UnderlayOffsetX", x);
        Set(m, "_UnderlayOffsetY", y);
        Set(m, "_UnderlayDilate", dilate);
        Set(m, "_UnderlaySoftness", softness);
    }

    private static void Bevel(Material m)
    {
        m.EnableKeyword("BEVEL_ON");
        Set(m, "_Bevel", 0.45f);
        Set(m, "_BevelOffset", 0f);
        Set(m, "_BevelWidth", 0.08f);
        Set(m, "_BevelClamp", 0f);
        Set(m, "_BevelRoundness", 0.6f);
        Set(m, "_LightAngle", 2.3f);
        SetColor(m, "_SpecularColor", new Color(1f, 0.95f, 0.8f, 1f));
        Set(m, "_SpecularPower", 1.6f);
        Set(m, "_Reflectivity", 10f);
        Set(m, "_Diffuse", 0.25f);
        Set(m, "_Ambient", 0.65f);
    }

    private static void Shine(Material m, float width, float speed, float start)
    {
        SetColor(m, "_ShineColor", new Color(1f, 1f, 0.85f, 0.9f));
        Set(m, "_ShineWidth", width);
        Set(m, "_ShineSlant", 0.35f);
        Set(m, "_ShineSpeed", speed);
        Set(m, "_ShineStart", start);
        Set(m, "_ShinePeriod", 3.2f);
    }

    private static void Set(Material m, string prop, float v) { if (m.HasProperty(prop)) m.SetFloat(prop, v); }
    private static void SetColor(Material m, string prop, Color c) { if (m.HasProperty(prop)) m.SetColor(prop, c); }

    // ================================================================= FX materials

    private struct Fx { public Material glow, star, ring, confetti, coin; }

    private static Fx BuildFxMaterials()
    {
        var add = Shader.Find("Kiflo/FX Additive");
        var alpha = Shader.Find("Kiflo/FX Alpha");
        if (add == null || alpha == null)
            log.AppendLine("  ! Kiflo/FX shaders not found/compiled - effects will be invisible until they compile");

        var fx = new Fx
        {
            glow = FxMaterial("FX Glow", add, "fx_glow.png", 1.6f),
            star = FxMaterial("FX Sparkle", add, "fx_star.png", 1.8f),
            ring = FxMaterial("FX Ring", add, "fx_ring.png", 1.5f),
            confetti = FxMaterial("FX Confetti", alpha, "fx_confetti.png", 1f),
            coin = FxMaterial("FX Coin", alpha, "fx_coin.png", 1f),
        };
        log.AppendLine($"  Effect materials in {FxMatFolder}");
        return fx;
    }

    private static Material FxMaterial(string name, Shader shader, string texture, float intensity)
    {
        string texPath = $"{FxFolder}/{texture}";
        var importer = AssetImporter.GetAtPath(texPath) as TextureImporter;
        if (importer != null && (importer.textureType != TextureImporterType.Default || !importer.alphaIsTransparency))
        {
            importer.textureType = TextureImporterType.Default;
            importer.alphaIsTransparency = true;
            importer.wrapMode = TextureWrapMode.Clamp;
            importer.mipmapEnabled = true;
            importer.SaveAndReimport();
        }
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(texPath);
        if (tex == null) log.AppendLine($"  ! Missing texture {texPath}");

        string path = $"{FxMatFolder}/{name}.mat";
        var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (mat == null)
        {
            mat = new Material(shader != null ? shader : Shader.Find("Sprites/Default"));
            AssetDatabase.CreateAsset(mat, path);
        }
        else if (shader != null) mat.shader = shader;
        if (mat.HasProperty("_MainTex")) mat.SetTexture("_MainTex", tex);
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", intensity);
        EditorUtility.SetDirty(mat);
        return mat;
    }

    // ================================================================= Styling

    private static void Style(TMP_Text t, Material mat, bool goldGradient = false, Juice juice = Juice.None)
    {
        if (t == null || mat == null) return;
        if (t.font != font) { skippedFont++; return; }

        Undo.RecordObject(t, "Make It Pop");
        t.fontSharedMaterial = mat;
        t.enableVertexGradient = goldGradient;
        if (goldGradient)
        {
            t.colorGradient = GoldGradient;
            t.color = new Color(1f, 1f, 1f, t.color.a);
        }
        EditorUtility.SetDirty(t);
        styled++;

        var existing = t.GetComponent<TextJuice>();
        if (juice == Juice.None)
        {
            if (existing != null) Undo.DestroyObjectImmediate(existing);
            return;
        }
        var j = existing != null ? existing : Undo.AddComponent<TextJuice>(t.gameObject);
        var so = new SerializedObject(j);
        so.FindProperty("entrance").boolValue = juice == Juice.TitleEntrance || juice == Juice.TitleWave || juice == Juice.EntranceOnChange;
        so.FindProperty("replayEntranceOnChange").boolValue = juice == Juice.EntranceOnChange;
        so.FindProperty("wave").boolValue = juice == Juice.TitleWave;
        so.FindProperty("pulse").boolValue = juice == Juice.Pulse;
        so.FindProperty("popOnChange").boolValue = juice == Juice.Pop;
        so.ApplyModifiedProperties();
    }

    private static void StyleButtonLabel(Button b, Juice juice = Juice.None)
    {
        if (b == null) return;
        Style(b.GetComponentInChildren<TMP_Text>(true), bold, false, juice);
    }

    private static T Ref<T>(Object owner, string field) where T : Object
    {
        if (owner == null) return null;
        var p = new SerializedObject(owner).FindProperty(field);
        return p != null ? p.objectReferenceValue as T : null;
    }

    private static TMP_Text Child(Transform parent, string name)
    {
        if (parent == null) return null;
        foreach (var t in parent.GetComponentsInChildren<TMP_Text>(true))
            if (t.name == name) return t;
        return null;
    }

    private static void StyleScene()
    {
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        var goal = Ref<TMP_Text>(ui, "goalText");
        Transform root = goal != null && goal.canvas != null ? goal.canvas.rootCanvas.transform : null;

        // --- HUD
        Style(goal, bold, false, Juice.Pop);
        Style(Ref<TMP_Text>(ui, "scoreText"), soft);
        Style(Ref<TMP_Text>(ui, "messageText"), title, true, Juice.EntranceOnChange);
        var hud = Object.FindAnyObjectByType<HudExtrasUI>(FindObjectsInactive.Include);
        Style(Ref<TMP_Text>(hud, "hpLabel"), bold);
        Style(Ref<TMP_Text>(hud, "coinText"), bold, true);
        Style(Ref<TMP_Text>(hud, "objectivesText"), soft);
        var boss = Object.FindAnyObjectByType<BossStageController>(FindObjectsInactive.Include);
        Style(Ref<TMP_Text>(boss, "infoText"), danger);

        // --- Popup
        var popup = Object.FindAnyObjectByType<PopupView>(FindObjectsInactive.Include);
        Style(Ref<TMP_Text>(popup, "titleText"), bold, false, Juice.EntranceOnChange);
        Style(Ref<TMP_Text>(popup, "bodyText"), soft);
        Style(Ref<TMP_Text>(popup, "eyebrowText"), bold);
        var popupButton = Ref<PopupButtonView>(popup, "button");
        if (popupButton != null) StyleButtonLabel(popupButton.GetComponentInChildren<Button>(true));

        // --- Map
        var map = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        var mapPanel = Ref<GameObject>(map, "mapPanel");
        Style(Child(mapPanel != null ? mapPanel.transform : null, "MapTitle"), title, true, Juice.TitleWave);
        Style(Ref<TMP_Text>(map, "subtitleText"), soft);
        Style(Ref<TMP_Text>(map, "coinText"), bold, true);

        // --- Shop
        var shop = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        var shopPanel = Ref<GameObject>(shop, "shopPanel");
        Style(Child(shopPanel != null ? shopPanel.transform : null, "Title"), title, true, Juice.TitleEntrance);
        Style(Ref<TMP_Text>(shop, "coinText"), bold, true);
        StyleButtonLabel(Ref<Button>(shop, "rerollButton"));
        StyleButtonLabel(Ref<Button>(shop, "leaveButton"));

        // --- Game Over / Run Summary
        var gameOver = Ref<GameObject>(ui, "gameOverPanel");
        if (gameOver != null)
        {
            var t = Child(gameOver.transform, "Title");
            if (t != null)
            {
                Style(t, danger, false, Juice.TitleWave);
                Undo.RecordObject(t, "Danger gradient");
                t.enableVertexGradient = true;
                t.colorGradient = new VertexGradient(new Color(1f, 0.6f, 0.6f), new Color(1f, 0.6f, 0.6f),
                    new Color(0.95f, 0.2f, 0.25f), new Color(0.95f, 0.2f, 0.25f));
                t.color = Color.white;
            }
        }
        StyleButtonLabel(Ref<Button>(ui, "newRunButton"), Juice.Pulse);

        var summary = Ref<RunSummaryPanel>(ui, "runSummaryPanel");
        var summaryRoot = Ref<GameObject>(summary, "root");
        Style(Child(summaryRoot != null ? summaryRoot.transform : null, "Title"), title, true, Juice.TitleEntrance);
        foreach (var f in new[] { "scoreText", "stagesClearedText", "movesText", "damageTakenText",
                     "longestChainText", "symbolsClearedText", "madnessSymbolsClearedText", "durationText" })
            Style(Ref<TMP_Text>(summary, f), soft);
        StyleButtonLabel(Ref<Button>(summary, "dismissButton"));

        // --- Feature panels: titles drop in and bob, Continue buttons breathe
        if (root != null)
        {
            foreach (var name in new[] { "KebabPanel", "SpinsIntroPanel", "CollectTilesPanel", "DiscoPanel", "LuckyTicketPanel", "CookiePanel" })
            {
                var p = root.Find(name);
                if (p == null) continue;
                bool titleDone = false;
                foreach (Transform c in p)
                {
                    if (c.name == "Cookie" || c.name == "PowerupButton") continue;
                    var b = c.GetComponent<Button>();
                    if (b != null) { StyleButtonLabel(b, Juice.Pulse); continue; }
                    var t = c.GetComponent<TMP_Text>();
                    if (t != null && !titleDone) { Style(t, title, true, Juice.TitleWave); titleDone = true; }
                }
            }
            var cookie = root.Find("CookiePanel/PowerupButton");
            if (cookie != null)
            {
                Style(Child(cookie, "Title"), bold);
                Style(Child(cookie, "Descriprion"), soft);
            }

            var tile = root.Find("TileCollectPanel");
            if (tile != null)
                foreach (Transform c in tile)
                {
                    var t = c.GetComponent<TMP_Text>();
                    if (t != null) { Style(t, title, true, Juice.TitleEntrance); break; }
                }

            var spins = root.Find("FreeSpinsPanel");
            if (spins != null)
            {
                Style(Child(spins, "FreeSpinsRemaining"), title, true, Juice.Pop);
                var spin = spins.Find("FreeSpinsButton");
                if (spin != null) StyleButtonLabel(spin.GetComponent<Button>(), Juice.Pulse);
            }
        }
        log.AppendLine("  Scene texts styled by role (HUD, popup, map, shop, game over, summary, feature panels)");
    }

    private static void StylePrefabs()
    {
        var shop = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        var slot = Ref<ShopOfferSlot>(shop, "slotPrefab");
        if (slot != null)
            EditPrefab(AssetDatabase.GetAssetPath(slot), rootGo =>
            {
                var s = rootGo.GetComponent<ShopOfferSlot>();
                Style(Ref<TMP_Text>(s, "titleText"), bold);
                Style(Ref<TMP_Text>(s, "descriptionText"), soft);
                Style(Ref<TMP_Text>(s, "priceText"), bold);
                Style(Ref<TMP_Text>(s, "stockText"), soft);
                StyleButtonLabel(Ref<Button>(s, "buyButton"));
                var sold = Ref<GameObject>(s, "soldRoot");
                if (sold != null) Style(sold.GetComponentInChildren<TMP_Text>(true), danger);
            });

        var map = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        var node = Ref<Button>(map, "nodePrefab");
        if (node != null)
            EditPrefab(AssetDatabase.GetAssetPath(node), rootGo =>
            {
                foreach (var t in rootGo.GetComponentsInChildren<TMP_Text>(true)) Style(t, bold);
            });

        if (AssetDatabase.LoadAssetAtPath<GameObject>(ComboPrefabPath) != null)
            EditPrefab(ComboPrefabPath, rootGo =>
            {
                // Combo colours are set per popup by code, so no gradient here - just the slot look.
                foreach (var t in rootGo.GetComponentsInChildren<TMP_Text>(true))
                    Style(t, t is TextMeshPro ? titleWorld : title);
            });
        log.AppendLine("  Prefabs styled: shop card, map node, combo popup");
    }

    private static void EditPrefab(string path, System.Action<GameObject> edit)
    {
        if (string.IsNullOrEmpty(path)) return;
        var rootGo = PrefabUtility.LoadPrefabContents(path);
        try
        {
            edit(rootGo);
            PrefabUtility.SaveAsPrefabAsset(rootGo, path);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(rootGo);
        }
    }

    // ================================================================= Match FX

    private static void SetupMatchFx(Fx fx)
    {
        var mfx = Object.FindAnyObjectByType<MatchFX>(FindObjectsInactive.Include);
        if (mfx == null)
        {
            var go = new GameObject("MatchFX");
            Undo.RegisterCreatedObjectUndo(go, "Create MatchFX");
            mfx = Undo.AddComponent<MatchFX>(go);
            log.AppendLine("  + MatchFX object in the scene");
        }

        var so = new SerializedObject(mfx);
        so.FindProperty("glowMaterial").objectReferenceValue = fx.glow;
        so.FindProperty("starMaterial").objectReferenceValue = fx.star;
        so.FindProperty("ringMaterial").objectReferenceValue = fx.ring;
        so.FindProperty("confettiMaterial").objectReferenceValue = fx.confetti;
        so.FindProperty("coinMaterial").objectReferenceValue = fx.coin;

        var hud = Object.FindAnyObjectByType<HudExtrasUI>(FindObjectsInactive.Include);
        var coin = Ref<TMP_Text>(hud, "coinText");
        var hearts = Ref<TMP_Text>(hud, "hpLabel");
        var objectives = Ref<TMP_Text>(hud, "objectivesText");
        if (coin != null) so.FindProperty("coinAnchor").objectReferenceValue = coin.rectTransform;
        if (hearts != null) so.FindProperty("heartsAnchor").objectReferenceValue = hearts.rectTransform;
        if (objectives != null) so.FindProperty("objectivesAnchor").objectReferenceValue = objectives.rectTransform;
        so.ApplyModifiedProperties();
        log.AppendLine("  MatchFX wired (tile bursts, specials, combos, coins, hearts, objectives, stage clear)");
    }

    private static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        var parts = path.Split('/');
        string current = parts[0];
        for (int i = 1; i < parts.Length; i++)
        {
            string next = current + "/" + parts[i];
            if (!AssetDatabase.IsValidFolder(next)) AssetDatabase.CreateFolder(current, parts[i]);
            current = next;
        }
    }
}
