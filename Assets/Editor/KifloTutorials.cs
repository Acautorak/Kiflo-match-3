using System.Collections.Generic;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu: Kiflo > Create Tutorials
///
/// Writes the game's tutorial steps into Assets/Prefabs/Tutorial and puts them, in order, into the
/// scene's TutorialSequencer. Existing steps are updated in place rather than duplicated (the
/// Madness Symbol ones are matched by symbol, Grace Period by state), so their "already seen"
/// flags are kept. Steps in the sequencer that this tool doesn't know about stay at the end.
///
/// Edit wording here and run it again, or edit the assets directly afterwards - both are fine.
/// To see tutorials again while testing: Tools > Match3 > Clear Tutorial Seen Flags.
/// </summary>
public static class KifloTutorials
{
    private const string Folder = "Assets/Prefabs/Tutorial";
    private const string MadnessFolder = "Assets/Prefabs/Madness";

    // Colours used in body text.
    private const string Gold = "#FFD250";
    private const string Red = "#E8424F";
    private const string Purple = "#BF50F0";
    private const string Heart = "<color=" + Red + ">♥\u00A0heart</color>";
    private const string Coins = "<color=" + Gold + ">●\u00A0coins</color>";

    private class Entry
    {
        public string file;
        public TutorialTriggerType trigger;
        public int stage = -1;
        public GameManager.GameplayState state;
        public string symbol; // Madness Symbol asset name, for MadnessSymbolSpawned
        public string title;
        public string body;
    }

