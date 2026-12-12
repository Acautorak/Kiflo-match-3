using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// One-click scene wiring for the run map + shop UI.
/// Menu: Kiflo > Wire Map + Shop UI
///
/// What it does (safe to run more than once - it only creates what's missing and only fills
/// references that are still empty, except the ScrollRect fix below):
///  1. Map ScrollRect: if its Content is missing or points at the Viewport itself, creates a real
///     "Content" child under the Viewport and assigns it. Adds a RectMask2D to the Viewport so
///     nodes outside the visible area are clipped.
///  2. MapScreenUI: adds a coin counter inside the map panel and a "Run Complete" panel (a sibling
///     of the map panel, since showing it hides the map panel), and wires both.
///  3. Builds Assets/Prefabs/ShopOfferSlot.prefab (icon, title, description, price, Buy button,
///     SOLD overlay) with every ShopOfferSlot field wired.
///  4. Fills the ShopScreen panel (title, coins, offers list, Reroll + Leave buttons) and wires
///     every ShopScreenUI field.
///
/// Everything is placeholder-styled (flat colours, default TMP font) so you can restyle it freely.
/// Ctrl+Z undoes the scene changes. Save the scene afterwards.
/// </summary>
public static class MapShopSceneWiring
{
    private const string SlotPrefabPath = "Assets/Prefabs/ShopOfferSlot.prefab";
    private const int UILayer = 5;
    private static bool buildingPrefab;

    private static readonly Color PanelDark = new Color(0.08f, 0.07f, 0.12f, 0.94f);
    private static readonly Color CardColor = new Color(0.18f, 0.16f, 0.26f, 1f);
    private static readonly Color BuyColor = new Color(0.30f, 0.70f, 0.35f, 1f);
    private static readonly Color RerollColor = new Color(0.35f, 0.45f, 0.85f, 1f);
    private static readonly Color LeaveColor = new Color(0.75f, 0.30f, 0.30f, 1f);
    private static readonly Color CoinColor = new Color(1f, 0.85f, 0.3f, 1f);

    // [MenuItem("Kiflo/Wire Map + Shop UI")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Wire()
    {
        var mapUI = Object.FindAnyObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        var shopUI = Object.FindAnyObjectByType<ShopScreenUI>(FindObjectsInactive.Include);
        if (mapUI == null || shopUI == null)
        {
            Debug.LogError("[MapShopSceneWiring] Couldn't find MapScreenUI and/or ShopScreenUI in the open scene. " +
                           "Open the gameplay scene first.");
            return;
        }

        Undo.SetCurrentGroupName("Wire Map + Shop UI");
        int undoGroup = Undo.GetCurrentGroup();
        var log = new StringBuilder("[MapShopSceneWiring] Done:\n");

        FixMapScroll(mapUI, log);
        WireMapExtras(mapUI, log);
        var slotPrefab = GetOrCreateSlotPrefab(log);
        WireShop(shopUI, slotPrefab, log);

        Undo.CollapseUndoOperations(undoGroup);
        EditorSceneManager.MarkSceneDirty(mapUI.gameObject.scene);
        Debug.Log(log.ToString());
    }

    // ---------------------------------------------------------------- Map

    private static void FixMapScroll(MapScreenUI mapUI, StringBuilder log)
    {
        var so = new SerializedObject(mapUI);
        var scroll = so.FindProperty("scrollRect").objectReferenceValue as ScrollRect;
        if (scroll == null)
        {
            log.AppendLine("  ! MapScreenUI.scrollRect is empty - assign the map's Scroll View, then run again.");
            return;
        }

        var viewport = scroll.viewport;
        if (viewport == null)
        {
            var vp = scroll.transform.Find("Viewport");
            viewport = vp != null ? (RectTransform)vp : (RectTransform)scroll.transform;
            Undo.RecordObject(scroll, "Set viewport");
            scroll.viewport = viewport;
        }

        if (viewport.GetComponent<Mask>() == null && viewport.GetComponent<RectMask2D>() == null)
        {
            Undo.AddComponent<RectMask2D>(viewport.gameObject);
            log.AppendLine("  + RectMask2D on map Viewport (clips nodes outside the view)");
        }

        bool contentBroken = scroll.content == null || scroll.content == viewport || scroll.content == scroll.transform;
        if (!contentBroken) return;

        var content = FindOrCreate("Content", viewport, out bool created);
        content.anchorMin = new Vector2(0f, 0f);
        content.anchorMax = new Vector2(1f, 0f);
        content.pivot = new Vector2(0.5f, 0f);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0f, 2000f); // MapScreenUI resizes this per map

