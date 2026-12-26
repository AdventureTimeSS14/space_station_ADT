using Content.Shared.Actions;
using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Conjurer;

public sealed partial class ConjurerActionEvent : InstantActionEvent;

[Serializable, NetSerializable]
public enum ConjurerUiKey : byte
{
    Key,
}

[Serializable, NetSerializable]
public enum ConjurerSpawnMode : byte
{
    Hand,
    Nearby,
}

[Serializable, NetSerializable]
public readonly record struct ConjurerCatalogEntry(string Id, bool IsItem, FixedPoint2 Cost, int[] Groups);

[Serializable, NetSerializable]
public readonly record struct ConjurerGroupState(
    string Id,
    int Alive,
    int? MaxAlive,
    int Total,
    int? MaxTotal,
    TimeSpan NextSpawn);

[Serializable, NetSerializable]
public sealed class ConjurerBoundUserInterfaceState : BoundUserInterfaceState
{
    public readonly bool AllowHands;
    public readonly bool AllowNearby;
    public readonly int Alive;
    public readonly int? MaxAlive;
    public readonly int Total;
    public readonly int? MaxTotal;
    public readonly TimeSpan NextSpawn;
    public readonly ProtoId<CurrencyPrototype>? Currency;
    public readonly List<ConjurerGroupState> Groups;

    public ConjurerBoundUserInterfaceState(
        bool allowHands,
        bool allowNearby,
        int alive,
        int? maxAlive,
        int total,
        int? maxTotal,
        TimeSpan nextSpawn,
        ProtoId<CurrencyPrototype>? currency,
        List<ConjurerGroupState> groups)
    {
        AllowHands = allowHands;
        AllowNearby = allowNearby;
        Alive = alive;
        MaxAlive = maxAlive;
        Total = total;
        MaxTotal = maxTotal;
        NextSpawn = nextSpawn;
        Currency = currency;
        Groups = groups;
    }
}

[Serializable, NetSerializable]
public sealed class ConjurerCatalogMessage : BoundUserInterfaceMessage
{
    public readonly List<ConjurerCatalogEntry> Entries;

    public ConjurerCatalogMessage(List<ConjurerCatalogEntry> entries)
    {
        Entries = entries;
    }
}

[Serializable, NetSerializable]
public sealed class ConjurerCatalogRequestMessage : BoundUserInterfaceMessage;

[Serializable, NetSerializable]
public sealed class ConjurerSpawnMessage : BoundUserInterfaceMessage
{
    public readonly string Prototype;
    public readonly ConjurerSpawnMode Mode;

    public ConjurerSpawnMessage(string prototype, ConjurerSpawnMode mode)
    {
        Prototype = prototype;
        Mode = mode;
    }
}

[ByRefEvent]
public record struct ConjurerPaymentAttemptEvent(
    EntityUid Conjurer,
    string Prototype,
    ProtoId<CurrencyPrototype> Currency,
    FixedPoint2 Amount,
    bool Handled = false,
    bool Paid = false);
