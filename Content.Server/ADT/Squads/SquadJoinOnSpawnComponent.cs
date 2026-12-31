using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Squads;

[RegisterComponent]
public sealed partial class SquadJoinOnSpawnComponent : Component
{
    [DataField(required: true)]
    public EntProtoId Squad;

    [DataField]
    public bool Leader;

    [DataField]
    public SquadJoinScope Scope = SquadJoinScope.Grid;
}

public enum SquadJoinScope : byte
{
    Grid,
    Global,
    Own,
}
