using Content.Shared.ADT.Cargo.Prototypes;
using Content.Shared.Cargo;
using Content.Shared.Cargo.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Cargo;

[NetSerializable, Serializable]
public sealed class ADTCargoConsoleInterfaceState : BoundUserInterfaceState
{
    public string Name;
    public int Count;
    public int Capacity;
    public NetEntity Station;
    public List<CargoOrderData> Orders;
    public List<ProtoId<CargoProductPrototype>> Products;
    public Dictionary<ProtoId<CargoProductPrototype>, int> ProductCosts;
    public Dictionary<ProtoId<CargoCorporationPrototype>, int> Reputation;
    public HashSet<string> CompletedPromotions;
    public List<ADTCargoBountyData> AcceptedBounties;

    public TimeSpan NextFreezeTime;

    public ADTCargoConsoleInterfaceState(
        string name,
        int count,
        int capacity,
        NetEntity station,
        List<CargoOrderData> orders,
        List<ProtoId<CargoProductPrototype>> products,
        Dictionary<ProtoId<CargoProductPrototype>, int>? productCosts = null,
        Dictionary<ProtoId<CargoCorporationPrototype>, int>? reputation = null,
        List<ADTCargoBountyData>? acceptedBounties = null,
        TimeSpan nextFreezeTime = default,
        HashSet<string>? completedPromotions = null)
    {
        Name = name;
        Count = count;
        Capacity = capacity;
        Station = station;
        Orders = orders;
        Products = products;
        ProductCosts = productCosts ?? new();
        Reputation = reputation ?? new();
        CompletedPromotions = completedPromotions ?? new();
        AcceptedBounties = acceptedBounties ?? new();
        NextFreezeTime = nextFreezeTime;
    }
}
