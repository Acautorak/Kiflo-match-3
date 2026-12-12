#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > HUD Neon Makeover: the shop's golden-casino / neon treatment for the game screen,
/// kept light so the board stays the star.
/// - Goal: shiny gold plaque that hugs the goal text, pink neon edge, small chasing marquee bulbs.
/// - Score: gold. Hearts: pink neon glow. Coins: gold neon glow.
/// - Madness meter: thin gold tube with a magenta neon edge.
/// - Tutorial popup: gold card with a pink neon edge.
/// - Every game-screen button catches the diagonal screen-wide shine.
/// Safe to re-run; the slot theme re-applies it after Arrange UI / Make It Pop.
/// </summary>
public static class KifloHudNeon
{
    private const string ShopFolder = "Assets/Art/UI/Shop";
    private static readonly Color Pink = new Color(1f, 0.25f, 0.75f);
    private static readonly Color Magenta = new Color(0.85f, 0.3f, 1f);
    private static readonly Color GoldText = new Color(1f, 0.84f, 0.35f);

    // [MenuItem("Kiflo/HUD Neon Makeover")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    public static bool IsApplied(Transform canvasRoot) => canvasRoot != null && canvasRoot.Find("HUD_Top/GoalPlaque") != null;

    public static string Apply()
    {
        var card = KifloShopNeon.ImportSprite($"{ShopFolder}/ui_card_gold.png", new Vector4(56, 56, 56, 56));
        var edge = KifloShopNeon.ImportSprite($"{ShopFolder}/neon_edge.png", new Vector4(64, 64, 64, 64));
        var bulb = KifloShopNeon.ImportSprite($"{ShopFolder}/bulb.png", Vector4.zero);
        if (card == null || edge == null || bulb == null)
            return "[Kiflo] HUD neon: run Kiflo > Shop Neon Makeover first (it brings the gold card, neon edge and bulb sprites).";
        var shiny = KifloShopNeon.GetMaterial($"{ShopFolder}/Shop Shiny.mat", "Kiflo/UI/Shiny");
        var neonPink = KifloShopNeon.NeonTextMaterial("Neon",
            new Color(1f, 0.2f, 0.7f, 1f), new Color(1f, 0.25f, 0.75f, 0.9f), new Color(0.15f, 0.9f, 1f, 0.75f));
        var neonGold = KifloShopNeon.NeonTextMaterial("Neon Gold",
            new Color(0.55f, 0.25f, 0f, 1f), new Color(1f, 0.6f, 0.1f, 0.85f), new Color(0.35f, 0.1f, 0f, 0.6f));

        var root = FindUiRoot();
        if (root == null) return "[Kiflo] HUD neon: no Canvas with HUD_Top in the open scene.";
        var log = new System.Text.StringBuilder("[Kiflo] HUD neon makeover:\n");

        // --- Goal plaque
        var top = root.Find("HUD_Top");
        var goal = top.Find("Goal Text")?.GetComponent<TMP_Text>();
        if (goal != null)
        {
            var plaqueT = top.Find("GoalPlaque") as RectTransform;
            if (plaqueT == null)
            {
                var go = new GameObject("GoalPlaque", typeof(RectTransform)) { layer = 5 };
                Undo.RegisterCreatedObjectUndo(go, "HUD neon");
                plaqueT = (RectTransform)go.transform;
                plaqueT.SetParent(top, false);
            }
            plaqueT.SetSiblingIndex(goal.transform.GetSiblingIndex()); // right behind the goal text
            plaqueT.anchorMin = plaqueT.anchorMax = plaqueT.pivot = new Vector2(0.5f, 0.5f);
            var img = plaqueT.GetComponent<Image>();
            if (img == null) img = Undo.AddComponent<Image>(plaqueT.gameObject);
            img.sprite = card;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = 1.6f;
            img.material = shiny;
            img.raycastTarget = false;
            var plaqueEdge = KifloShopNeon.EnsureNeonEdge(plaqueT, "NeonEdge", edge, new Vector2(-18f, -18f), false);
            plaqueEdge.GetComponent<Image>().pixelsPerUnitMultiplier = 1.3f;

            var plaque = plaqueT.GetComponent<NeonPlaque>();
            if (plaque == null) plaque = Undo.AddComponent<NeonPlaque>(plaqueT.gameObject);
            var pso = new SerializedObject(plaque);
            pso.FindProperty("target").objectReferenceValue = goal;
            pso.FindProperty("bulbSprite").objectReferenceValue = bulb;
            pso.ApplyModifiedProperties();

            Undo.RecordObject(goal, "HUD neon");
            goal.enableVertexGradient = false;
            goal.color = Color.white;
            log.AppendLine("  Goal: gold plaque, pink neon edge, marquee bulbs");
        }
        var score = top.Find("Score")?.GetComponent<TMP_Text>();
        if (score != null) { Undo.RecordObject(score, "HUD neon"); score.enableVertexGradient = false; score.color = GoldText; }

        // --- Hearts + coins
        var hud = Object.FindFirstObjectByType<HudExtrasUI>(FindObjectsInactive.Include);
        if (hud != null)
        {
            var hso = new SerializedObject(hud);
            var hp = hso.FindProperty("hpLabel").objectReferenceValue as TMP_Text;
            if (hp != null && neonPink != null) { Undo.RecordObject(hp, "HUD neon"); hp.fontSharedMaterial = neonPink; }
            var coins = hso.FindProperty("coinText").objectReferenceValue as TMP_Text;
            if (coins != null && neonGold != null)
            {
                Undo.RecordObject(coins, "HUD neon");
                coins.fontSharedMaterial = neonGold;
                coins.enableVertexGradient = false;
                coins.color = new Color(1f, 0.93f, 0.62f);
            }
            log.AppendLine("  Hearts: pink neon. Coins: gold neon.");
        }

        // --- Madness meter tube
        var bar = root.Find("HUD_Bottom/MadnessBar");
        if (bar != null)
        {
            var barEdge = KifloShopNeon.EnsureNeonEdge(bar, "NeonEdge", edge, new Vector2(-24f, -24f), false);
            barEdge.GetComponent<Image>().pixelsPerUnitMultiplier = 2f;
            var pulse = new SerializedObject(barEdge.GetComponent<NeonPulse>());
            pulse.FindProperty("colorA").colorValue = Magenta;
            pulse.ApplyModifiedPropertiesWithoutUndo();

            var frameT = bar.Find("MeterFrame") as RectTransform;
            if (frameT == null)
            {
                var go = new GameObject("MeterFrame", typeof(RectTransform)) { layer = 5 };
                Undo.RegisterCreatedObjectUndo(go, "HUD neon");
                frameT = (RectTransform)go.transform;
                frameT.SetParent(bar, false);
            }
            frameT.SetSiblingIndex(1); // after the neon edge, before the fill
            frameT.anchorMin = Vector2.zero; frameT.anchorMax = Vector2.one;
            frameT.offsetMin = new Vector2(-10f, -8f); frameT.offsetMax = new Vector2(10f, 8f);
            var fimg = frameT.GetComponent<Image>();
            if (fimg == null) fimg = Undo.AddComponent<Image>(frameT.gameObject);
            fimg.sprite = card;
            fimg.type = Image.Type.Sliced;
            fimg.pixelsPerUnitMultiplier = 5.6f;
            fimg.material = shiny;
            fimg.raycastTarget = false;
            var le = frameT.GetComponent<LayoutElement>();
            if (le == null) le = frameT.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            log.AppendLine("  Madness meter: gold tube, magenta neon edge");
        }

        // --- Tutorial popup card
        var popup = Object.FindFirstObjectByType<PopupView>(FindObjectsInactive.Include);
        var cardT = popup != null ? popup.transform.Find("Modal/Panel") : null;
        if (cardT != null && cardT.TryGetComponent(out Image cimg))
        {
            Undo.RecordObject(cimg, "HUD neon");
            cimg.sprite = card;
            cimg.type = Image.Type.Sliced;
            cimg.pixelsPerUnitMultiplier = 1f;
            cimg.color = Color.white;
            cimg.material = shiny;
            KifloShopNeon.EnsureNeonEdge(cardT, "NeonEdge", edge, new Vector2(-20f, -20f), false);
            log.AppendLine("  Tutorial popup: gold card, pink neon edge");
        }

        // --- Shine on every game-screen button
        int shined = 0;
        var shop = root.Find("ShopScreen");
        var map = root.Find("MapPanel");
        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            if (b.name == "PowerupButton") continue;
            if (shop != null && b.transform.IsChildOf(shop)) continue;
            if (map != null && b.transform.IsChildOf(map)) continue;
            if (!(b.targetGraphic is Image bi)) continue;
            Undo.RecordObject(bi, "HUD neon");
            bi.material = shiny;
            shined++;
        }
        log.AppendLine($"  {shined} game-screen button(s) catch the shine");

        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        return log.Append("  Save the scene (Ctrl+S).").ToString();
    }

    private static Transform FindUiRoot()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("HUD_Top") != null) return c.transform;
        return null;
    }
}
#endif
