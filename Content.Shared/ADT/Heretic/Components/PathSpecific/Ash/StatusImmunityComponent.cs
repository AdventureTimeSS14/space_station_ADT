using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.Heretic.Components.PathSpecific.Ash;

[RegisterComponent, NetworkedComponent]
public sealed partial class StatusImmunityComponent : Component
{
    [DataField]
    public List<EntProtoId> Statuses = new();

    [DataField]
    public List<string> OldStatuses = new();
}
