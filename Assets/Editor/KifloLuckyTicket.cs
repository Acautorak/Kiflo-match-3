#if UNITY_EDITOR
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Lucky Ticket Makeover: turns the Lucky Ticket screen into a proper casino scratch card.
/// - A big gold ticket (gold card, green neon edge, "LUCKY TICKET" neon header, chasing bulbs at
///   runtime) sits under the SCRATCH &amp; WIN! title.
/// - The scratch windows move onto the ticket, centred and much bigger (280 x 370), each with a dark
///   back, a gold frame drawn over the foil, the reward icon on top and the reward text in its own
///   band underneath (auto-sized and wrapped, so "+1% Special Chance" no longer runs into the next
///   window). The foil is gold with glitter and says "SCRATCH!" until touched.
/// - Under the windows: a status line, progress pips and an auto-reveal timer bar; when the ticket
///   is decided they swap for a results title + everything won.
/// - The bottom button starts hidden, pops in as CASH OUT half way, and becomes COLLECT! at the end.
/// Flow/juice comes from LuckyTicketFX (+ ScratchSurface / LuckyScratchTicketManager). Safe to re-run;
/// the slot theme re-applies it after Arrange UI / Make It Pop.
/// </summary>
public static class KifloLuckyTicket
{
    private const string PanelPrefab = "Assets/Prefabs/SkretchPanel.prefab";
    private const string ShopFolder = "Assets/Art/UI/Shop";
    private const string ThemeFolder = "Assets/Art/UI/Theme";

    private static readonly Color Green = new Color(0.25f, 1f, 0.45f);
    private static readonly Color Gold = new Color(1f, 0.82f, 0.25f);
    private static readonly Color Cream = new Color(1f, 0.9f, 0.95f);
    private static readonly Color Plum = new Color(0.2f, 0.05f, 0.14f, 1f);

    // Ticket layout (ticket-local, centre origin). Ticket is 960 x 880 on the 1080 x 1920 canvas.
    private static readonly Vector2 TicketSize = new Vector2(960f, 880f);
    private const float TicketAnchorY = 0.47f;
    private static readonly Vector2 WindowSize = new Vector2(280f, 370f);
    private const float WindowGap = 20f;
    private const float WindowsY = 100f;

    [MenuItem("Kiflo/Lucky Ticket Makeover")]
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    public static bool IsApplied(Transform canvasRoot) =>
        canvasRoot != null && canvasRoot.Find("LuckyTicketPanel/Ticket") != null;

