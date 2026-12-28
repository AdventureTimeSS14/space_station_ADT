using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Side;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class HereticPaintingBlessingComponent : Component
{
    [DataField]
    public TimeSpan CooldownReduction = TimeSpan.FromSeconds(5);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;

    [ViewVariables]
    public Dictionary<EntityUid, TimeSpan> Processed = new();
}
