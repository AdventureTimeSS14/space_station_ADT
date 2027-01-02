using Content.Shared.ADT.Devil;
using Content.Shared.CombatMode.Pacification;
using Content.Shared.FixedPoint;
using Content.Shared.Nutrition.Components;
using Content.Shared.Speech.Components;
using Content.Shared.Stunnable;
using Robust.Shared.Map;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Devil;

[RegisterComponent]
public sealed partial class ADTDevilRuleComponent : Component;

[RegisterComponent]
public sealed partial class ADTDevilEconomyComponent : Component
{
    [ViewVariables]
    public EntityUid Role;

    [ViewVariables]
    public int Souls;

    [ViewVariables]
    public bool SpiritSight = true;

    [ViewVariables]
    public bool SpiritHearing = true;

    [ViewVariables]
    public TimeSpan PhaseStartedAt;

    [ViewVariables]
    public TimeSpan PhaseReadyAt;

    [ViewVariables]
    public TimeSpan DisguiseStartedAt;

    [ViewVariables]
    public TimeSpan DisguiseReadyAt;

    [ViewVariables]
    public EntityUid? SuspendedBody;

    [ViewVariables]
    public List<EntityUid> DisguiseCopies = new();
}

[RegisterComponent]
public sealed partial class ADTDevilPhaseComponent : Component
{
    [ViewVariables]
    public EntityCoordinates Origin;

    [ViewVariables]
    public bool Rebirth;
}

[RegisterComponent]
public sealed partial class ADTDevilSoulComponent : Component
{
    [ViewVariables]
    public EntityUid Creditor;

    [ViewVariables]
    public EntityUid? SellerMind;

    [ViewVariables]
    public EntityUid Body;

    [ViewVariables]
    public EntityUid SellerEntity;

    [ViewVariables]
    public bool SignedAsGhost;

    [ViewVariables]
    public bool Claimed;

    [ViewVariables]
    public TimeSpan? ClaimAt;

    [ViewVariables]
    public bool IsTestContract;

    [ViewVariables]
    public FixedPoint2 ContractDamage;

    [ViewVariables]
    public List<DevilContractTerm> PendingTerms = new();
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
    [ViewVariables]
    public EntityUid Body;
}

[RegisterComponent]
public sealed partial class ADTDevilContractPaperComponent : Component
{
    [ViewVariables]
    public EntityUid Creditor;

    [ViewVariables]
    public EntityUid Seller;

    [ViewVariables]
    public EntityUid SignatoryMind;

    [ViewVariables]
    public List<DevilContractChoice> Choices = new();

    [ViewVariables]
    public string Terms = string.Empty;
}

[RegisterComponent]
public sealed partial class ADTDevilContractGrantsComponent : Component
{
    [ViewVariables]
    public List<EntityUid> Items = new();

    [ViewVariables]
    public Dictionary<EntProtoId, EntityUid> Statuses = new();

    [ViewVariables]
    public KnockedDownComponent? Knockdown;

    [ViewVariables]
    public BackwardsAccentComponent? Accent;

    [ViewVariables]
    public CreamPiedComponent? Pie;

    [ViewVariables]
    public TimeSpan? AccentUntil;

    [ViewVariables]
    public TimeSpan? PieUntil;
}

[RegisterComponent]
public sealed partial class ADTDevilContractPolymorphComponent : Component
{
    [ViewVariables]
    public EntityUid Form;
}

[RegisterComponent]
public sealed partial class ADTDevilRelationshipComponent : Component
{
    [ViewVariables]
    public EntityUid Partner;

    [ViewVariables]
    public DevilContractEffect Effect;

    [ViewVariables]
    public bool? Safe;

    [ViewVariables]
    public TimeSpan GraceUntil;

    [ViewVariables]
    public TimeSpan NextReaction;

    [ViewVariables]
    public int WithdrawalTicks;

    [ViewVariables]
    public PacifiedComponent? Pacification;
}

[RegisterComponent]
public sealed partial class ADTDevilContractVisionComponent : Component
{
    [ViewVariables]
    public DevilBodyChangeKind? Kind;

    [ViewVariables]
    public TimeSpan? Until;
}