    public static string Apply()
    {
        var card = KifloShopNeon.ImportSprite($"{ShopFolder}/ui_card_gold.png", new Vector4(56, 56, 56, 56));
        var edge = KifloShopNeon.ImportSprite($"{ShopFolder}/neon_edge.png", new Vector4(64, 64, 64, 64));
        var bulb = KifloShopNeon.ImportSprite($"{ShopFolder}/bulb.png", Vector4.zero);
        var plainCard = KifloShopNeon.ImportSprite($"{ThemeFolder}/ui_card.png", new Vector4(56, 56, 56, 56));
        var star = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Art/FX/UI/fx_ui_star.png");
        if (card == null || edge == null || bulb == null)
            return "[Kiflo] Lucky ticket: gold card / neon edge / bulb sprites missing in Assets/Art/UI/Shop.";

        var manager = Object.FindFirstObjectByType<LuckyScratchTicketManager>(FindObjectsInactive.Include);
        if (manager == null) return "[Kiflo] Lucky ticket: no LuckyScratchTicketManager in the open scene.";
        var root = FindUiRoot();
        var panel = root != null ? root.Find("LuckyTicketPanel") as RectTransform : null;
        if (panel == null) return "[Kiflo] Lucky ticket: Canvas/LuckyTicketPanel not found.";

        var shiny = KifloShopNeon.GetMaterial($"{ShopFolder}/Shop Shiny.mat", "Kiflo/UI/Shiny");
        var neon = KifloFeatureNeon.ThemeTextMaterial("lucky_scratch_ticket");
        var title = panel.Find("Ticket Text")?.GetComponent<TMP_Text>();
        TMP_FontAsset font = title != null ? title.font : TMP_Settings.defaultFontAsset;
        var log = new StringBuilder("[Kiflo] Lucky ticket makeover:\n");

        // 1. Window prefab: frame, back, icon/text bands, gold foil + hint.
        log.AppendLine("  " + SkinWindowPrefab(card, plainCard, font));

        // 2. Ticket card.
        var ticket = EnsureRect(panel, "Ticket");
        ticket.SetSiblingIndex(title != null ? title.transform.GetSiblingIndex() + 1 : 0);
        ticket.anchorMin = ticket.anchorMax = new Vector2(0.5f, TicketAnchorY);
        ticket.pivot = new Vector2(0.5f, 0.5f);
        ticket.anchoredPosition = Vector2.zero;
        ticket.sizeDelta = TicketSize;
        ticket.localScale = Vector3.one;
        var ticketImg = EnsureImage(ticket.gameObject);
        ticketImg.sprite = card;
        ticketImg.type = Image.Type.Sliced;
        ticketImg.color = Color.white;
        ticketImg.material = shiny;
        ticketImg.raycastTarget = false;

        var edgeRt = KifloShopNeon.EnsureNeonEdge(ticket, "NeonEdge", edge, new Vector2(-18f, -18f), false);
        var pulse = edgeRt.GetComponent<NeonPulse>();
        if (pulse != null)
        {
            var pso = new SerializedObject(pulse);
            pso.FindProperty("colorA").colorValue = Green;
            pso.FindProperty("colorB").colorValue = Gold;
            pso.ApplyModifiedPropertiesWithoutUndo();
        }

        var felt = EnsureRect(ticket, "Felt");
        felt.SetSiblingIndex(1);
        Stretch(felt, new Vector2(30f, 30f), new Vector2(-30f, -30f));
        var feltImg = EnsureImage(felt.gameObject);
        feltImg.sprite = plainCard != null ? plainCard : card;
        feltImg.type = Image.Type.Sliced;
        feltImg.color = new Color(0.16f, 0.03f, 0.1f, 0.96f);
        feltImg.material = null;
        feltImg.raycastTarget = false;

        var header = EnsureText(ticket, "Header", font, neon);
        Place(header.rectTransform, new Vector2(0f, 370f), new Vector2(820f, 96f));
        header.text = "LUCKY TICKET";
        header.fontSize = 66f;
        header.enableAutoSizing = false;
        header.color = Color.white;

        // 3. Windows onto the ticket, centred.
        var windows = EnsureRect(ticket, "Windows");
        Place(windows, new Vector2(0f, WindowsY), new Vector2(TicketSize.x - 60f, WindowSize.y));
        var mso = new SerializedObject(manager);
        var arr = mso.FindProperty("panels");
        var list = new List<LuckyScratchPanel>();
        for (int i = 0; i < arr.arraySize; i++)
            if (arr.GetArrayElementAtIndex(i).objectReferenceValue is LuckyScratchPanel p && p != null) list.Add(p);
        for (int i = 0; i < list.Count; i++)
        {
            var w = (RectTransform)list[i].transform;
            if (w.parent != windows) Undo.SetTransformParent(w, windows, "Lucky ticket");
            Undo.RecordObject(w, "Lucky ticket");
            w.anchorMin = w.anchorMax = w.pivot = new Vector2(0.5f, 0.5f);
            w.sizeDelta = WindowSize;
            w.anchoredPosition = new Vector2((i - (list.Count - 1) * 0.5f) * (WindowSize.x + WindowGap), 0f);
            w.localScale = Vector3.one;
            w.localRotation = Quaternion.identity;
        }
        log.AppendLine($"  {list.Count} window(s) centred on the ticket at {WindowSize.x:0} x {WindowSize.y:0}");

        // 4. Status / pips / timer, and the results that replace them.
        var status = EnsureText(ticket, "Status", font, font != null ? font.material : null);
        Place(status.rectTransform, new Vector2(0f, -140f), new Vector2(860f, 64f));
        status.text = "Scratch all 3 windows!";
        status.enableAutoSizing = true;
        status.fontSizeMin = 28f;
        status.fontSizeMax = 44f;
        status.color = Cream;

        var pips = EnsureRect(ticket, "Pips");
        Place(pips, new Vector2(0f, -205f), new Vector2(400f, 40f));

        var timer = EnsureRect(ticket, "Timer");
        Place(timer, new Vector2(0f, -262f), new Vector2(640f, 16f));
        var timerBg = EnsureImage(timer.gameObject);
        timerBg.sprite = null;
        timerBg.color = new Color(0.08f, 0.02f, 0.05f, 0.9f);
        timerBg.raycastTarget = false;
        var fill = EnsureRect(timer, "Fill");
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = Vector2.one;
        fill.pivot = new Vector2(0f, 0.5f);
        fill.offsetMin = fill.offsetMax = Vector2.zero;
        var fillImg = EnsureImage(fill.gameObject);
        fillImg.sprite = null;
        fillImg.color = Green;
        fillImg.raycastTarget = false;

        var resTitle = EnsureText(ticket, "ResultsTitle", font, neon);
        Place(resTitle.rectTransform, new Vector2(0f, -160f), new Vector2(860f, 100f));
        resTitle.text = "TICKET COMPLETE!";
        resTitle.enableAutoSizing = true;
        resTitle.fontSizeMin = 44f;
        resTitle.fontSizeMax = 76f;
        resTitle.color = Color.white;
        resTitle.gameObject.SetActive(false);

        var resText = EnsureText(ticket, "ResultsText", font, font != null ? font.material : null);
        Place(resText.rectTransform, new Vector2(0f, -285f), new Vector2(860f, 130f));
        resText.text = "+10000   •   +2 HP";
        resText.enableAutoSizing = true;
        resText.fontSizeMin = 28f;
        resText.fontSizeMax = 52f;
        resText.textWrappingMode = TextWrappingModes.Normal;
        resText.color = Color.white;
        resText.gameObject.SetActive(false);

        // 5. Bottom button: hidden until CASH OUT unlocks.
        var button = panel.Find("ContinueButton")?.GetComponent<Button>();
        if (button != null)
        {
            var label = button.GetComponentInChildren<TMP_Text>(true);
            if (label != null) { Undo.RecordObject(label, "Lucky ticket"); label.text = "CASH OUT"; }
            Undo.RecordObject(button.gameObject, "Lucky ticket");
            button.gameObject.SetActive(false);
        }

        // 6. Runtime flow / juice.
        var fx = panel.GetComponent<LuckyTicketFX>();
        if (fx == null) fx = Undo.AddComponent<LuckyTicketFX>(panel.gameObject);
        var so = new SerializedObject(fx);
        so.FindProperty("manager").objectReferenceValue = manager;
        so.FindProperty("ticket").objectReferenceValue = ticket;
        so.FindProperty("statusText").objectReferenceValue = status;
        so.FindProperty("pipsRoot").objectReferenceValue = pips;
        so.FindProperty("timerRoot").objectReferenceValue = timer.gameObject;
        so.FindProperty("timerFill").objectReferenceValue = fill;
        so.FindProperty("resultsTitle").objectReferenceValue = resTitle;
        so.FindProperty("resultsText").objectReferenceValue = resText;
        so.FindProperty("actionButton").objectReferenceValue = button;
        so.FindProperty("bulbSprite").objectReferenceValue = bulb;
        so.FindProperty("starSprite").objectReferenceValue = star;
        so.FindProperty("labelMaterial").objectReferenceValue = neon;
        so.ApplyModifiedProperties();

        foreach (var t in new TMP_Text[] { header, status, resTitle, resText }) EditorUtility.SetDirty(t);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        log.AppendLine("  Ticket: gold card, green neon edge, LUCKY TICKET header, status + pips + timer, results, CASH OUT / COLLECT button");
        return log.Append("  Save the scene (Ctrl+S).").ToString();
    }

