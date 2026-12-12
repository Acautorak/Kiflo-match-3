// Events for the map / shop / currency / bonus-objective flow. Kept in their own file so
// GameEvents.cs stays untouched. Same convention: readonly structs, published via EventBus.

/// <summary>Fired whenever the wallet changes (and once at startup with Delta = 0 so UI can initialise).</summary>
public readonly struct CurrencyChangedEvent
{
    public readonly int Balance;
    public readonly int Delta;
    public readonly string Reason;
    public CurrencyChangedEvent(int balance, int delta, string reason)
    {
        Balance = balance;
        Delta = delta;
        Reason = reason;
    }
}

/// <summary>A fresh run map was generated (or restored). UI can draw the whole thing from Map.</summary>
public readonly struct MapGeneratedEvent
{
    public readonly RunMap Map;
    public MapGeneratedEvent(RunMap map) => Map = map;
}

/// <summary>The player must now pick their next node. Show Choices; call MapManager.SelectNode(id).</summary>
public readonly struct MapChoicesOfferedEvent
{
    public readonly MapNode[] Choices;
    public MapChoicesOfferedEvent(MapNode[] choices) => Choices = choices;
}

/// <summary>The player committed to a node (stage, boss or shop) - hide the map UI.</summary>
public readonly struct MapNodeEnteredEvent
{
    public readonly MapNode Node;
    public MapNodeEnteredEvent(MapNode node) => Node = node;
}

/// <summary>Unused by the endless map (it never completes). Kept so existing listeners compile.</summary>
public readonly struct RunMapCompletedEvent { }

/// <summary>A brand-new run started (fresh map generated) - not fired when resuming a saved run.</summary>
public readonly struct NewRunStartedEvent
{
    public readonly int Seed;
    public NewRunStartedEvent(int seed) => Seed = seed;
}

/// <summary>Shop opened - read ShopManager.Instance.Offers / RerollCost to draw it.</summary>
public readonly struct ShopOpenedEvent { }

/// <summary>Offers, sold flags or reroll cost changed (purchase or reroll) - redraw.</summary>
public readonly struct ShopOffersChangedEvent { }

/// <summary>Player left the shop; MapManager reacts by offering the next nodes.</summary>
public readonly struct ShopClosedEvent { }

/// <summary>Bonus objectives were rolled for the stage that just started.</summary>
public readonly struct BonusObjectivesSetEvent
{
    public readonly BonusObjective[] Objectives;
    public BonusObjectivesSetEvent(BonusObjective[] objectives) => Objectives = objectives;
}

public readonly struct BonusObjectiveProgressEvent
{
    public readonly BonusObjective Objective;
    public BonusObjectiveProgressEvent(BonusObjective objective) => Objective = objective;
}

public readonly struct BonusObjectiveCompletedEvent
{
    public readonly BonusObjective Objective;
    public BonusObjectiveCompletedEvent(BonusObjective objective) => Objective = objective;
}