    private static List<Entry> Content() => new List<Entry>
    {
        // --- First stage: the basics, shown as 3 pages
        new Entry { file = "Tut_Welcome_Match", trigger = TutorialTriggerType.StageStarted, stage = 0,
            title = "Match 3 to clear",
            body = "Swap two <b>neighbouring</b> tiles to line up <b>3 or more</b> of the same kind.\nMatched tiles disappear and new ones fall in." },
        new Entry { file = "Tut_Welcome_Hearts", trigger = TutorialTriggerType.StageStarted, stage = 0,
            title = "Every swap must match",
            body = $"A swap that doesn't make a match costs you a {Heart}.\nLose them all and the run is over." },
        new Entry { file = "Tut_Welcome_Goal", trigger = TutorialTriggerType.StageStarted, stage = 0,
            title = "Reach the goal",
            body = "Your goal is shown at the <b>top of the screen</b>.\nReach it to clear the stage and choose where to go next." },

        // --- Things that happen on the board
        new Entry { file = "Tut_SpecialTile", trigger = TutorialTriggerType.SpecialSymbolCreated,
            title = "Special tile!",
            body = "Match <b>4</b> to make a tile that clears a whole <b>row or column</b>.\nMatch <b>5</b> for one that clears <b>every tile of a colour</b>.\nMatch a special tile to set it off." },
        new Entry { file = "Tut_Damage", trigger = TutorialTriggerType.DamageTaken,
            title = "Ouch!",
            body = $"You lost a {Heart}. Swaps that don't match and some {GameTerms.MadnessSymbols} cost hearts.\nHearts <b>carry over between stages</b>, so play carefully." },
        new Entry { file = "Tut_MadnessMeter", trigger = TutorialTriggerType.MadnessMeterFilling,
            title = "The Madness meter",
            body = $"{GameTerms.MadnessSymbols} fill the <color={Purple}>purple line</color> under the board.\nWhen it's full, a surprise <b>bonus round</b> begins!" },
        new Entry { file = "Tut_BonusObjectives", trigger = TutorialTriggerType.BonusObjectivesShown,
            title = "Bonus objectives",
            body = $"Optional side goals are listed under the board.\nComplete them for extra {Coins}." },
        new Entry { file = "Tut_Locks", trigger = TutorialTriggerType.LockOnBoard,
            title = "Locked tiles",
            body = "Locked tiles <b>can't be swapped</b>.\nInclude them in a match to break a layer of the lock. Some locks also melt away on their own after a few moves." },
        new Entry { file = "Tut_Burning", trigger = TutorialTriggerType.TileIgnited,
            title = "On fire!",
            body = "Burning tiles count down with every move.\nWhen they burn out they're <b>collected automatically</b> for points, and they count toward Collect goals." },
        new Entry { file = "Tut_Wonky", trigger = TutorialTriggerType.WonkyProc,
            title = "Wonky!",
            body = "Every now and then a random tile goes off like a special tile, all by itself.\nEnjoy the luck!" },
        new Entry { file = "TutorialStep", trigger = TutorialTriggerType.GameplayState, state = GameManager.GameplayState.GracePeriod,
            title = "Bonus moves!",
            body = "Goal reached! You have a few <b>bonus moves</b> left before the stage ends.\nMake them count." },
        new Entry { file = "Tut_GraceMove", trigger = TutorialTriggerType.GraceMoveArmed,
            title = "Free move",
            body = $"Your <b>next move is free</b>: it won't cost a {Heart} even if nothing matches." },

        // --- Madness symbols (the symbol's own icon is shown on the popup)
        new Entry { file = "Tut_OddballGoal", trigger = TutorialTriggerType.MadnessGoalStage,
            title = $"Clear the {GameTerms.MadnessSymbols}",
            body = $"{GameTerms.MadnessSymbols} are troublemaker tiles with their own tricks.\nInclude one in a match to damage it. Break enough of them to clear the stage!" },
        new Entry { file = "MadnessSymbolStep", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "ColorConvertKebab",
            title = "Color Convert Kebab",
            body = "Shuffles <b>7 random tiles</b> when it appears, after <b>every move</b> you make, and when it breaks.\nTakes <b>5 matches</b> to break." },
        new Entry { file = "MadnessSymbolStep2", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "EvilKebab",
            title = "Damage Kebab",
            body = $"Takes <b>3 matches</b> to break, and costs you a {Heart} when it does.\nBreak it when you can spare one." },
        new Entry { file = "MadnessSymbolStep2 1", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "GoldenChest",
            title = "Choco Treasure",
            body = "Worth <b>more points every move</b> it survives.\nTakes <b>7 matches</b> to crack open." },
        new Entry { file = "Tut_Madness_HealJelly", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "HealJelly",
            title = "Heal Jelly",
            body = $"Break it with <b>3 matches</b> to get back a {Heart}." },
        new Entry { file = "Tut_Madness_IgniteJelly", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "IgniteAllAround",
            title = "Ignite Jelly",
            body = "Break it with <b>2 matches</b> to set the tiles around it <b>on fire</b> and make every match worth <b>+50%</b> for 5 moves." },
        new Entry { file = "Tut_Madness_BombKebab", trigger = TutorialTriggerType.MadnessSymbolSpawned, symbol = "BossBombKebab",
            title = "Bomb Kebab",
            body = $"The number on it is its <b>fuse</b>. Match it before the fuse runs out, or it explodes for a {Heart}.\nIt keeps ticking until you do!" },

        // --- Between stages
        new Entry { file = "Tut_Map", trigger = TutorialTriggerType.MapOpened,
            title = "Choose your path",
            body = $"Tap a glowing node to travel there.\n<b>Stage</b>: a new level\n<color={Gold}><b>Shop</b></color>: buy powerups\n<color=#FF6666><b>Boss</b></color>: a big coin reward\nThe path never ends. How far can you go?" },
        new Entry { file = "Tut_Shop", trigger = TutorialTriggerType.ShopOpened,
            title = "The shop",
            body = $"Spend {Coins} on powerups that last the <b>whole run</b>.\nEach offer has limited stock and gets pricier with every copy. Don't like what you see? <b>Reroll</b>." },
        new Entry { file = "Tut_Boss", trigger = TutorialTriggerType.BossEntered,
            title = "Boss stage",
            body = $"Bosses play by their own rules: a <b>move limit</b>, falling <b>Bomb Kebabs</b>, or both.\nBeat one for a big bonus of {Coins}!" },
        new Entry { file = "Tut_SpecialLayout", trigger = TutorialTriggerType.SpecialLayoutEntered,
            title = "Special layout",
            body = "This stage has an unusual board shape with gaps in it.\nPlan your matches around them!" },
    };

