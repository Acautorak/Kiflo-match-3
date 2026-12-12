#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Kiflo > Fit To Any Screen: stops parts of the game getting cut off on different devices.
/// - Canvas Scaler -> Expand: the whole 1080x1920 layout always fits; extra space is added
///   around it instead of UI being pushed off the edges.
/// - Adds ScreenFit to the main camera: zooms out on narrow screens so the board always fits,
///   keeps the HUD bands pinned to the board's edges, and keeps the background covering the view.
/// Safe to re-run.
/// </summary>
public static class KifloScreenFit
{
    [MenuItem("Kiflo/Fit To Any Screen")]
    public static void Setup()
    {
        var cam = Camera.main;
        if (cam == null) cam = Object.FindFirstObjectByType<Camera>();
        if (cam == null) { Debug.LogError("[Kiflo] No camera in the open scene."); return; }

        Transform root = null;
        foreach (var c in Object.FindObjectsByType<Canvas>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.isRootCanvas && c.transform.Find("HUD_Top") != null) { root = c.transform; break; }
        if (root == null) { Debug.LogError("[Kiflo] No Canvas with HUD_Top in the open scene."); return; }

        var scaler = root.GetComponent<CanvasScaler>();
        if (scaler != null)
        {
            Undo.RecordObject(scaler, "Fit to any screen");
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        }

        var fit = cam.GetComponent<ScreenFit>();
        if (fit == null) fit = Undo.AddComponent<ScreenFit>(cam.gameObject);
        var so = new SerializedObject(fit);
        so.FindProperty("board").objectReferenceValue = Object.FindFirstObjectByType<Board>(FindObjectsInactive.Include);
        so.FindProperty("hudTop").objectReferenceValue = root.Find("HUD_Top");
        so.FindProperty("hudBottom").objectReferenceValue = root.Find("HUD_Bottom");
        if (scaler != null) so.FindProperty("referenceResolution").vector2Value = scaler.referenceResolution;

        // The scene's full-screen background sprite (the one boss stages tint).
        SpriteRenderer bg = null;
        var boss = Object.FindFirstObjectByType<BossStageController>(FindObjectsInactive.Include);
        if (boss != null)
        {
            var p = new SerializedObject(boss).FindProperty("background");
            if (p != null) bg = p.objectReferenceValue as SpriteRenderer;
        }
        if (bg == null)
            foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (sr.name.StartsWith("Back")) { bg = sr; break; }
        so.FindProperty("background").objectReferenceValue = bg;
        so.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(cam.gameObject.scene);
        Debug.Log($"[Kiflo] Fit to any screen: Canvas Scaler set to Expand, ScreenFit added to '{cam.name}'" +
                  (bg != null ? $", background '{bg.name}' kept covering the view" : "") +
                  ". Save the scene (Ctrl+S), then try a few shapes in the Game view (e.g. 1080x2400, 1080x1920, 1920x1080).");
    }
}
#endif
