using Content.Shared.Body;
using Content.Shared.Damage;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Body.Rejection;

[RegisterComponent]
public sealed partial class ADTOrganImmunityComponent : Component
{
    [DataField]
    public HashSet<ProtoId<OrganCategoryPrototype>> IgnoredCategories = new();

    [DataField]
    public EntProtoId SuppressionEffect = "ADTStatusEffectImmunosuppressed";

    [DataField]
    public TimeSpan UpdateInterval = TimeSpan.FromSeconds(5);

    [DataField]
    public TimeSpan RejectionTime = TimeSpan.FromMinutes(15);

    [DataField]
    public TimeSpan AdaptationTime = TimeSpan.FromMinutes(4);

    [DataField]
    public float SuppressedRecovery = 2f;

    [DataField]
    public float MildThreshold = 0.15f;

    [DataField]
    public float SevereThreshold = 0.4f;

    [DataField]
    public float SymptomChance = 0.1f;

    [DataField]
    public float RottenInfectionChance = 0.007f;

    [DataField]
    public DamageSpecifier SevereDamage = new();

    [DataField]
    public DamageSpecifier FailedDamage = new();

    [DataField]
    public LocId MildPopup = "adt-organ-rejection-mild";

    [DataField]
    public LocId SeverePopup = "adt-organ-rejection-severe";

    [DataField]
    public LocId FailedPopup = "adt-organ-rejection-failed";

    [DataField]
    public LocId LimbLostPopup = "adt-organ-rejection-limb-lost";

    [DataField]
    public LocId AcceptedPopup = "adt-organ-rejection-accepted";
}
