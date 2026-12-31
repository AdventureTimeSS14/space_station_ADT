using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Squads;

[RegisterComponent]
public sealed partial class GridSquadsComponent : Component
{
    [ViewVariables]
    public readonly Dictionary<EntProtoId, EntityUid> Squads = new();
}
