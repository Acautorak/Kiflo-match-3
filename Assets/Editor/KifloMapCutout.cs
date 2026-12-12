#if UNITY_EDITOR
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Map Cutout Style: a calm 2D paper-cutout map.
/// - Backdrop: a static night sky with a cutout moon and two layers of skyline cutouts at the
///   bottom - no animation, nothing competing with the nodes.
/// - Nodes: little cutout buildings made of stacked shapes - a casino with a star marquee
///   (stage), a storefront with a striped awning (shop), a red crowned tower (boss).
/// - Paths: dotted board-game trails - gold toward your choices, cream behind you.
/// Also removes everything the old neon map added (city backdrop, neon frame, title plaque).
/// Safe to re-run; the slot theme re-applies it after Arrange UI / Make It Pop.
/// </summary>
public static class KifloMapCutout
{
    private const string Folder = "Assets/Art/UI/Map";
    private const string BackdropName = "map_cutout_backdrop";

    // [MenuItem("Kiflo/Map Cutout Style")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Menu()
    {
        Debug.Log(Apply());
        AssetDatabase.SaveAssets();
    }

    public static bool IsApplied(Transform mapPanel) =>
        mapPanel != null && mapPanel.TryGetComponent(out Image img) && img.sprite != null && img.sprite.name == BackdropName;

    public static string Apply()
    {
        var backdrop = KifloShopNeon.ImportSprite($"{Folder}/{BackdropName}.png", Vector4.zero);
        var stage = KifloShopNeon.ImportSprite($"{Folder}/node_stage.png", Vector4.zero);
        var shop = KifloShopNeon.ImportSprite($"{Folder}/node_shop.png", Vector4.zero);
        var boss = KifloShopNeon.ImportSprite($"{Folder}/node_boss.png", Vector4.zero);
        var dot = ImportTileSprite($"{Folder}/path_dot.png");
        if (backdrop == null || stage == null || shop == null || boss == null || dot == null)
            return $"[Kiflo] Map cutout: sprites missing in {Folder}.";

        var ui = Object.FindFirstObjectByType<MapScreenUI>(FindObjectsInactive.Include);
        if (ui == null) return "[Kiflo] Map cutout: no MapScreenUI in the open scene.";
        var so = new SerializedObject(ui);
        var panelGo = so.FindProperty("mapPanel").objectReferenceValue as GameObject;
        if (panelGo == null) return "[Kiflo] Map cutout: MapScreenUI has no Map Panel assigned.";
        var panel = panelGo.transform;

        // --- Clear out the neon city map
        var neon = panel.GetComponent<MapNeonBackdrop>();
        if (neon != null) Undo.DestroyObjectImmediate(neon);
        foreach (var n in new[] { "NeonFrame", "TitlePlaque", "ThemeFrame" })
        {
            var t = panel.Find(n);
            if (t != null) Undo.DestroyObjectImmediate(t.gameObject);
        }

        // --- Calm cutout backdrop
        if (panel.TryGetComponent(out Image bg))
        {
            Undo.RecordObject(bg, "Map cutout");
            bg.sprite = backdrop;
            bg.type = Image.Type.Simple;
            bg.preserveAspect = false;
            bg.material = null;
            bg.color = Color.white;
        }

        // --- Buildings + dotted trails
        so.FindProperty("stageSprite").objectReferenceValue = stage;
        so.FindProperty("shopSprite").objectReferenceValue = shop;
        so.FindProperty("bossSprite").objectReferenceValue = boss;
        so.FindProperty("stageColor").colorValue = Color.white;
        so.FindProperty("shopColor").colorValue = Color.white;
        so.FindProperty("bossColor").colorValue = Color.white;
        so.FindProperty("pathWidth").floatValue = 40f;
        so.FindProperty("pathLocked").colorValue = new Color(1f, 1f, 1f, 0.18f);
        so.FindProperty("pathReachable").colorValue = new Color(1f, 0.82f, 0.35f, 1f);
        so.FindProperty("pathTraveled").colorValue = new Color(0.98f, 0.94f, 0.88f, 0.5f);
        var pm = so.FindProperty("pathMaterial"); if (pm != null) pm.objectReferenceValue = null;
        var ps = so.FindProperty("pathSprite"); if (ps != null) ps.objectReferenceValue = dot;
        var pss = so.FindProperty("pathSpriteScale"); if (pss != null) pss.floatValue = 0.8f;
        so.ApplyModifiedProperties();

        // --- Title back to the gold title look; coins back to plain gold
        var title = panel.Find("MapTitle")?.GetComponent<TMP_Text>();
        var titleMat = FontMaterial(" - Title.mat");
        if (title != null)
        {
            Undo.RecordObject(title, "Map cutout");
            if (titleMat != null) title.fontSharedMaterial = titleMat;
            title.color = Color.white;
            title.enableVertexGradient = true;
            title.colorGradient = new VertexGradient(new Color(1f, 0.96f, 0.62f), new Color(1f, 0.96f, 0.62f),
                new Color(1f, 0.64f, 0.14f), new Color(1f, 0.64f, 0.14f));
        }
        var coins = so.FindProperty("coinText").objectReferenceValue as TMP_Text;
        var boldMat = FontMaterial(" - Bold.mat");
        if (coins != null)
        {
            Undo.RecordObject(coins, "Map cutout");
            if (boldMat != null) coins.fontSharedMaterial = boldMat;
            coins.enableVertexGradient = false;
            coins.color = new Color(1f, 0.84f, 0.35f);
        }

        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        return "[Kiflo] Map cutout style: calm night backdrop, cutout buildings (casino / shop / crowned tower), " +
               "dotted gold trails. Neon city removed. Save the scene (Ctrl+S).";
    }

    private static Material FontMaterial(string suffix)
    {
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fonts/Materials" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(suffix)) return AssetDatabase.LoadAssetAtPath<Material>(path);
        }
        return null;
    }

    /// <summary>A sprite that tiles cleanly along a path: full-rect mesh, repeat wrap.</summary>
    private static Sprite ImportTileSprite(string path)
    {
        var sprite = KifloShopNeon.ImportSprite(path, Vector4.zero);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer != null && importer.wrapMode != TextureWrapMode.Repeat)
        {
            importer.wrapMode = TextureWrapMode.Repeat;
            importer.SaveAndReimport();
            sprite = AssetDatabase.LoadAssetAtPath<Sprite>(path);
        }
        return sprite;
    }
}
#endif
