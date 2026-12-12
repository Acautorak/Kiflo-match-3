using System.Text;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu: Kiflo > Set Up Boss Stages
///
/// 1. Creates the Bomb Kebab: a Madness Symbol (Assets/Prefabs/Madness/BossBombKebab.asset) with a
///    3-move fuse (Assets/Scripts/Madness Definitions/BossBombFuse.asset - Growing Damage that
///    detonates for 1 heart). It reuses the Evil Kebab's picture; swap in your own art any time.
///    It's NOT added to the normal refill spawn pool - only bosses drop it.
/// 2. Adds a BossStageController to the MapManager's object and wires it: the Bomb Kebab, a red
///    "BOSS - 12 moves left - kebabs in 2" line in the top HUD (in place of the score line during a
///    boss), and the world background sprite to tint red.
/// 3. Runs Kiflo > Create Tutorials so the Bomb Kebab and Boss tips are added too.
///
/// Safe to run again - existing assets/components are reused. Save the scene afterwards.
/// </summary>
public static class KifloBossSetup
{
    private const string FusePath = "Assets/Scripts/Madness Definitions/BossBombFuse.asset";
    private const string BombPath = "Assets/Prefabs/Madness/BossBombKebab.asset";
    private const string IconSourcePath = "Assets/Prefabs/Madness/EvilKebab.asset";

    // [MenuItem("Kiflo/Set Up Boss Stages")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Setup()
    {
        var log = new StringBuilder("[KifloBossSetup] Done:\n");

        // --- 1. Bomb Kebab assets
        var fuse = AssetDatabase.LoadAssetAtPath<MadnessGrowingDamageEffect>(FusePath);
        if (fuse == null)
        {
            fuse = ScriptableObject.CreateInstance<MadnessGrowingDamageEffect>();
            fuse.damagePerMoveSurvived = 0;
            fuse.detonateAfterMoves = 3;
            fuse.detonateDamage = 1;
            AssetDatabase.CreateAsset(fuse, FusePath);
            log.AppendLine("  + " + FusePath + " (explodes for 1 heart every 3 moves it survives)");
        }

        var bomb = AssetDatabase.LoadAssetAtPath<MadnessSymbolDefinition>(BombPath);
        if (bomb == null)
        {
            bomb = ScriptableObject.CreateInstance<MadnessSymbolDefinition>();
            bomb.title = "Bomb Kebab";
            bomb.description = "Dropped by bosses. Match it before its fuse runs out or it explodes for a heart.";
            var iconSource = AssetDatabase.LoadAssetAtPath<MadnessSymbolDefinition>(IconSourcePath);
            bomb.icon = iconSource != null ? iconSource.icon : null;
            bomb.immunityMode = MadnessImmunityMode.None; // one match clears it
            bomb.immunityAmount = 0;
            bomb.onSpawnedEffects = new MadnessEffect[0];
            bomb.onSurvivedMoveEffects = new MadnessEffect[] { fuse };
            bomb.onClearedEffects = new MadnessEffect[0];
            AssetDatabase.CreateAsset(bomb, BombPath);
            log.AppendLine("  + " + BombPath + " (uses the Evil Kebab picture for now)");
        }
        AssetDatabase.SaveAssets();

        // --- 2. Controller
        var controller = Object.FindAnyObjectByType<BossStageController>(FindObjectsInactive.Include);
        if (controller == null)
        {
            var host = Object.FindAnyObjectByType<MapManager>(FindObjectsInactive.Include);
            if (host == null)
            {
                Debug.LogError("[KifloBossSetup] No MapManager in the open scene - open the gameplay scene first.");
                return;
            }
            controller = Undo.AddComponent<BossStageController>(host.gameObject);
            log.AppendLine($"  + BossStageController on '{host.name}'");
        }

        var so = new SerializedObject(controller);
        so.FindProperty("bombKebab").objectReferenceValue = bomb;

        // HUD line, in the top HUD where the score sits (the score hides during a boss).
        var ui = Object.FindAnyObjectByType<UIManager>(FindObjectsInactive.Include);
        TMP_Text scoreText = null;
        if (ui != null) scoreText = new SerializedObject(ui).FindProperty("scoreText").objectReferenceValue as TMP_Text;
        Transform hudTop = null;
        if (scoreText != null && scoreText.canvas != null)
            hudTop = scoreText.canvas.rootCanvas.transform.Find("HUD_Top");
        if (hudTop == null && scoreText != null) hudTop = scoreText.transform.parent;

        if (hudTop != null)
        {
            var info = hudTop.Find("BossInfo")?.GetComponent<TextMeshProUGUI>();
            if (info == null)
            {
                var go = new GameObject("BossInfo", typeof(RectTransform)) { layer = 5 };
                go.transform.SetParent(hudTop, false);
                Undo.RegisterCreatedObjectUndo(go, "Create BossInfo");
                info = go.AddComponent<TextMeshProUGUI>();
            }
            var rt = info.rectTransform;
            rt.anchorMin = new Vector2(0.05f, 0.06f);
            rt.anchorMax = new Vector2(0.95f, 0.38f);
            rt.offsetMin = rt.offsetMax = Vector2.zero;
            info.text = "BOSS  ·  12 moves left  ·  kebabs in 2";
            info.enableAutoSizing = true;
            info.fontSizeMin = 18;
            info.fontSizeMax = 30;
            info.alignment = TextAlignmentOptions.Center;
            info.color = new Color(1f, 0.42f, 0.45f);
            info.textWrappingMode = TextWrappingModes.NoWrap;
            info.raycastTarget = false;
            info.gameObject.SetActive(false);
            so.FindProperty("infoText").objectReferenceValue = info;

            var hide = so.FindProperty("hideDuringBoss");
            hide.arraySize = scoreText != null ? 1 : 0;
            if (scoreText != null) hide.GetArrayElementAtIndex(0).objectReferenceValue = scoreText.gameObject;
            log.AppendLine("  HUD: red boss rules line (replaces the score line during a boss)");
        }
        else log.AppendLine("  ! Couldn't find the top HUD - run Kiflo > Arrange UI first, then this again");

        // World background to tint.
        foreach (var sr in Object.FindObjectsByType<SpriteRenderer>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr.name != "Backgorund" && sr.name != "Background") continue;
            so.FindProperty("background").objectReferenceValue = sr;
            log.AppendLine($"  Background '{sr.name}' turns red during bosses");
            break;
        }

        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(controller.gameObject.scene);
        Debug.Log(log.ToString());

        // --- 3. Tutorials (adds the Bomb Kebab tip now that it exists)
        KifloTutorials.Create();
    }
}
