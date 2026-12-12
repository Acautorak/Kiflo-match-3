#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Kiflo > Set Up Blocked Cell Cues: imports the blocked-cell plate as a sprite and adds a
/// BlockedCellOverlay under the Board, so holes on special-layout stages read as "off limits".
/// Safe to run more than once.
/// </summary>
public static class KifloBlockedCells
{
    private const string SpritePath = "Assets/Art/FX/fx_blocked_cell.png";

    // [MenuItem("Kiflo/Set Up Blocked Cell Cues")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var sprite = ImportSprite();
        if (sprite == null)
        {
            Debug.LogError($"[Kiflo] Couldn't load {SpritePath} as a sprite.");
            return;
        }

        var board = Object.FindFirstObjectByType<Board>(FindObjectsInactive.Include);
        if (board == null)
        {
            Debug.LogError("[Kiflo] No Board in the open scene - open SampleScene first.");
            return;
        }

        var overlay = board.GetComponentInChildren<BlockedCellOverlay>(true);
        if (overlay == null)
        {
            var go = new GameObject("BlockedCells");
            Undo.RegisterCreatedObjectUndo(go, "Blocked Cell Cues");
            go.transform.SetParent(board.transform, false);
            overlay = Undo.AddComponent<BlockedCellOverlay>(go);
        }

        var so = new SerializedObject(overlay);
        so.FindProperty("board").objectReferenceValue = board;
        so.FindProperty("blockedSprite").objectReferenceValue = sprite;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(board.gameObject.scene);
        Selection.activeObject = overlay.gameObject;
        Debug.Log("[Kiflo] Blocked cell cues set up on '" + board.name + "/BlockedCells'. Save the scene (Ctrl+S).");
    }

    private static Sprite ImportSprite()
    {
        AssetDatabase.ImportAsset(SpritePath, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(SpritePath) as TextureImporter;
        if (importer == null) return null;

        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, 128f)) { importer.spritePixelsPerUnit = 128f; changed = true; }
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed) { importer.textureCompression = TextureImporterCompression.Uncompressed; changed = true; }
        if (changed) importer.SaveAndReimport();

        return AssetDatabase.LoadAssetAtPath<Sprite>(SpritePath);
    }
}
#endif
