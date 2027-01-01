using Content.Shared.Antag;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Squads;

[RegisterComponent]
public sealed partial class AntagSquadRuleComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Squad;

    [DataField]
    public List<ProtoId<AntagSpecifierPrototype>> Leaders = new();

    [ViewVariables]
    public EntityUid? SquadUid;
}
