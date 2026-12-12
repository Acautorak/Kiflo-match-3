using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.TextCore.LowLevel;

/// <summary>
/// Menu: Kiflo > Set Up Game Font
///
/// 1. Creates a TextMeshPro font asset from Assets/Fonts/MPLUSRounded1c-Bold.ttf (Dynamic atlas, so
///    only characters actually used get baked - the font also holds thousands of Japanese glyphs).
/// 2. Makes it TextMeshPro's default font (Project Settings > TextMesh Pro > Settings).
/// 3. Switches every text that uses the old default font (LiberationSans SDF) to it - in the open
///    scene and in every prefab under Assets (TextMesh Pro's own folder is skipped). Texts that
///    use some other font on purpose are left alone.
/// 4. Puts the heart on the HUD's HP bar (HudExtrasUI) - the objectives' star/check are built in.
///
/// Safe to run again. Scene changes can be undone with Ctrl+Z; prefab changes are saved directly
/// (revert those with git if needed). Save the scene afterwards.
/// </summary>
public static class KifloFontSetup
{
    private const string FontPath = "Assets/Fonts/MPLUSRounded1c-Bold.ttf";
    private const string AssetPath = "Assets/Fonts/MPLUSRounded1c-Bold SDF.asset";
    private const string OldFontName = "LiberationSans";

    // [MenuItem("Kiflo/Set Up Game Font")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var log = new StringBuilder("[KifloFontSetup] Done:\n");

        var fontAsset = GetOrCreateFontAsset(log);
        if (fontAsset == null) return;

        SetDefaultFont(fontAsset, log);

        Undo.SetCurrentGroupName("Set Up Game Font");
        int group = Undo.GetCurrentGroup();
        int sceneCount = 0;
        foreach (var t in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (Swap(t, fontAsset, true)) sceneCount++;

        foreach (var hud in Object.FindObjectsByType<HudExtrasUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(hud);
            var p = so.FindProperty("hpFormat");
            if (p != null) { p.stringValue = "♥  {0} / {1}"; so.ApplyModifiedProperties(); }
        }
        Undo.CollapseUndoOperations(group);
        if (sceneCount > 0) EditorSceneManager.MarkAllScenesDirty();
        log.AppendLine($"  Scene: {sceneCount} text(s) switched");

        int prefabTexts = 0, prefabs = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            if (path.StartsWith("Assets/TextMesh Pro") || path.StartsWith("Assets/Plugins")) continue;

            var root = PrefabUtility.LoadPrefabContents(path);
            int changed = 0;
            foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                if (Swap(t, fontAsset, false)) changed++;
            if (changed > 0)
            {
                PrefabUtility.SaveAsPrefabAsset(root, path);
                prefabTexts += changed;
                prefabs++;
            }
            PrefabUtility.UnloadPrefabContents(root);
        }
        log.AppendLine($"  Prefabs: {prefabTexts} text(s) in {prefabs} prefab(s) switched");

        AssetDatabase.SaveAssets();
        Debug.Log(log.ToString());
    }

    private static TMP_FontAsset GetOrCreateFontAsset(StringBuilder log)
    {
        var existing = AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
        if (existing != null)
        {
            log.AppendLine("  Using existing " + AssetPath);
            return existing;
        }

        var font = AssetDatabase.LoadAssetAtPath<Font>(FontPath);
        if (font == null)
        {
            Debug.LogError($"[KifloFontSetup] Couldn't find {FontPath}.");
            return null;
        }

        // Same steps as TextMeshPro's own Create > Font Asset menu.
        var fa = TMP_FontAsset.CreateFontAsset(font, 90, 9, GlyphRenderMode.SDFAA, 1024, 1024,
            AtlasPopulationMode.Dynamic, true);
        if (fa == null)
        {
            Debug.LogError("[KifloFontSetup] TextMeshPro couldn't create a font asset from " + FontPath);
            return null;
        }

        string baseName = System.IO.Path.GetFileNameWithoutExtension(AssetPath);
        fa.name = baseName;
        AssetDatabase.CreateAsset(fa, AssetPath);
        fa.atlasTextures[0].name = baseName + " Atlas";
        AssetDatabase.AddObjectToAsset(fa.atlasTextures[0], fa);
        fa.material.name = baseName + " Material";
        AssetDatabase.AddObjectToAsset(fa.material, fa);
        EditorUtility.SetDirty(fa);
        AssetDatabase.SaveAssets();
        AssetDatabase.ImportAsset(AssetPath);

        log.AppendLine("  Created " + AssetPath + " (dynamic atlas)");
        return AssetDatabase.LoadAssetAtPath<TMP_FontAsset>(AssetPath);
    }

    private static void SetDefaultFont(TMP_FontAsset fa, StringBuilder log)
    {
        var settings = TMP_Settings.instance;
        if (settings == null)
        {
            log.AppendLine("  ! No TMP Settings asset found - default font not changed");
            return;
        }
        var so = new SerializedObject(settings);
        var p = so.FindProperty("m_defaultFontAsset");
        if (p == null) { log.AppendLine("  ! TMP Settings has no default font field - not changed"); return; }
        p.objectReferenceValue = fa;
        so.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        log.AppendLine("  Set as TextMeshPro's default font");
    }

    /// <summary>Switches a text to the new font if it's on the old default (or no) font.</summary>
    private static bool Swap(TMP_Text t, TMP_FontAsset fa, bool undo)
    {
        if (t.font == fa) return false;
        if (t.font != null && !t.font.name.Contains(OldFontName)) return false;
        if (undo) Undo.RecordObject(t, "Set font");
        t.font = fa;
        t.fontSharedMaterial = fa.material;
        EditorUtility.SetDirty(t);
        return true;
    }
}
