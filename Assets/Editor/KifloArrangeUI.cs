using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Menu: Kiflo > Arrange UI
///
/// Re-lays out the gameplay canvas around the board. The board is world-space and (with the camera
/// at orthographic size 7) fills the screen from 17.8% to 89.3% of its height, so the HUD lives in
/// the two bands around it - anchored as screen fractions, so it lines up on any aspect ratio:
///
///   TOP    (89.3%-100%): Stage / Moves (muted)     GOAL (bright)     Score (muted)
///   BOTTOM (0%-17.8%):   ---- thin Madness line ----
///                        hearts                                   (coin) 145
///                        * bonus objectives (small, muted)
///
/// The HUD is kept quiet so the board is the focus: no boxes, muted colours, and elements only
/// pop when their value changes (see HudExtrasUI).
///
/// It also tidies the overlays: map (full screen + title), shop background, Game Over card,
/// Run Summary column, the feature intro panels (title high, Continue low, same everywhere),
/// the Free Spins bar and the popup card.
///
/// Panels animate in and out (UIPanelTween + UIAnim) and the HUD slides out of the way of them
/// (HudAutoHide).
///
/// Runs Kiflo > Wire Map + Shop UI first so the shop/map pieces exist. Existing objects are moved,
/// not replaced, so every script reference keeps working. Safe to run again. Ctrl+Z undoes it.
/// Save the scene afterwards.
/// </summary>
public static class KifloArrangeUI
{
    // Board band edges as screen fractions (camera ortho 7, board 7x10 at origin (-3,-4)).
    private const float TopBandMin = 0.893f;
    private const float BottomBandMax = 0.178f;

    private static readonly Color Band = new Color(0.055f, 0.04f, 0.11f, 0.67f);
    private static readonly Color Card = new Color(0.10f, 0.08f, 0.18f, 0.90f);
    private static readonly Color CardAccent = new Color(0.20f, 0.13f, 0.36f, 0.95f);
    private static readonly Color Overlay = new Color(0.06f, 0.05f, 0.12f, 0.97f);
    private static readonly Color Ink = Color.white;
    private static readonly Color Sub = new Color(0.745f, 0.77f, 0.92f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.31f);
    private static readonly Color HpColor = new Color(0.91f, 0.26f, 0.33f);
    private static readonly Color HpBack = new Color(0.16f, 0.08f, 0.12f, 1f);
    private static readonly Color MadColor = new Color(0.75f, 0.31f, 0.94f);
    private static readonly Color MadBack = new Color(0.12f, 0.08f, 0.18f, 1f);
    private static readonly Color Danger = new Color(1f, 0.36f, 0.42f);

    private static readonly string[] IntroPanels =
        { "KebabPanel", "SpinsIntroPanel", "CollectTilesPanel", "DiscoPanel", "LuckyTicketPanel", "CookiePanel" };
    private static readonly HashSet<string> IntroSkip = new HashSet<string> { "Cookie", "PowerupButton" };

    private static Sprite rounded;
    private static Sprite knob;
    private static StringBuilder log;

    // [MenuItem("Kiflo/Arrange UI")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Arrange()
    {
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        if (ui == null)
        {
            Debug.LogError("[KifloArrangeUI] No UIManager in the open scene - open the gameplay scene first.");
            return;
        }

        MapShopSceneWiring.Wire();

        Undo.SetCurrentGroupName("Arrange UI");
        int group = Undo.GetCurrentGroup();
        log = new StringBuilder("[KifloArrangeUI] Done:\n");
        rounded = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        knob = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        var so = new SerializedObject(ui);
        var scoreText = Ref<TMP_Text>(so, "scoreText");
        var movesText = Ref<TMP_Text>(so, "movesText");
        var stageText = Ref<TMP_Text>(so, "stageText");
        var goalText = Ref<TMP_Text>(so, "goalText");
        var messageText = Ref<TMP_Text>(so, "messageText");
        var healthSlider = Ref<Slider>(so, "healthSlider");
        var retryButton = Ref<Button>(so, "newRunButton");
        var gameOverPanel = Ref<GameObject>(so, "gameOverPanel");
        var runSummary = Ref<RunSummaryPanel>(so, "runSummaryPanel");

        var anyText = goalText != null ? goalText : scoreText;
        if (anyText == null || anyText.canvas == null)
        {
            Debug.LogError("[KifloArrangeUI] UIManager's text references are empty - can't find the canvas.");
            return;
        }
        var root = (RectTransform)anyText.canvas.rootCanvas.transform;

        BuildTopHud(root, stageText, movesText, goalText, scoreText);
        BuildBottomHud(root, healthSlider);
        PlaceMessage(messageText);
        ArrangeMap();
        ArrangeShop();
        ArrangeGameOver(gameOverPanel, retryButton);
        ArrangeRunSummary(runSummary);
        foreach (var name in IntroPanels) ArrangeIntroPanel(root, name);
        ArrangeTileCollect(root);
        ArrangeFreeSpins(root);
        ArrangePopup();
        SetupHudAutoHide(root, gameOverPanel, runSummary);
        SetupPanelTweens(root, gameOverPanel, runSummary);
        StylePrimaryButtons(root, retryButton, runSummary);
        HideKebabFloorOutsideFeature();
        log.AppendLine(KifloSlotTheme.Apply()); // keep the plum slot theme after re-arranging

        Undo.CollapseUndoOperations(group);
        EditorSceneManager.MarkSceneDirty(root.gameObject.scene);
        Debug.Log(log.ToString());
    }

