using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.PAI.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState(true)]
public sealed partial class ADTPaiHologramComponent : Component
{
    [ViewVariables]
    public EntityUid? Card;

    [DataField, AutoNetworkedField]
    public ProtoId<ADTPaiChassisPrototype> Chassis = "ADTPaiRepairbot";

    [DataField, AutoNetworkedField]
    public Color Color = Color.FromHex("#6adaff");

    [DataField, AutoNetworkedField]
    public bool Resting;

    [DataField, AutoNetworkedField]
    public TimeSpan ProjectedAt;

    [DataField, AutoNetworkedField]
    public TimeSpan? LastHit;

    [DataField]
    public string Shader = "ADTPaiHologram";
}