    [MenuItem("Kiflo/Create Tutorials")]
    public static void Create()
    {
        var log = new StringBuilder("[KifloTutorials] Done:\n");
        if (!AssetDatabase.IsValidFolder(Folder))
        {
            if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
            AssetDatabase.CreateFolder("Assets/Prefabs", "Tutorial");
        }

        var existing = new List<TutorialStepDefinition>();
        foreach (var guid in AssetDatabase.FindAssets("t:TutorialStepDefinition", new[] { Folder }))
        {
            var s = AssetDatabase.LoadAssetAtPath<TutorialStepDefinition>(AssetDatabase.GUIDToAssetPath(guid));
            if (s != null) existing.Add(s);
        }

        var ordered = new List<TutorialStepDefinition>();
        int created = 0, updated = 0;
        foreach (var e in Content())
        {
            MadnessSymbolDefinition symbol = null;
            if (e.symbol != null)
            {
                symbol = AssetDatabase.LoadAssetAtPath<MadnessSymbolDefinition>($"{MadnessFolder}/{e.symbol}.asset");
                if (symbol == null)
                {
                    log.AppendLine($"  ! Madness Symbol '{e.symbol}' not found in {MadnessFolder} - skipped '{e.title}'");
                    continue;
                }
            }

            var step = FindExisting(existing, e, symbol);
            if (step == null)
            {
                step = ScriptableObject.CreateInstance<TutorialStepDefinition>();
                AssetDatabase.CreateAsset(step, $"{Folder}/{e.file}.asset");
                existing.Add(step);
                created++;
            }
            else updated++;

            Undo.RecordObject(step, "Tutorial content");
            step.triggerType = e.trigger;
            step.triggerState = e.state;
            step.onlyOnStageIndex = e.stage;
            step.triggerMadnessSymbol = symbol;
            step.title = e.title;
            step.body = e.body;
            step.showOnce = true;
            EditorUtility.SetDirty(step);
            ordered.Add(step);
        }
        AssetDatabase.SaveAssets();
        log.AppendLine($"  {created} step(s) created, {updated} updated in {Folder}");

        WireSequencer(ordered, log);
        Debug.Log(log.ToString());
    }

    private static TutorialStepDefinition FindExisting(List<TutorialStepDefinition> all, Entry e, MadnessSymbolDefinition symbol)
    {
        foreach (var s in all)
        {
            if (symbol != null)
            {
                if (s.triggerType == TutorialTriggerType.MadnessSymbolSpawned && s.triggerMadnessSymbol == symbol) return s;
            }
            else if (e.trigger == TutorialTriggerType.GameplayState)
            {
                if (s.triggerType == TutorialTriggerType.GameplayState && s.triggerState == e.state) return s;
            }
        }
        return AssetDatabase.LoadAssetAtPath<TutorialStepDefinition>($"{Folder}/{e.file}.asset");
    }

    private static void WireSequencer(List<TutorialStepDefinition> ordered, StringBuilder log)
    {
        var seq = Object.FindAnyObjectByType<TutorialSequencer>(FindObjectsInactive.Include);
        if (seq == null)
        {
            var host = Object.FindAnyObjectByType<PopupManager>(FindObjectsInactive.Include);
            if (host == null)
            {
                log.AppendLine("  ! No TutorialSequencer or PopupManager in the open scene - steps were saved but not wired");
                return;
            }
            seq = Undo.AddComponent<TutorialSequencer>(host.gameObject);
            log.AppendLine($"  + Added a TutorialSequencer to '{host.name}'");
        }

        var so = new SerializedObject(seq);
        var list = so.FindProperty("steps");

        // Keep any steps this tool doesn't manage, after the managed ones.
        var final = new List<Object>(ordered);
        for (int i = 0; i < list.arraySize; i++)
        {
            var o = list.GetArrayElementAtIndex(i).objectReferenceValue;
            if (o != null && !final.Contains(o)) final.Add(o);
        }

        list.arraySize = final.Count;
        for (int i = 0; i < final.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = final[i];
        so.ApplyModifiedProperties();
        EditorSceneManager.MarkSceneDirty(seq.gameObject.scene);
        log.AppendLine($"  TutorialSequencer now has {final.Count} step(s)");
    }
}
