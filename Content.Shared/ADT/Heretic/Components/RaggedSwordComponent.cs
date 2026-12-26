using Content.Shared.Damage.Prototypes;
using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class RaggedSwordComponent : Component
{
    [DataField, AutoNetworkedField]
    public int Kills;

    [DataField]
    public ProtoId<DamageTypePrototype> BonusDamageType = "Slash";

    [DataField]
    public FixedPoint2 DamagePerKill = 5;

    [DataField]
    public FixedPoint2 MaxBonusDamage = 40;

    [DataField]
    public List<ProtoId<DamageGroupPrototype>> HealGroups = new() { "Brute", "Burn", "Toxin", "Airloss" };

    [DataField]
    public float BaseHealPerGroup = 0.25f;

    [DataField]
    public float HealPerKill = 0.0625f;

    [DataField]
    public float MaxHealPerGroup = 0.75f;

    [DataField]
    public TimeSpan HealInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextHeal;

    [DataField]
    public float SpeedPerKill = 0.02f;

    [DataField]
    public float MaxSpeedBonus = 0.16f;

    [DataField]
    public TimeSpan KillCreditWindow = TimeSpan.FromSeconds(2);

    [ViewVariables]
    public EntityUid? User;

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> RecentHits = new();
}
