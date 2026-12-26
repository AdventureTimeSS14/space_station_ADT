using Content.Shared.Alert;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class MoonRegaliaWearerComponent : Component
{
    [DataField]
    public float BrainDamage;

    [DataField]
    public List<float> BrainThresholds = new();

    [DataField]
    public ProtoId<AlertPrototype> Alert = "MoonBrain";

    [DataField]
    public float DamageMultiplier = 1.15f;

    [DataField]
    public ProtoId<DamageTypePrototype> ConvertedDamageType = "Cellular";

    [DataField]
    public DamageSpecifier BurnDamage = new();

    [DataField]
    public TimeSpan BurnInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextBurn;

    [DataField]
    public List<EntProtoId> BlockedStatuses = new();

    [DataField]
    public List<string> BlockedOldStatuses = new();
}