    // ================================================================= HUD
    //
    // Quiet by design: no boxes or band backgrounds, so the board sits on the background art. The
    // goal is the only bright element; everything else is small and muted, and HudExtrasUI makes
    // an element pop only when its value changes.

    private static readonly Color Muted = new Color(0.80f, 0.82f, 0.92f, 0.72f);
    private static readonly Color Dim = new Color(0.80f, 0.82f, 0.92f, 0.50f);
    private static readonly Color MutedGold = new Color(1f, 0.82f, 0.31f, 0.80f);
    // Horizontal edges of the board on screen (7 cells of 1 unit in a 7.875-unit-wide view).
    private const float BoardLeft = 0.056f;
    private const float BoardRight = 0.944f;

    private static void BuildTopHud(RectTransform root, TMP_Text stage, TMP_Text moves, TMP_Text goal, TMP_Text score)
    {
        var top = GetOrCreate(root, "HUD_Top");
        Stretch(top, new Vector2(0f, TopBandMin), Vector2.one);
        HideImage(top.gameObject);
        Undo.SetSiblingIndex(top, 0, "HUD order");

        // Stage number and moves now live on the map screen (MapScreenUI subtitle). The texts stay
        // in the scene - UIManager still writes to them - they're just not shown during play.
        foreach (var t in new[] { stage, moves })
        {
            if (t == null) continue;
            Move(t, top);
            Undo.RecordObject(t.gameObject, "Hide from HUD");
            t.gameObject.SetActive(false);
        }
        // Goal: the one bright element, centred. Score: small and muted underneath it.
        if (goal != null)
        {
            Move(goal, top);
            Stretch(goal.rectTransform, new Vector2(0.08f, 0.36f), new Vector2(0.92f, 0.94f));
            Style(goal, 24, 46, Ink, true, TextAlignmentOptions.Center, true);
        }
        if (score != null)
        {
            Move(score, top);
            Stretch(score.rectTransform, new Vector2(0.25f, 0.06f), new Vector2(0.75f, 0.38f));
            Style(score, 18, 28, Muted, true, TextAlignmentOptions.Center, false);
        }

        // Boxes from the earlier, busier layout.
        RemoveIfPresent(top, "StageCard");
        RemoveIfPresent(top, "GoalCard");
        RemoveIfPresent(top, "ScoreCard");
        log.AppendLine("  HUD top: Goal (centre) with a small muted Score under it; Stage/Moves moved to the map screen");
    }

    private static void BuildBottomHud(RectTransform root, Slider slider)
    {
        var bottom = GetOrCreate(root, "HUD_Bottom");
        Stretch(bottom, Vector2.zero, new Vector2(1f, BottomBandMax));
        HideImage(bottom.gameObject);
        Undo.SetSiblingIndex(bottom, 1, "HUD order");

        var hud = bottom.GetComponent<HudExtrasUI>();
        if (hud == null) hud = Undo.AddComponent<HudExtrasUI>(bottom.gameObject);
        var hudSo = new SerializedObject(hud);

        // --- Madness meter: a thin line right under the board, the width of the board.
        var mad = GetOrCreate(bottom, "MadnessBar");
        Stretch(mad, new Vector2(BoardLeft, 0.855f), new Vector2(BoardRight, 0.895f));
        Paint(mad.gameObject, new Color(1f, 1f, 1f, 0.08f), true, 1.5f);
        var madFill = GetOrCreate(mad, "Fill");
        Stretch(madFill, Vector2.zero, new Vector2(0.4f, 1f));
        Paint(madFill.gameObject, MadColor, true, 1.5f);
        RemoveIfPresent(mad, "Label");
        hudSo.FindProperty("madnessFill").objectReferenceValue = madFill;

        // --- Health: hearts on the left. The slider bar is hidden (UIManager still updates it).
        var hpLabel = FindTextByName(root, " Hp") ?? FindTextByName(root, "Hp") ?? FindTextByName(root, "HpLabel");
        if (hpLabel == null) hpLabel = CreateText(bottom, "HpLabel");
        Move(hpLabel, bottom);
        Stretch(hpLabel.rectTransform, new Vector2(BoardLeft, 0.52f), new Vector2(0.62f, 0.78f));
        Style(hpLabel, 28, 48, Ink, false, TextAlignmentOptions.Left, false);
        hudSo.FindProperty("hpLabel").objectReferenceValue = hpLabel;
        if (slider != null)
        {
            Move(slider, bottom);
            Undo.RecordObject(slider.gameObject, "Hide HP bar");
            slider.gameObject.SetActive(false);
        }

        // --- Coins: small, muted gold, right.
        TMP_Text coinText = FindTextByName(bottom, "CoinText");
        if (coinText == null) coinText = CreateText(bottom, "CoinText");
        Move(coinText, bottom);
        Stretch(coinText.rectTransform, new Vector2(0.62f, 0.52f), new Vector2(BoardRight, 0.78f));
        Style(coinText, 22, 34, MutedGold, true, TextAlignmentOptions.Right, false);
        hudSo.FindProperty("coinText").objectReferenceValue = coinText;

        // --- Bonus objectives: small muted lines underneath, no box.
        TMP_Text objText = FindTextByName(bottom, "ObjectivesText");
        if (objText == null) { objText = CreateText(bottom, "ObjectivesText"); objText.text = ""; }
        Move(objText, bottom);
        Stretch(objText.rectTransform, new Vector2(BoardLeft, 0.06f), new Vector2(BoardRight, 0.46f));
        Style(objText, 16, 26, Ink, false, TextAlignmentOptions.TopLeft, true);
        hudSo.FindProperty("objectivesText").objectReferenceValue = objText;
        hudSo.FindProperty("objectivesRoot").objectReferenceValue = objText.gameObject;
        hudSo.FindProperty("objectiveColor").colorValue = Muted;
        hudSo.FindProperty("progressColor").colorValue = Dim;
        hudSo.FindProperty("coinFormat").stringValue = "● {0}";

        RemoveIfPresent(bottom, "ObjectivesCard");
        RemoveIfPresent(bottom, "CoinsCard");

        hudSo.ApplyModifiedProperties();
        log.AppendLine("  HUD bottom: thin Madness line, hearts, small coins, muted objectives (HP bar hidden)");
    }

