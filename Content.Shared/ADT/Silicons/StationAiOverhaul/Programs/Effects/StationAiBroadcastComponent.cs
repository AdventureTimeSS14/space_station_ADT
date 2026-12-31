using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Silicons.StationAiOverhaul;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class StationAiBroadcastComponent : Component
{
    [DataField, AutoNetworkedField]
    public EntityUid Projection;
}
