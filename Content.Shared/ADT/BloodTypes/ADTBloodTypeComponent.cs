using Content.Shared.Chemistry.Reagent;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.BloodTypes;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class ADTBloodTypeComponent : Component
{
    [DataField(required: true), AutoNetworkedField]
    public ProtoId<ADTBloodSpeciesPrototype> Species;

    [DataField, AutoNetworkedField]
    public ProtoId<ADTBloodTypePrototype>? BloodType;

    [DataField]
    public ProtoId<ReagentPrototype> RejectedReagent = "ADTRejectedBlood";
}
