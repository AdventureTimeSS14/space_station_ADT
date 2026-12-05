using Robust.Shared.GameObjects;

namespace Content.Server.ADT.Silicons.Borgs.Components;

[RegisterComponent]
public sealed partial class AiRemoteBrainReserveComponent : Component
{
    [DataField]
    public EntityUid MindId;
}
