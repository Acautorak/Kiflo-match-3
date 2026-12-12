#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

/// <summary>
/// Kiflo > Add Symbol Highlights: imports the highlight sprites (glow, rays, plate, frame), makes
/// an additive glow material, and adds SymbolHighlight to every prefab that has a Symbol on its
/// root (normally Assets/Prefabs/Symbol.prefab). Safe to run again; keeps your tuned values.
/// </summary>
public static class KifloSymbolHighlights
{
    private const string Folder = "Assets/Art/FX/Symbols";
    private const string GlowMatPath = "Assets/Art/FX/Materials/FX Sprite Glow.mat";

    // [MenuItem("Kiflo/Add Symbol Highlights")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var glow = ImportSprite("hl_glow.png");
        var rays = ImportSprite("hl_rays.png");
        var plate = ImportSprite("hl_plate.png");
        var frame = ImportSprite("hl_frame.png");
        if (glow == null || rays == null || plate == null || frame == null)
        {
            Debug.LogError($"[Kiflo] Highlight sprites missing in {Folder}.");
            return;
        }
        var glowMat = GlowMaterial();

        int count = 0;
        foreach (var guid in AssetDatabase.FindAssets("t:Prefab", new[] { "Assets/Prefabs" }))
        {
            var path = AssetDatabase.GUIDToAssetPath(guid);
            var asset = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            if (asset == null || asset.GetComponent<Symbol>() == null) continue;

            var contents = PrefabUtility.LoadPrefabContents(path);
            try
            {
                var hl = contents.GetComponent<SymbolHighlight>();
                if (hl == null) hl = contents.AddComponent<SymbolHighlight>();

                var so = new SerializedObject(hl);
                so.FindProperty("symbol").objectReferenceValue = contents.GetComponent<Symbol>();
                var fg = contents.transform.Find("Foreground");
                if (fg != null) so.FindProperty("art").objectReferenceValue = fg.GetComponent<SpriteRenderer>();
                so.FindProperty("glowSprite").objectReferenceValue = glow;
                so.FindProperty("raysSprite").objectReferenceValue = rays;
                so.FindProperty("plateSprite").objectReferenceValue = plate;
                so.FindProperty("frameSprite").objectReferenceValue = frame;
                so.FindProperty("glowMaterial").objectReferenceValue = glowMat;
                so.ApplyModifiedPropertiesWithoutUndo();

                PrefabUtility.SaveAsPrefabAsset(contents, path);
                count++;
                if (fg == null) Debug.LogWarning($"[Kiflo] {path}: no 'Foreground' child found - assign SymbolHighlight's Art by hand.");
            }
            finally
            {
                PrefabUtility.UnloadPrefabContents(contents);
            }
        }

        Debug.Log(count > 0
            ? $"[Kiflo] Symbol highlights added to {count} prefab(s). Specials and Oddballs now get a frame, plate, rays and glow."
            : "[Kiflo] No prefab with a Symbol component found under Assets/Prefabs.");
    }

    private static Material GlowMaterial()
    {
        var mat = AssetDatabase.LoadAssetAtPath<Material>(GlowMatPath);
        if (mat != null) return mat;
        var shader = Shader.Find("Kiflo/FX Additive");
        if (shader == null)
        {
            Debug.LogWarning("[Kiflo] 'Kiflo/FX Additive' shader not found - the glow uses normal blending.");
            return null;
        }
        mat = new Material(shader) { name = "FX Sprite Glow" };
        if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.3f);
        AssetDatabase.CreateAsset(mat, GlowMatPath);
        return mat;
    }

    private static Sprite ImportSprite(string file)
    {
        string path = $"{Folder}/{file}";
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceSynchronousImport);
        var importer = AssetImporter.GetAtPath(path) as TextureImporter;
        if (importer == null) return null;
        bool changed = false;
        if (importer.textureType != TextureImporterType.Sprite) { importer.textureType = TextureImporterType.Sprite; changed = true; }
        if (importer.spriteImportMode != SpriteImportMode.Single) { importer.spriteImportMode = SpriteImportMode.Single; changed = true; }
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, 256f)) { importer.spritePixelsPerUnit = 256f; changed = true; } // 1 unit across
        if (!importer.alphaIsTransparency) { importer.alphaIsTransparency = true; changed = true; }
        if (importer.mipmapEnabled) { importer.mipmapEnabled = false; changed = true; }
        if (changed) importer.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Sprite>(path);
    }
}
#endif
