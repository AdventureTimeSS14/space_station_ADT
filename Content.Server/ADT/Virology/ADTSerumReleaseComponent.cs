using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.Chemistry.Reagent;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Virology;

[RegisterComponent]
public sealed partial class ADTSerumReleaseComponent : Component
{
    [DataField]
    public TimeSpan Interval = TimeSpan.FromSeconds(1);

    [ViewVariables]
    public EntityUid Station;

    [ViewVariables]
    public ProtoId<ADTDiseasePrototype> Disease;

    [ViewVariables]
    public ProtoId<ReagentPrototype> Reagent;

    [ViewVariables]
    public FixedPoint2 Dose;

    [ViewVariables]
    public TimeSpan NextDose;
}
