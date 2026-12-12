#if UNITY_EDITOR
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Kiflo > Set Up Oddballs:
/// - Board: turns natural refill spawning on (keeps your chance if already set) and fills its
///   spawn pool with every Oddball in Assets/Prefabs/Madness (except boss-only ones).
/// - Adds MadnessGoalSeeder next to the StageManager with the same pool (early arrival + keep one).
/// - Adds MadnessMeterFX to the meter bar and imports its sprites.
/// - Re-runs Create Tutorials for the renamed texts. Existing weights are kept when re-run.
/// </summary>
public static class KifloOddballGoals
{
    private const string MadnessFolder = "Assets/Prefabs/Madness";
    private static readonly HashSet<string> BossOnly = new HashSet<string> { "BossBombKebab" };

    // [MenuItem("Kiflo/Set Up Oddballs")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var stageManager = Object.FindFirstObjectByType<StageManager>(FindObjectsInactive.Include);
        if (stageManager == null)
        {
            Debug.LogError("[Kiflo] No StageManager in the open scene - open SampleScene first.");
            return;
        }

        var seeder = stageManager.GetComponent<MadnessGoalSeeder>();
        if (seeder == null) seeder = Undo.AddComponent<MadnessGoalSeeder>(stageManager.gameObject);

        var so = new SerializedObject(seeder);
        so.FindProperty("stageManager").objectReferenceValue = stageManager;
        var board = Object.FindFirstObjectByType<Board>(FindObjectsInactive.Include);
        if (board != null) so.FindProperty("board").objectReferenceValue = board;
        var gm = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        if (gm != null) so.FindProperty("gameManager").objectReferenceValue = gm;

        var poolProp = so.FindProperty("pool");
        var added = FillPool(poolProp);
        so.ApplyModifiedProperties();
        var log = new System.Text.StringBuilder("[Kiflo] Oddballs set up:\n");
        log.AppendLine($"  Goal seeder on '{stageManager.name}': pool {poolProp.arraySize}" +
                       (added.Count > 0 ? $" (added {string.Join(", ", added)})" : ""));

        // --- Natural spawning on the Board
        if (board != null)
        {
            var bso = new SerializedObject(board);
            bso.FindProperty("spawnMadnessOnRefill").boolValue = true;
            var chance = bso.FindProperty("madnessSpawnChance");
            if (chance.floatValue <= 0f) chance.floatValue = 0.03f;
            var boardPool = bso.FindProperty("madnessSpawnOptions");
            var boardAdded = FillPool(boardPool);
            bso.ApplyModifiedProperties();
            log.AppendLine($"  Board: natural spawning ON at {chance.floatValue:P0} per new tile, pool {boardPool.arraySize}" +
                           (boardAdded.Count > 0 ? $" (added {string.Join(", ", boardAdded)})" : ""));
        }

        // --- Meter effects
        log.AppendLine("  " + SetUpMeterFx());

        EditorSceneManager.MarkSceneDirty(stageManager.gameObject.scene);
        Debug.Log(log + "Save the scene (Ctrl+S).");

        KifloTutorials.Create();
    }

    /// <summary>Adds every non-boss Oddball missing from a MadnessSpawnOption[] property, weight 1.</summary>
    private static List<string> FillPool(SerializedProperty poolProp)
    {
        var present = new HashSet<Object>();
        for (int i = 0; i < poolProp.arraySize; i++)
        {
            var def = poolProp.GetArrayElementAtIndex(i).FindPropertyRelative("definition").objectReferenceValue;
            if (def != null) present.Add(def);
        }

        var added = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:MadnessSymbolDefinition", new[] { MadnessFolder }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var def = AssetDatabase.LoadAssetAtPath<MadnessSymbolDefinition>(path);
            if (def == null || BossOnly.Contains(def.name) || present.Contains(def)) continue;

            int idx = poolProp.arraySize;
            poolProp.InsertArrayElementAtIndex(idx);
            var el = poolProp.GetArrayElementAtIndex(idx);
            el.FindPropertyRelative("definition").objectReferenceValue = def;
            el.FindPropertyRelative("weight").floatValue = 1f;
            added.Add(def.name);
        }
        return added;
    }

    private const string UiFxFolder = "Assets/Art/FX/UI";

    private static string SetUpMeterFx()
    {
        var hud = Object.FindFirstObjectByType<HudExtrasUI>(FindObjectsInactive.Include);
        RectTransform fill = null;
        if (hud != null)
            fill = new SerializedObject(hud).FindProperty("madnessFill").objectReferenceValue as RectTransform;
        if (fill == null)
        {
            var existing = Object.FindFirstObjectByType<MadnessMeterFX>(FindObjectsInactive.Include);
            if (existing != null) fill = existing.transform.Find("Fill") as RectTransform;
        }
        if (fill == null || fill.parent == null)
            return "! Meter bar not found - run Kiflo > Arrange UI first, then this again.";

        var barGo = fill.parent.gameObject;
        var fx = barGo.GetComponent<MadnessMeterFX>();
        if (fx == null) fx = Undo.AddComponent<MadnessMeterFX>(barGo);

        var so = new SerializedObject(fx);
        so.FindProperty("fill").objectReferenceValue = fill;
        so.FindProperty("glowSprite").objectReferenceValue = ImportSprite("fx_ui_glow.png");
        so.FindProperty("starSprite").objectReferenceValue = ImportSprite("fx_ui_star.png");
        so.FindProperty("ringSprite").objectReferenceValue = ImportSprite("fx_ui_ring.png");
        so.FindProperty("shineSprite").objectReferenceValue = ImportSprite("fx_ui_shine.png");

        var font = TMPro.TMP_Settings.defaultFontAsset;
        if (font != null) so.FindProperty("titleFont").objectReferenceValue = font;
        Material title = null;
        foreach (var guid in AssetDatabase.FindAssets("t:Material", new[] { "Assets/Fonts/Materials" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.EndsWith(" - Title.mat")) { title = AssetDatabase.LoadAssetAtPath<Material>(path); break; }
        }
        if (title != null) so.FindProperty("titleMaterial").objectReferenceValue = title;
        so.ApplyModifiedProperties();

        return $"Meter FX on '{barGo.name}'" + (title != null ? $" (title style: {title.name})" : " (no Title font material found - run Make It Pop for the full look)");
    }

    private static Sprite ImportSprite(string file)
    {
        string path = $"{UiFxFolder}/{file}";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) { Debug.LogWarning($"[Kiflo] Missing {path}"); return null; }
        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
