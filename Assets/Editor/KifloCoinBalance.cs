using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

/// <summary>
/// Menu: Kiflo > Apply Coin Balance
///
/// Writes the rebalanced coin values into the open scene's CurrencyManager, BonusObjectiveTracker
/// and ShopManager (scene values override script defaults, so changing the scripts alone does
/// nothing for components that already exist). Ctrl+Z undoes it; save the scene afterwards.
///
/// The numbers aim for a shop visit to afford about 2 powerups at any depth: coins from ~3 stages
/// (the average gap between shops on the endless map) vs. a 20-coin powerup growing +15% per stage.
/// </summary>
public static class KifloCoinBalance
{
    // [MenuItem("Kiflo/Apply Coin Balance")] - removed from the Kiflo menu (setup already applied; the code is still used by other tools)
    public static void Apply()
    {
        var log = new StringBuilder("[KifloCoinBalance] Applied:\n");
        Undo.SetCurrentGroupName("Apply Coin Balance");
        int group = Undo.GetCurrentGroup();
        bool any = false;

        any |= Set<CurrencyManager>(log,
            ("stageClearBase", 10f), ("stageClearPerStage", 1f), ("bossClearBonus", 30f),
            ("madnessSymbolReward", 1f), ("lockBrokenReward", 1f), ("startingCoins", 0f));

        any |= Set<BonusObjectiveTracker>(log,
            ("baseReward", 5f), ("rewardPerStage", 1f), ("noDamageRewardMultiplier", 2f));

        any |= Set<ShopManager>(log,
            ("offersPerShop", 3f), ("minStockPerOffer", 2f), ("maxStockPerOffer", 3f),
            ("priceGrowthPerStage", 0.15f), ("priceIncreasePerPurchase", 0.25f),
            ("baseRerollCost", 10f), ("rerollCostIncrease", 5f));

        // Coins are per-run now (see CurrencyManager.keepCoinsBetweenRuns).
        foreach (var c in Object.FindObjectsByType<CurrencyManager>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            var so = new SerializedObject(c);
            var p = so.FindProperty("keepCoinsBetweenRuns");
            if (p != null) { p.boolValue = false; so.ApplyModifiedProperties(); }
        }

        Undo.CollapseUndoOperations(group);
        if (!any)
        {
            Debug.LogWarning("[KifloCoinBalance] No CurrencyManager / BonusObjectiveTracker / ShopManager found in the open scene.");
            return;
        }
        EditorSceneManager.MarkAllScenesDirty();
        Debug.Log(log.ToString());
    }

    private static bool Set<T>(StringBuilder log, params (string field, float value)[] values) where T : Component
    {
        var found = Object.FindObjectsByType<T>(FindObjectsInactive.Include, FindObjectsSortMode.None);
        foreach (var comp in found)
        {
            var so = new SerializedObject(comp);
            foreach (var (field, value) in values)
            {
                var p = so.FindProperty(field);
                if (p == null) { log.AppendLine($"  ! {typeof(T).Name}.{field} not found"); continue; }
                if (p.propertyType == SerializedPropertyType.Integer) p.intValue = Mathf.RoundToInt(value);
                else if (p.propertyType == SerializedPropertyType.Float) p.floatValue = value;
                log.AppendLine($"  {typeof(T).Name}.{field} = {value}");
            }
            so.ApplyModifiedProperties();
        }
        return found.Length > 0;
    }
}