        Undo.RecordObject(scroll, "Set content");
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        log.AppendLine(created
            ? "  + Map ScrollRect: created Viewport/Content and assigned it (Content was pointing at the Viewport)"
            : "  ~ Map ScrollRect: reassigned Content to the existing Viewport/Content");
    }

    private static void WireMapExtras(MapScreenUI mapUI, StringBuilder log)
    {
        var so = new SerializedObject(mapUI);
        var mapPanel = so.FindProperty("mapPanel").objectReferenceValue as GameObject;
        if (mapPanel == null)
        {
            log.AppendLine("  ! MapScreenUI.mapPanel is empty - skipped map coin text / run complete panel.");
            return;
        }

        var coinProp = so.FindProperty("coinText");
        if (coinProp.objectReferenceValue == null)
        {
            var coins = CreateText("CoinText", mapPanel.transform, "0", 56, TextAlignmentOptions.TopRight, CoinColor);
            SetRect(coins, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -20f), new Vector2(400f, 80f), new Vector2(1f, 1f));
            coinProp.objectReferenceValue = coins;
            log.AppendLine("  + Map coin counter (MapPanel/CoinText)");
        }

        var runProp = so.FindProperty("runCompletePanel");
        if (runProp.objectReferenceValue == null)
        {
            // Sibling of the map panel: HandleRunComplete hides the map panel and shows this one.
            var parent = mapPanel.transform.parent;
            var panel = FindOrCreate("RunCompletePanel", parent, out _);
            Stretch(panel);
            AddImage(panel.gameObject, PanelDark);
            panel.SetAsLastSibling();

            var title = CreateText("Title", panel, "RUN COMPLETE!", 96, TextAlignmentOptions.Center, CoinColor);
            SetRect(title, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, 80f), new Vector2(0f, 160f));
            var sub = CreateText("Subtitle", panel, "You beat the boss.", 52, TextAlignmentOptions.Center, Color.white);
            SetRect(sub, new Vector2(0f, 0.5f), new Vector2(1f, 0.5f), new Vector2(0f, -40f), new Vector2(0f, 100f));

            panel.gameObject.SetActive(false);
            runProp.objectReferenceValue = panel.gameObject;
            log.AppendLine("  + Run Complete panel (hidden until the boss is cleared)");
        }

        so.ApplyModifiedProperties();
    }

    // ---------------------------------------------------------------- Shop slot prefab

    private static ShopOfferSlot GetOrCreateSlotPrefab(StringBuilder log)
    {
        var existing = AssetDatabase.LoadAssetAtPath<ShopOfferSlot>(SlotPrefabPath);
        if (existing != null)
        {
            log.AppendLine("  = Using existing " + SlotPrefabPath);
            return existing;
        }

        buildingPrefab = true; // temp object, destroyed below - keep it out of the undo stack
        try { return BuildSlotPrefab(log); }
        finally { buildingPrefab = false; }
    }

    private static ShopOfferSlot BuildSlotPrefab(StringBuilder log)
    {
        var root = new GameObject("ShopOfferSlot", typeof(RectTransform)) { layer = UILayer };
        var rt = (RectTransform)root.transform;
        rt.sizeDelta = new Vector2(940f, 260f);
        AddImage(root, CardColor);
        var le = root.AddComponent<LayoutElement>();
        le.preferredHeight = 260f;
        le.minHeight = 200f;

        var icon = Create("Icon", rt);
        SetRect(icon, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(30f, 0f), new Vector2(200f, 200f), new Vector2(0f, 0.5f));
        var iconImg = AddImage(icon.gameObject, Color.white);
        iconImg.preserveAspect = true;
        iconImg.raycastTarget = false;

        var title = CreateText("Title", rt, "Powerup", 48, TextAlignmentOptions.TopLeft, Color.white);
        title.fontStyle = FontStyles.Bold;
        SetRect(title, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(250f, -22f), new Vector2(-520f, 64f), new Vector2(0f, 1f));

        var desc = CreateText("Description", rt, "What it does.", 32, TextAlignmentOptions.TopLeft, new Color(0.85f, 0.85f, 0.9f));
        desc.textWrappingMode = TextWrappingModes.Normal;
        desc.overflowMode = TextOverflowModes.Ellipsis;
        // Fills the card between the icon (left) and price/buy column (right), under the title.
        desc.rectTransform.anchorMin = Vector2.zero;
        desc.rectTransform.anchorMax = Vector2.one;
        desc.rectTransform.offsetMin = new Vector2(250f, 22f);
        desc.rectTransform.offsetMax = new Vector2(-270f, -90f);

        var price = CreateText("Price", rt, "20", 52, TextAlignmentOptions.Center, CoinColor);
        price.fontStyle = FontStyles.Bold;
        SetRect(price, new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -22f), new Vector2(220f, 70f), new Vector2(1f, 1f));

        var buy = CreateButton("BuyButton", rt, "Buy", BuyColor);
        SetRect((RectTransform)buy.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-30f, 26f), new Vector2(220f, 110f), new Vector2(1f, 0f));

        var sold = Create("Sold", rt);
        Stretch(sold);
        AddImage(sold.gameObject, new Color(0f, 0f, 0f, 0.65f)); // also blocks clicks on the card
        var soldText = CreateText("Label", sold, "SOLD", 80, TextAlignmentOptions.Center, new Color(1f, 0.35f, 0.35f));
        soldText.fontStyle = FontStyles.Bold;
        Stretch(soldText.rectTransform);
        sold.gameObject.SetActive(false);

        var slot = root.AddComponent<ShopOfferSlot>();
        var so = new SerializedObject(slot);
        so.FindProperty("icon").objectReferenceValue = iconImg;
        so.FindProperty("titleText").objectReferenceValue = title;
        so.FindProperty("descriptionText").objectReferenceValue = desc;
        so.FindProperty("priceText").objectReferenceValue = price;
        so.FindProperty("buyButton").objectReferenceValue = buy;
        so.FindProperty("soldRoot").objectReferenceValue = sold.gameObject;
        so.ApplyModifiedPropertiesWithoutUndo();

        var prefab = PrefabUtility.SaveAsPrefabAsset(root, SlotPrefabPath);
        Object.DestroyImmediate(root);
        log.AppendLine("  + Created " + SlotPrefabPath);
        return prefab != null ? prefab.GetComponent<ShopOfferSlot>() : null;
    }

    // ---------------------------------------------------------------- Shop panel

    private static void WireShop(ShopScreenUI shopUI, ShopOfferSlot slotPrefab, StringBuilder log)
    {
        var so = new SerializedObject(shopUI);
        var panelGo = so.FindProperty("shopPanel").objectReferenceValue as GameObject;
        if (panelGo == null)
        {
            log.AppendLine("  ! ShopScreenUI.shopPanel is empty - assign the ShopScreen panel, then run again.");
            return;
        }
        var panel = (RectTransform)panelGo.transform;
        if (panelGo.GetComponent<Image>() == null) AddImage(panelGo, PanelDark);

        // Title
        if (panel.Find("Title") == null)
        {
            var t = CreateText("Title", panel, "SHOP", 110, TextAlignmentOptions.Center, Color.white);
            t.fontStyle = FontStyles.Bold;
            SetRect(t, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -140f), new Vector2(0f, 150f));
        }

        // Coins
        var coinProp = so.FindProperty("coinText");
        if (coinProp.objectReferenceValue == null)
        {
            var c = FindChild<TMP_Text>(panel, "CoinText");
            if (c == null)
            {
                c = CreateText("CoinText", panel, "0", 64, TextAlignmentOptions.Center, CoinColor);
                SetRect((RectTransform)c.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -270f), new Vector2(0f, 90f));
            }
            coinProp.objectReferenceValue = c;
            log.AppendLine("  + Shop coin counter");
        }

        // Offers list
        var offersProp = so.FindProperty("offersContainer");
        if (offersProp.objectReferenceValue == null)
        {
            var offers = FindOrCreate("Offers", panel, out _);
            offers.anchorMin = new Vector2(0.06f, 0.22f);
            offers.anchorMax = new Vector2(0.94f, 0.80f);
            offers.offsetMin = offers.offsetMax = Vector2.zero;
            var vlg = offers.GetComponent<VerticalLayoutGroup>();
            if (vlg == null) vlg = Undo.AddComponent<VerticalLayoutGroup>(offers.gameObject);
            vlg.spacing = 36f;
            vlg.childAlignment = TextAnchor.MiddleCenter;
            vlg.childControlWidth = true;
            vlg.childControlHeight = true;
            vlg.childForceExpandWidth = true;
            vlg.childForceExpandHeight = false;
            offersProp.objectReferenceValue = offers;
            log.AppendLine("  + Shop offers list (vertical layout)");
        }

        // Slot prefab
        var slotProp = so.FindProperty("slotPrefab");
        if (slotProp.objectReferenceValue == null && slotPrefab != null)
        {
            slotProp.objectReferenceValue = slotPrefab;
            log.AppendLine("  + Assigned ShopOfferSlot prefab");
        }

        // Reroll
        var rerollProp = so.FindProperty("rerollButton");
        var rerollTextProp = so.FindProperty("rerollCostText");
        if (rerollProp.objectReferenceValue == null)
        {
            var b = FindChild<Button>(panel, "RerollButton");
            if (b == null) b = CreateButton("RerollButton", panel, "Reroll (10)", RerollColor);
            SetRect((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-250f, 150f), new Vector2(440f, 150f));
            rerollProp.objectReferenceValue = b;
            if (rerollTextProp.objectReferenceValue == null)
                rerollTextProp.objectReferenceValue = b.GetComponentInChildren<TMP_Text>(true);
            log.AppendLine("  + Reroll button");
        }

        // Leave
        var leaveProp = so.FindProperty("leaveButton");
        if (leaveProp.objectReferenceValue == null)
        {
            var b = FindChild<Button>(panel, "LeaveButton");
            if (b == null) b = CreateButton("LeaveButton", panel, "Leave", LeaveColor);
            SetRect((RectTransform)b.transform, new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(250f, 150f), new Vector2(440f, 150f));
            leaveProp.objectReferenceValue = b;
            log.AppendLine("  + Leave button");
        }

        so.ApplyModifiedProperties();
    }

    // ---------------------------------------------------------------- Helpers

    /// <summary>Returns the named direct child, or creates it (registered for undo).</summary>
    private static RectTransform FindOrCreate(string name, Transform parent, out bool created)
    {
        var existing = parent.Find(name) as RectTransform;
        if (existing != null)
        {
            created = false;
            return existing;
        }
        created = true;
        return Create(name, parent);
    }

    /// <summary>Component T on the named direct child, or null. (Avoids ?. / ?? on Unity objects,
    /// which don't respect Unity's destroyed/missing-object null.)</summary>
    private static T FindChild<T>(Transform parent, string name) where T : Component
    {
        var child = parent.Find(name);
        if (child == null) return null;
        var c = child.GetComponent<T>();
        return c != null ? c : null;
    }

    private static RectTransform Create(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform)) { layer = UILayer };
        go.transform.SetParent(parent, false);
        if (!buildingPrefab) Undo.RegisterCreatedObjectUndo(go, "Create " + name);
        return (RectTransform)go.transform;
    }

    private static Image AddImage(GameObject go, Color color)
    {
        var img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        img.color = color;
        return img;
    }

    private static TextMeshProUGUI CreateText(string name, Transform parent, string text, float size,
        TextAlignmentOptions align, Color color)
    {
        var rt = Create(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static Button CreateButton(string name, Transform parent, string label, Color color)
    {
        var rt = Create(name, parent);
        var img = AddImage(rt.gameObject, color);
        var btn = rt.gameObject.AddComponent<Button>();
        btn.targetGraphic = img;
        var colors = btn.colors;
        colors.disabledColor = new Color(0.45f, 0.45f, 0.45f, 0.6f);
        btn.colors = colors;

        var text = CreateText("Label", rt, label, 48, TextAlignmentOptions.Center, Color.white);
        text.fontStyle = FontStyles.Bold;
        Stretch(text.rectTransform);
        return btn;
    }

    private static void SetRect(Component c, Vector2 aMin, Vector2 aMax, Vector2 pos, Vector2 size, Vector2? pivot = null)
    {
        var rt = (RectTransform)c.transform;
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.pivot = pivot ?? new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}