    // ------------------------------------------------------------------ window prefab

    private static string SkinWindowPrefab(Sprite goldCard, Sprite plainCard, TMP_FontAsset font)
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(PanelPrefab) == null) return "Window prefab not found - skipped.";
        var contents = PrefabUtility.LoadPrefabContents(PanelPrefab);
        try
        {
            var rt = (RectTransform)contents.transform;
            rt.sizeDelta = WindowSize;

            // Dark back behind the reward.
            var back = EnsureRect(rt, "Back");
            back.SetSiblingIndex(0);
            Stretch(back, new Vector2(6f, 6f), new Vector2(-6f, -6f));
            var backImg = EnsureImage(back.gameObject);
            backImg.sprite = plainCard != null ? plainCard : goldCard;
            backImg.type = Image.Type.Sliced;
            backImg.pixelsPerUnitMultiplier = 1.6f;
            backImg.color = Plum;
            backImg.raycastTarget = false;

            // Reward icon: top band.
            var icon = rt.Find("Image") as RectTransform;
            if (icon != null)
            {
                Band(icon, 0.14f, 0.86f, 0.36f, 0.93f);
                var img = icon.GetComponent<Image>();
                if (img != null) { img.preserveAspect = true; img.raycastTarget = false; }
            }

            // Reward text: its own band underneath, auto-sized and wrapped so it never spills over.
            var textT = rt.Find("Reward Text") as RectTransform;
            if (textT != null)
            {
                Band(textT, 0.06f, 0.94f, 0.05f, 0.35f);
                var t = textT.GetComponent<TMP_Text>();
                if (t != null)
                {
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 22f;
                    t.fontSizeMax = 46f;
                    t.textWrappingMode = TextWrappingModes.Normal;
                    t.overflowMode = TextOverflowModes.Ellipsis;
                    t.alignment = TextAlignmentOptions.Center;
                    t.fontStyle = FontStyles.Bold;
                    t.enableVertexGradient = false;
                    t.color = Gold;
                    t.raycastTarget = false;
                }
            }

            // Foil: inset inside the frame, gold with glitter, "SCRATCH!" hint on it.
            var foilT = rt.Find("SkretchTexture") as RectTransform;
            if (foilT != null)
            {
                Stretch(foilT, new Vector2(14f, 14f), new Vector2(-14f, -14f));
                var hint = EnsureText(foilT, "Hint", font, font != null ? font.material : null);
                hint.rectTransform.anchorMin = hint.rectTransform.anchorMax = new Vector2(0.5f, 0.5f);
                hint.rectTransform.sizeDelta = new Vector2(230f, 80f);
                hint.rectTransform.anchoredPosition = Vector2.zero;
                hint.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 10f);
                hint.text = "SCRATCH!";
                hint.enableAutoSizing = true;
                hint.fontSizeMin = 24f;
                hint.fontSizeMax = 44f;
                hint.color = new Color(0.42f, 0.22f, 0.04f, 1f);
            }

            // Gold frame drawn over the foil (ScratchSurface keeps it on top).
            var frame = EnsureRect(rt, "Frame");
            frame.SetAsLastSibling();
            Stretch(frame, Vector2.zero, Vector2.zero);
            var frameImg = EnsureImage(frame.gameObject);
            frameImg.sprite = goldCard;
            frameImg.type = Image.Type.Sliced;
            frameImg.fillCenter = false;
            frameImg.pixelsPerUnitMultiplier = 1.4f;
            frameImg.color = Color.white;
            frameImg.raycastTarget = false;

            var surface = contents.GetComponent<ScratchSurface>();
            if (surface != null)
            {
                var so = new SerializedObject(surface);
                so.FindProperty("foilColor").colorValue = new Color(1f, 0.88f, 0.5f, 1f);
                so.FindProperty("foilColorB").colorValue = new Color(0.8f, 0.55f, 0.16f, 1f);
                so.FindProperty("glitter").floatValue = 0.07f;
                so.FindProperty("brushRadius").intValue = 14;
                var keep = so.FindProperty("keepAbove");
                keep.arraySize = 1;
                keep.GetArrayElementAtIndex(0).objectReferenceValue = frame;
                so.ApplyModifiedPropertiesWithoutUndo();
            }

            PrefabUtility.SaveAsPrefabAsset(contents, PanelPrefab);
            return "Windows: gold frame over gold glitter foil with a SCRATCH! hint, dark back, icon band + wrapped reward-text band";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
    }

    // ------------------------------------------------------------------ helpers

    private static RectTransform EnsureRect(Transform parent, string name)
    {
        var t = parent.Find(name) as RectTransform;
        if (t != null) return t;
        var go = new GameObject(name, typeof(RectTransform)) { layer = 5 };
        if (parent.gameObject.scene.IsValid() && parent.gameObject.scene == EditorSceneManager.GetActiveScene())
            Undo.RegisterCreatedObjectUndo(go, "Lucky ticket");
        t = (RectTransform)go.transform;
        t.SetParent(parent, false);
        return t;
    }

    private static Image EnsureImage(GameObject go)
    {
        var img = go.GetComponent<Image>();
        if (img == null) img = go.AddComponent<Image>();
        else if (go.scene.IsValid()) Undo.RecordObject(img, "Lucky ticket");
        return img;
    }

    private static TextMeshProUGUI EnsureText(Transform parent, string name, TMP_FontAsset font, Material material)
    {
        var rt = EnsureRect(parent, name);
        var t = rt.GetComponent<TextMeshProUGUI>();
        if (t == null) t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        else if (rt.gameObject.scene.IsValid()) Undo.RecordObject(t, "Lucky ticket");
        if (font != null) t.font = font;
        if (material != null) t.fontSharedMaterial = material;
        t.alignment = TextAlignmentOptions.Center;
        t.fontStyle = FontStyles.Bold;
        t.enableVertexGradient = false;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.NoWrap;
        return t;
    }

    private static void Place(RectTransform rt, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        rt.localScale = Vector3.one;
    }

    private static void Stretch(RectTransform rt, Vector2 offsetMin, Vector2 offsetMax)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = offsetMin;
        rt.offsetMax = offsetMax;
        rt.localScale = Vector3.one;
    }

    private static void Band(RectTransform rt, float xMin, float xMax, float yMin, float yMax)
    {
        rt.anchorMin = new Vector2(xMin, yMin);
        rt.anchorMax = new Vector2(xMax, yMax);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        rt.localScale = Vector3.one;
    }

    private static Transform FindUiRoot()
    {
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("HUD_Top") != null) return c.transform;
        return null;
    }
}
#endif
