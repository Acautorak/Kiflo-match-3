#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Kiflo > Set Up Board Backdrop: imports the plum panel + frame sprites, adds a BoardBackdrop
/// under the Board, and turns off the light grey square behind every tile (the 'background'
/// child of the Symbol prefab - switched off, not deleted; tick it back on to undo).
/// Kiflo > Restore Tile Backgrounds turns those squares back on.
/// </summary>
public static class KifloBoardBackdrop
{
    private const string Folder = "Assets/Art/Board";
    private const string SymbolPrefab = "Assets/Prefabs/Symbol.prefab";

    // [MenuItem("Kiflo/Set Up Board Backdrop")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var panel = ImportSprite("board_panel.png", Vector4.zero);
        var frame = ImportSprite("board_frame.png", new Vector4(72, 72, 72, 72));
        if (panel == null || frame == null)
        {
            Debug.LogError($"[Kiflo] Board sprites missing in {Folder}.");
            return;
        }

        var board = Object.FindFirstObjectByType<Board>(FindObjectsInactive.Include);
        if (board == null)
        {
            Debug.LogError("[Kiflo] No Board in the open scene - open SampleScene first.");
            return;
        }

        int layerId = SetTileBackgrounds(false, out string tileNote);

        var backdrop = board.GetComponentInChildren<BoardBackdrop>(true);
        if (backdrop == null)
        {
            var go = new GameObject("BoardBackdrop");
            Undo.RegisterCreatedObjectUndo(go, "Board Backdrop");
            go.transform.SetParent(board.transform, false);
            backdrop = Undo.AddComponent<BoardBackdrop>(go);
        }

        var so = new SerializedObject(backdrop);
        so.FindProperty("board").objectReferenceValue = board;
        so.FindProperty("panelSprite").objectReferenceValue = panel;
        so.FindProperty("frameSprite").objectReferenceValue = frame;
        so.FindProperty("sortingLayerId").intValue = layerId;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
        Debug.Log($"[Kiflo] Board backdrop added under '{board.name}'. {tileNote} Save the scene (Ctrl+S).");
    }

    // [MenuItem("Kiflo/Restore Tile Backgrounds")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void RestoreTileBackgrounds()
    {
        SetTileBackgrounds(true, out string note);
        Debug.Log("[Kiflo] " + note);
    }

    /// <summary>Switches the Symbol prefab's 'background' square on/off. Returns the tiles' sorting layer.</summary>
    private static int SetTileBackgrounds(bool on, out string note)
    {
        int layerId = 0;
        note = "";
        var contents = PrefabUtility.LoadPrefabContents(SymbolPrefab);
        try
        {
            var fg = contents.transform.Find("Foreground");
            var fgSr = fg != null ? fg.GetComponent<SpriteRenderer>() : null;
            if (fgSr != null) layerId = fgSr.sortingLayerID;

            var bg = contents.transform.Find("background");
            var bgSr = bg != null ? bg.GetComponent<SpriteRenderer>() : null;
            if (bgSr != null)
            {
                bgSr.enabled = on;
                PrefabUtility.SaveAsPrefabAsset(contents, SymbolPrefab);
                note = on ? "Tile background squares switched back on." : "Tile background squares switched off (Kiflo > Restore Tile Backgrounds brings them back).";
            }
            else note = "No 'background' child on the Symbol prefab - nothing to switch.";
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contents);
        }
        return layerId;
    }

    private static Sprite ImportSprite(string file, Vector4 border)
    {
        string path = $"{Folder}/{file}";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.spritePixelsPerUnit = 100f;
        importer.mipmapEnabled = false;
        importer.alphaIsTransparency = true;
        importer.wrapMode = TextureWrapMode.Clamp;
        var settings = new TextureImporterSettings();
        importer.ReadTextureSettings(settings);
        settings.spriteMeshType = SpriteMeshType.FullRect; // needed for sliced drawing
        settings.spriteBorder = border;
        importer.SetTextureSettings(settings);
        importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