    private static void HideImage(GameObject go)
    {
        var img = go.GetComponent<Image>();
        if (img == null) return;
        Rec(img);
        img.enabled = false;
    }

    private static void RemoveIfPresent(Transform parent, string name)
    {
        var t = parent.Find(name);
        if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
    }

    private static void PlaceMessage(TMP_Text message)
    {
        if (message == null) return;
        // Banner across the top of the board (UIManager's message text - it's disabled in the scene).
        Center(message.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 640f), new Vector2(960f, 120f));
        Style(message, 28, 64, Ink, true, TextAlignmentOptions.Center, true);
    }

    // ================================================================= Overlays

    private static void ArrangeMap()
    {
        var mapUI = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        if (mapUI == null) return;
        var so = new SerializedObject(mapUI);
        var panel = Ref<GameObject>(so, "mapPanel");
        var scroll = Ref<ScrollRect>(so, "scrollRect");
        var coins = Ref<TMP_Text>(so, "coinText");
        if (panel == null) return;

        var prt = (RectTransform)panel.transform;
        Stretch(prt, Vector2.zero, Vector2.one);
        Paint(panel, Overlay, false);

        if (scroll != null)
        {
            Stretch((RectTransform)scroll.transform, new Vector2(0f, 0.03f), new Vector2(1f, 0.855f));
            var scrollImg = scroll.GetComponent<Image>();
            if (scrollImg != null) { Rec(scrollImg); scrollImg.color = new Color(1f, 1f, 1f, 0f); }
            if (scroll.viewport != null) Stretch(scroll.viewport, Vector2.zero, Vector2.one);
        }

        var title = GetOrCreateText(prt, "MapTitle", "CHOOSE YOUR PATH");
        Stretch(title.rectTransform, new Vector2(0.12f, 0.905f), new Vector2(0.78f, 0.975f));
        Style(title, 36, 72, Ink, true, TextAlignmentOptions.Center, false);

        var subtitle = GetOrCreateText(prt, "MapSubtitle", "Stage 4 cleared in 34 moves");
        Stretch(subtitle.rectTransform, new Vector2(0.12f, 0.865f), new Vector2(0.78f, 0.905f));
        Style(subtitle, 20, 34, Muted, true, TextAlignmentOptions.Center, false);
        var subProp = so.FindProperty("subtitleText");
        if (subProp != null) { subProp.objectReferenceValue = subtitle; so.ApplyModifiedProperties(); }

        if (coins != null)
        {
            Stretch(coins.rectTransform, new Vector2(0.78f, 0.905f), new Vector2(1f, 0.975f), Vector2.zero, new Vector2(-30f, 0f));
            Style(coins, 28, 56, Gold, true, TextAlignmentOptions.Right, false);
        }
        log.AppendLine("  Map: full screen, title + \"Stage N cleared in M moves\", coins top-right, map area below");
    }

    private static void ArrangeShop()
    {
        var shopUI = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        if (shopUI == null) return;
        var panel = Ref<GameObject>(new SerializedObject(shopUI), "shopPanel");
        if (panel == null) return;
        Stretch((RectTransform)panel.transform, Vector2.zero, Vector2.one);
        Paint(panel, Overlay, false);
        log.AppendLine("  Shop: full-screen dark background");

        var slot = Ref<ShopOfferSlot>(new SerializedObject(shopUI), "slotPrefab");
        if (slot != null) FixShopSlotPrefab(AssetDatabase.GetAssetPath(slot));
    }

    /// <summary>
    /// Shop card: the stock count ("2 left") gets its own line between the price and the Buy button
    /// instead of being appended to the title (where it ran into the price). Title and price shrink
    /// to fit instead of overflowing. Saved straight into the prefab (not undoable with Ctrl+Z).
    /// </summary>
    private static void FixShopSlotPrefab(string path)
    {
        if (string.IsNullOrEmpty(path)) return;
        var root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var slot = root.GetComponent<ShopOfferSlot>();
            if (slot == null) return;
            var rt = (RectTransform)root.transform;

            var title = rt.Find("Title");
            var titleText = title != null ? title.GetComponent<TMP_Text>() : null;
            if (titleText != null)
            {
                titleText.enableAutoSizing = true;
                titleText.fontSizeMin = 26f;
                titleText.fontSizeMax = 48f;
                titleText.textWrappingMode = TextWrappingModes.NoWrap;
                titleText.overflowMode = TextOverflowModes.Ellipsis;
            }

            var price = rt.Find("Price") as RectTransform;
            if (price != null)
            {
                SetCorner(price, new Vector2(1f, 1f), new Vector2(-30f, -18f), new Vector2(220f, 60f));
                var pt = price.GetComponent<TMP_Text>();
                if (pt != null)
                {
                    pt.enableAutoSizing = true;
                    pt.fontSizeMin = 28f;
                    pt.fontSizeMax = 52f;
                    pt.overflowMode = TextOverflowModes.Ellipsis;
                }
            }

            var buy = rt.Find("BuyButton") as RectTransform;
            if (buy != null) SetCorner(buy, new Vector2(1f, 0f), new Vector2(-30f, 20f), new Vector2(220f, 100f));

            var stockTr = rt.Find("StockText");
            TextMeshProUGUI stock;
            if (stockTr == null)
            {
                var go = new GameObject("StockText", typeof(RectTransform)) { layer = 5 };
                go.transform.SetParent(rt, false);
                stock = go.AddComponent<TextMeshProUGUI>();
            }
            else stock = stockTr.GetComponent<TextMeshProUGUI>();
            if (stock != null)
            {
                SetCorner(stock.rectTransform, new Vector2(1f, 1f), new Vector2(-30f, -84f), new Vector2(220f, 44f));
                stock.text = "2 left";
                stock.enableAutoSizing = true;
                stock.fontSizeMin = 18f;
                stock.fontSizeMax = 28f;
                stock.alignment = TextAlignmentOptions.Center;
                stock.color = Muted;
                stock.textWrappingMode = TextWrappingModes.NoWrap;
                stock.overflowMode = TextOverflowModes.Ellipsis;
                stock.raycastTarget = false;

                // Keep the SOLD overlay drawn on top of everything.
                var sold = rt.Find("Sold");
                if (sold != null) stock.transform.SetSiblingIndex(sold.GetSiblingIndex());

                var so = new SerializedObject(slot);
                so.FindProperty("stockText").objectReferenceValue = stock;
                var fmt = so.FindProperty("stockFormat");
                if (fmt != null) fmt.stringValue = "{0} left";
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(root, path);
            log.AppendLine("  Shop card: stock count on its own line under the price (" + path + ")");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    /// <summary>Fixed-size element pinned to a corner of its parent (pivot = that corner).</summary>
    private static void SetCorner(RectTransform rt, Vector2 corner, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = corner;
        rt.pivot = corner;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    /// <summary>
    /// Feature panels, the map, shop, Game Over and Run Summary all cover the HUD bands. Instead of
    /// stacking on top of the HUD (and letting it peek through), the HUD fades out while any of them
    /// is showing. Free Spins' SPIN bar only covers the bottom band; the Tile Collect banner only
    /// covers the top band.
    /// </summary>
    private static void SetupHudAutoHide(RectTransform root, GameObject gameOver, RunSummaryPanel summary)
    {
        var shared = new List<GameObject>();
        foreach (var name in IntroPanels)
        {
            var p = root.Find(name);
            if (p != null) shared.Add(p.gameObject);
        }
        if (gameOver != null) shared.Add(gameOver);
        if (summary != null)
        {
            var sroot = Ref<GameObject>(new SerializedObject(summary), "root");
            shared.Add(sroot != null ? sroot : summary.gameObject);
        }
        var mapUI = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        if (mapUI != null)
        {
            var mp = Ref<GameObject>(new SerializedObject(mapUI), "mapPanel");
            if (mp != null) shared.Add(mp);
        }
        var shopUI = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        if (shopUI != null)
        {
            var sp = Ref<GameObject>(new SerializedObject(shopUI), "shopPanel");
            if (sp != null) shared.Add(sp);
        }

        var topList = new List<GameObject>(shared);
        var tile = root.Find("TileCollectPanel");
        if (tile != null) topList.Add(tile.gameObject);

        var bottomList = new List<GameObject>(shared);
        var spins = root.Find("FreeSpinsPanel");
        if (spins != null) bottomList.Add(spins.gameObject);

        AddAutoHide(root.Find("HUD_Top"), topList, new Vector2(0f, 60f));
        AddAutoHide(root.Find("HUD_Bottom"), bottomList, new Vector2(0f, -60f));
        log.AppendLine($"  HUD fades out while a feature panel / map / shop / Game Over is showing ({shared.Count + 1} panels watched per band)");
    }

    private static void AddAutoHide(Transform band, List<GameObject> watch, Vector2 slide)
    {
        if (band == null) return;
        if (band.GetComponent<CanvasGroup>() == null) Undo.AddComponent<CanvasGroup>(band.gameObject);
        var hide = band.GetComponent<HudAutoHide>();
        if (hide == null) hide = Undo.AddComponent<HudAutoHide>(band.gameObject);

        var so = new SerializedObject(hide);
        var list = so.FindProperty("hideWhileActive");
        list.arraySize = watch.Count;
        for (int i = 0; i < watch.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = watch[i];
        var slideProp = so.FindProperty("slideOffset");
        if (slideProp != null) slideProp.vector2Value = slide;
        so.ApplyModifiedProperties();
    }

    /// <summary>
    /// Enter/exit animations (UIPanelTween). Full-screen panels: background fades, then titles,
    /// rows and buttons rise in one after another. Popup card: pops in. Tile Collect banner slides
    /// down from the top; the Free Spins bar slides up from the bottom. Exits play when the panel
    /// is hidden through UIAnim (all of these panels' scripts now do that).
    /// </summary>
    private static void SetupPanelTweens(RectTransform root, GameObject gameOver, RunSummaryPanel summary)
    {
        int count = 0;
        foreach (var name in IntroPanels)
        {
            var p = root.Find(name);
            if (p != null && AddTween(p.gameObject, UIPanelTween.Style.Overlay)) count++;
        }
        if (AddTween(gameOver, UIPanelTween.Style.Overlay)) count++;
        if (summary != null && AddTween(Ref<GameObject>(new SerializedObject(summary), "root"), UIPanelTween.Style.Overlay)) count++;

        var mapUI = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        if (mapUI != null && AddTween(Ref<GameObject>(new SerializedObject(mapUI), "mapPanel"), UIPanelTween.Style.Overlay)) count++;
        var shopUI = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        if (shopUI != null && AddTween(Ref<GameObject>(new SerializedObject(shopUI), "shopPanel"), UIPanelTween.Style.Overlay)) count++;

        var popup = Object.FindAnyObjectByType<PopupView>(FindObjectsInactive.Include);
        if (popup != null && AddTween(Ref<GameObject>(new SerializedObject(popup), "root"), UIPanelTween.Style.Overlay)) count++;

        var tile = root.Find("TileCollectPanel");
        if (tile != null && AddTween(tile.gameObject, UIPanelTween.Style.SlideFromTop)) count++;
        var spins = root.Find("FreeSpinsPanel");
        if (spins != null && AddTween(spins.gameObject, UIPanelTween.Style.SlideFromBottom)) count++;

        log.AppendLine($"  Enter/exit animations on {count} panels (UIPanelTween)");
    }

    private static bool AddTween(GameObject go, UIPanelTween.Style style)
    {
        if (go == null) return false;
        var tween = go.GetComponent<UIPanelTween>();
        if (tween == null) tween = Undo.AddComponent<UIPanelTween>(go);
        var so = new SerializedObject(tween);
        so.FindProperty("style").enumValueIndex = (int)style;
        so.ApplyModifiedProperties();
        return true;
    }

    /// <summary>The dark red asteroid floor (AsteroidKillZone) is only needed during Kebab Karnage:
    /// hide it, and let KebabKarnageManager show it while the mode runs (its Show While Active list).</summary>
    private static void HideKebabFloorOutsideFeature()
    {
        var manager = Object.FindAnyObjectByType<KebabKarnageManager>(FindObjectsInactive.Include);
        if (manager == null) return;
        var so = new SerializedObject(manager);
        var list = so.FindProperty("showWhileActive");
        if (list == null) return;

        foreach (var zone in Object.FindObjectsByType<AsteroidKillZone>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var go = zone.gameObject;
            bool listed = false;
            for (int i = 0; i < list.arraySize; i++)
                if (list.GetArrayElementAtIndex(i).objectReferenceValue == go) listed = true;
            if (!listed)
            {
                list.arraySize++;
                list.GetArrayElementAtIndex(list.arraySize - 1).objectReferenceValue = go;
            }
            Undo.RecordObject(go, "Hide asteroid floor");
            go.SetActive(false);
            log.AppendLine($"  '{go.name}' (asteroid floor) hidden outside Kebab Karnage");
        }
        so.ApplyModifiedProperties();
    }

    private static void ArrangeGameOver(GameObject panel, Button retry)
    {
        if (panel == null) return;
        var prt = (RectTransform)panel.transform;
        Stretch(prt, Vector2.zero, Vector2.one);
        Paint(panel, new Color(0.02f, 0.01f, 0.05f, 0.82f), false);

        var title = GetOrCreateText(prt, "Title", "GAME OVER");
        Center(title.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, 200f), new Vector2(960f, 180f));
        Style(title, 60, 120, Danger, true, TextAlignmentOptions.Center, false);

        if (retry != null)
            Center((RectTransform)retry.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -60f), new Vector2(560f, 170f));
        log.AppendLine("  Game Over: full-screen dim, title, Retry centred");
    }

    private static void ArrangeRunSummary(RunSummaryPanel summary)
    {
        if (summary == null) return;
        var so = new SerializedObject(summary);
        var rootGo = Ref<GameObject>(so, "root");
        if (rootGo == null) return;
        var rrt = (RectTransform)rootGo.transform;
        Stretch(rrt, Vector2.zero, Vector2.one);
        Paint(rootGo, Overlay, false);

        var title = GetOrCreateText(rrt, "Title", "RUN SUMMARY");
        Center(title.rectTransform, new Vector2(0.5f, 1f), new Vector2(0f, -220f), new Vector2(960f, 140f));
        Style(title, 48, 90, Gold, true, TextAlignmentOptions.Center, false);

        string[] rows =
        {
            "scoreText", "stagesClearedText", "movesText", "damageTakenText",
            "longestChainText", "symbolsClearedText", "madnessSymbolsClearedText", "durationText"
        };
        float y = 470f;
        foreach (var field in rows)
        {
            var t = Ref<TMP_Text>(so, field);
            if (t == null) continue;
            Center(t.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(900f, 86f));
            Style(t, 26, 46, Ink, false, TextAlignmentOptions.Center, false);
            y -= 100f;
        }

        var icons = Ref<Transform>(so, "powerupIconContainer") as RectTransform;
        if (icons != null) Center(icons, new Vector2(0.5f, 0.5f), new Vector2(0f, y - 40f), new Vector2(900f, 110f));

        var dismiss = Ref<Button>(so, "dismissButton");
        if (dismiss != null)
            Center((RectTransform)dismiss.transform, new Vector2(0.5f, 0.5f), new Vector2(0f, -560f), new Vector2(560f, 170f));
        log.AppendLine("  Run Summary: title + even stat column + Continue");
    }

    private static void ArrangeIntroPanel(RectTransform root, string panelName)
    {
        var panel = root.Find(panelName) as RectTransform;
        if (panel == null) return;

        bool titleDone = false;
        foreach (Transform child in panel)
        {
            if (IntroSkip.Contains(child.name)) continue;
            var crt = child as RectTransform;
            if (crt == null) continue;

            var button = child.GetComponent<Button>();
            if (button != null)
            {
                Center(crt, new Vector2(0.5f, 0.14f), Vector2.zero, new Vector2(560f, 170f));
                continue;
            }

            var text = child.GetComponent<TMP_Text>();
            if (text != null && !titleDone)
            {
                titleDone = true;
                Stretch(crt, new Vector2(0f, 0.78f), new Vector2(1f, 0.93f), new Vector2(60f, 0f), new Vector2(-60f, 0f));
                Style(text, 56, 120, Ink, true, TextAlignmentOptions.Center, true);
            }
        }
        log.AppendLine($"  {panelName}: title high, button low");
    }

    private static void ArrangeTileCollect(RectTransform root)
    {
        var panel = root.Find("TileCollectPanel") as RectTransform;
        if (panel == null) return;
        // The top HUD fades out while this panel shows (HudAutoHide), so no backing is needed.
        RemoveIfPresent(panel, "Backing");

        foreach (Transform child in panel)
        {
            var text = child.GetComponent<TMP_Text>();
            if (text == null) continue;
            Stretch(text.rectTransform, new Vector2(0f, TopBandMin), Vector2.one, new Vector2(24f, 12f), new Vector2(-24f, -12f));
            Style(text, 32, 72, Gold, true, TextAlignmentOptions.Center, false);
            break;
        }
        log.AppendLine("  TileCollectPanel: banner over the top band");
    }

    private static void ArrangeFreeSpins(RectTransform root)
    {
        var panel = root.Find("FreeSpinsPanel") as RectTransform;
        if (panel == null) return;
        // The bottom HUD fades out while this panel shows (HudAutoHide), so no backing is needed.
        RemoveIfPresent(panel, "Backing");

        var spin = panel.Find("FreeSpinsButton") as RectTransform;
        if (spin != null) Center(spin, new Vector2(0.5f, 0f), new Vector2(0f, 120f), new Vector2(480f, 160f));

        var remaining = panel.Find("FreeSpinsRemaining");
        var rt = remaining != null ? remaining.GetComponent<TMP_Text>() : null;
        if (rt != null)
        {
            Center(rt.rectTransform, new Vector2(0.5f, 0f), new Vector2(0f, 272f), new Vector2(700f, 70f));
            Style(rt, 26, 52, Gold, true, TextAlignmentOptions.Center, false);
        }
        log.AppendLine("  FreeSpinsPanel: SPIN bar over the bottom band");
    }

    /// <summary>
    /// Popup / tutorial card: a dimmed full-screen backdrop ("Modal", the popup's root) holding a
    /// card that sizes itself to its content - icon, eyebrow ("TIP  1/3"), title, a short gold
    /// divider, body text and a full-width button. Works whether or not this ran before.
    /// </summary>
    private static void ArrangePopup()
    {
        var view = Object.FindAnyObjectByType<PopupView>(FindObjectsInactive.Include);
        if (view == null) return;
        var so = new SerializedObject(view);
        var title = Ref<TMP_Text>(so, "titleText");
        var body = Ref<TMP_Text>(so, "bodyText");
        var viewRt = (RectTransform)view.transform;

        // The card is the old root ("Panel") - find it wherever it currently lives.
        Transform cardT = null;
        foreach (var t in viewRt.GetComponentsInChildren<Transform>(true))
            if (t.name == "Panel" && t != viewRt) { cardT = t; break; }
        if (cardT == null)
        {
            log.AppendLine("  ! Popup: couldn't find its 'Panel' card - skipped");
            return;
        }
        var card = (RectTransform)cardT;

        // Backdrop
        var modal = GetOrCreate(viewRt, "Modal");
        Stretch(modal, Vector2.zero, Vector2.one);
        var dim = Paint(modal.gameObject, new Color(0.02f, 0.01f, 0.06f, 0.72f), false);
        dim.raycastTarget = true; // swallow taps meant for whatever is behind the popup
        Undo.SetSiblingIndex(modal, viewRt.childCount - 1, "Modal on top");
        Move(card, modal);

        // Card
        Rec(card);
        card.anchorMin = card.anchorMax = card.pivot = new Vector2(0.5f, 0.5f);
        card.anchoredPosition = Vector2.zero;
        card.sizeDelta = new Vector2(900f, card.sizeDelta.y);
        Paint(card.gameObject, new Color(0.12f, 0.09f, 0.22f, 0.98f));
        var oldTween = card.GetComponent<UIPanelTween>();
        if (oldTween != null) Undo.DestroyObjectImmediate(oldTween); // the backdrop animates now

        var vlg = card.GetComponent<VerticalLayoutGroup>();
        if (vlg == null) vlg = Undo.AddComponent<VerticalLayoutGroup>(card.gameObject);
        Rec(vlg);
        vlg.padding = new RectOffset(56, 56, 48, 44);
        vlg.spacing = 20f;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var fitter = card.GetComponent<ContentSizeFitter>();
        if (fitter == null) fitter = Undo.AddComponent<ContentSizeFitter>(card.gameObject);
        Rec(fitter);
        fitter.horizontalFit = ContentSizeFitter.FitMode.Unconstrained;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        // 0 Icon
        var icon = GetOrCreate(card, "Icon");
        var iconImg = Paint(icon.gameObject, Color.white, false);
        iconImg.sprite = null;
        iconImg.preserveAspect = true;
        SetLayoutHeight(icon.gameObject, 170f);
        Undo.RecordObject(icon.gameObject, "Icon hidden");
        icon.gameObject.SetActive(false);

        // 1 Eyebrow
        var eyebrow = GetOrCreateText(card, "Eyebrow", "TIP");
        FixedText(eyebrow, 26f, Gold, true);
        Rec(eyebrow);
        eyebrow.characterSpacing = 12f;

        // 2 Title
        if (title != null)
        {
            Move(title, card);
            FixedText(title, 54f, Ink, true);
        }

        // 3 Divider (a short gold line, centred)
        var divider = GetOrCreate(card, "Divider");
        SetLayoutHeight(divider.gameObject, 6f);
        var line = GetOrCreate(divider, "Line");
        Center(line, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(140f, 5f));
        Paint(line.gameObject, new Color(Gold.r, Gold.g, Gold.b, 0.55f), true, 3f);

        // 4 Body
        if (body != null)
        {
            Move(body, card);
            FixedText(body, 38f, new Color(0.88f, 0.90f, 1f), false);
            Rec(body);
            body.lineSpacing = 8f;
            body.paragraphSpacing = 14f;
        }

        // 5 Button
        var buttons = card.Find("ButtonParent") as RectTransform;
        if (buttons == null) buttons = FindDeep(viewRt, "ButtonParent");
        if (buttons != null)
        {
            Move(buttons, card);
            SetLayoutHeight(buttons.gameObject, 140f);
            foreach (Transform b in buttons)
            {
                var brt = b as RectTransform;
                if (brt == null) continue;
                Stretch(brt, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(0f, -16f));
                StyleButton(b.GetComponent<Button>(), ButtonGreen);
            }
        }

        // Order top to bottom.
        int i = 0;
        foreach (var t in new Transform[] { icon, eyebrow != null ? eyebrow.transform : null,
                     title != null ? title.transform : null, divider, body != null ? body.transform : null, buttons })
            if (t != null) Undo.SetSiblingIndex(t, i++, "Popup order");

        so.FindProperty("root").objectReferenceValue = modal.gameObject;
        var iconProp = so.FindProperty("iconImage");
        if (iconProp != null) iconProp.objectReferenceValue = iconImg;
        var eyebrowProp = so.FindProperty("eyebrowText");
        if (eyebrowProp != null) eyebrowProp.objectReferenceValue = eyebrow;
        so.ApplyModifiedProperties();

        // PopupView.Awake hides the root at start; keep the edit-time state tidy too.
        Undo.RecordObject(modal.gameObject, "Popup hidden");
        modal.gameObject.SetActive(false);
        log.AppendLine("  Popup: dimmed backdrop + self-sizing card (icon, TIP n/m, title, divider, body, button)");
    }

    private static void SetLayoutHeight(GameObject go, float height)
    {
        var le = go.GetComponent<LayoutElement>();
        if (le == null) le = Undo.AddComponent<LayoutElement>(go);
        Rec(le);
        le.minHeight = height;
        le.preferredHeight = height;
        le.flexibleHeight = 0f;
    }

    /// <summary>Fixed-size, wrapping text for use inside a layout group (auto-size off, so the
    /// layout can measure it).</summary>
    private static void FixedText(TMP_Text t, float size, Color color, bool bold)
    {
        Style(t, size, size, color, bold, TextAlignmentOptions.Center, true);
        Rec(t);
        t.enableAutoSizing = false;
        t.fontSize = size;
        t.overflowMode = TextOverflowModes.Overflow;
    }

    private static RectTransform FindDeep(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
            if (t.name == name) return t as RectTransform;
        return null;
    }


    // ================================================================= Buttons

    private static readonly Color ButtonGreen = new Color(0.30f, 0.72f, 0.40f, 1f);
    private static readonly Color ButtonGold = new Color(0.96f, 0.66f, 0.18f, 1f);

    /// <summary>
    /// One readable button style everywhere the player has to tap to continue: rounded, coloured,
    /// white bold label. (The Button prefab is white with a dark label, which turned unreadable
    /// once labels went white.) Shop buttons keep their own colours from Wire Map + Shop UI.
    /// </summary>
    private static void StylePrimaryButtons(RectTransform root, Button retry, RunSummaryPanel summary)
    {
        int count = 0;
        foreach (var name in IntroPanels)
        {
            var p = root.Find(name);
            if (p == null) continue;
            foreach (Transform child in p)
            {
                if (IntroSkip.Contains(child.name)) continue;
                var b = child.GetComponent<Button>();
                if (b != null) { StyleButton(b, ButtonGreen); count++; }
            }
        }
        if (retry != null) { StyleButton(retry, ButtonGreen); count++; }
        if (summary != null)
        {
            var dismiss = Ref<Button>(new SerializedObject(summary), "dismissButton");
            if (dismiss != null) { StyleButton(dismiss, ButtonGreen); count++; }
        }
        var spins = root.Find("FreeSpinsPanel/FreeSpinsButton");
        if (spins != null) { StyleButton(spins.GetComponent<Button>(), ButtonGold); count++; }
        log.AppendLine($"  Buttons: {count + 1} restyled (rounded, coloured, white bold label)");
    }

    private static void StyleButton(Button b, Color color)
    {
        if (b == null) return;
        var img = Paint(b.gameObject, color);
        img.raycastTarget = true; // Paint turns this off - buttons need it
        Rec(b);
        b.targetGraphic = img;
        b.transition = Selectable.Transition.ColorTint;
        var c = b.colors;
        c.normalColor = Color.white;
        c.highlightedColor = new Color(0.93f, 0.93f, 0.93f, 1f);
        c.pressedColor = new Color(0.78f, 0.78f, 0.78f, 1f);
        c.selectedColor = Color.white;
        c.disabledColor = new Color(0.55f, 0.55f, 0.55f, 0.6f);
        c.fadeDuration = 0.08f;
        b.colors = c;

        var label = b.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            Stretch(label.rectTransform, Vector2.zero, Vector2.one, new Vector2(16f, 6f), new Vector2(-16f, -6f));
            Style(label, 28, 52, Ink, true, TextAlignmentOptions.Center, false);
        }
    }

    // ================================================================= Helpers

    private static T Ref<T>(SerializedObject so, string field) where T : Object
    {
        var p = so.FindProperty(field);
        return p != null ? p.objectReferenceValue as T : null;
    }

    private static void Rec(Object o) => Undo.RecordObject(o, "Arrange UI");

    private static RectTransform GetOrCreate(Transform parent, string name)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null) return existing;
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        go.transform.SetParent(parent, false);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return (RectTransform)go.transform;
    }

    private static TMP_Text GetOrCreateText(Transform parent, string name, string initial)
    {
        var rt = parent.Find(name);
        var existing = rt != null ? rt.GetComponent<TMP_Text>() : null;
        if (existing != null) return existing;
        var t = CreateText(parent, name);
        t.text = initial;
        return t;
    }

    private static TMP_Text CreateText(Transform parent, string name)
    {
        var rt = GetOrCreate(parent, name);
        var t = rt.GetComponent<TextMeshProUGUI>();
        if (t == null) t = Undo.AddComponent<TextMeshProUGUI>(rt.gameObject);
        return t;
    }

    private static TMP_Text FindTextByName(Transform root, string name)
    {
        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
            if (t.gameObject.name == name) return t;
        return null;
    }

    private static void Move(Component c, Transform newParent)
    {
        if (c.transform.parent != newParent)
            Undo.SetTransformParent(c.transform, newParent, "Move " + c.name);
        Rec(c.transform);
        c.transform.localScale = Vector3.one;
        c.transform.localRotation = Quaternion.identity;
    }

    /// <summary>Anchors to a region of the parent, inset by offsetMin (left/bottom) and offsetMax (right/top, usually negative).</summary>
    private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 offMin = default, Vector2 offMax = default)
    {
        Rec(rt);
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offMin;
        rt.offsetMax = offMax;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    /// <summary>Fixed-size element centred on an anchor point.</summary>
    private static void Center(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        Rec(rt);
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
        rt.localRotation = Quaternion.identity;
    }

    /// <summary>Gives the object an Image of `color` - a rounded card by default. Never blocks clicks.</summary>
    private static Image Paint(GameObject go, Color color, bool roundedCard = true, float cornerScale = 0.35f)
    {
        var img = go.GetComponent<Image>();
        if (img == null) img = Undo.AddComponent<Image>(go);
        Rec(img);
        if (roundedCard)
        {
            img.sprite = rounded;
            img.type = Image.Type.Sliced;
            img.pixelsPerUnitMultiplier = cornerScale;
        }
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    private static void Style(TMP_Text t, float min, float max, Color color, bool bold, TextAlignmentOptions align, bool wrap)
    {
        Rec(t);
        t.enableAutoSizing = true;
        t.fontSizeMin = min;
        t.fontSizeMax = max;
        t.fontSize = max;
        t.color = color;
        t.fontStyle = bold ? FontStyles.Bold : FontStyles.Normal;
        t.alignment = align;
        t.textWrappingMode = wrap ? TextWrappingModes.Normal : TextWrappingModes.NoWrap;
        t.overflowMode = TextOverflowModes.Ellipsis;
        t.richText = true;
        t.raycastTarget = false;
        t.margin = Vector4.zero;
    }
}
