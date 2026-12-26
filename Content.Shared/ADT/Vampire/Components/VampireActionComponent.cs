using Content.Shared.FixedPoint;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Vampire.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class VampireActionComponent : Component
{
    [DataField]
    public EntProtoId? Effect;

    [DataField]
    public EntProtoId? TargetEffect;

    [DataField, AutoNetworkedField]
    public FixedPoint2 BloodCost = FixedPoint2.Zero;

    [DataField]
    public int RequiredVitae;

    [DataField]
    public bool RequiresFullPower;

    [DataField]
    public bool FreeToggleOff = true;

    [DataField]
    public bool AffectedByTrophies;

    [ViewVariables]
    public bool SkipCharge;

    [ViewVariables]
    public FixedPoint2? CostOverride;

    [ViewVariables]
    public TimeSpan? CooldownOverride;
}
