using Content.Shared.ADT.Devil;
using Content.Shared.FixedPoint;

namespace Content.Server.ADT.Devil;

[RegisterComponent]
public sealed partial class ADTDevilSoulComponent : Component
{
    public EntityUid Creditor;
    public EntityUid? SellerMind;
    public EntityUid Body;
    public EntityUid SellerEntity;
    public bool SignedAsGhost;
    public bool Claimed;
    public TimeSpan? ClaimAt;
    public bool IsTestContract;
    public FixedPoint2 ContractDamage;
    public readonly List<DevilContractTerm> PendingTerms = new();
}

public sealed record DevilContractTerm(DevilContractChoice Choice, EntityUid Target, EntityUid? Grid, string Description)
{
    public TimeSpan? ReadyAt;
}



[RegisterComponent]
public sealed partial class ADTDevilClaimedMindComponent : Component;

[RegisterComponent]
public sealed partial class ADTDevilSoulOriginComponent : Component
{
    public EntityUid Body;
}
