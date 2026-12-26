using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Side;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class HereticPaintingCurseComponent : Component
{
    [DataField]
    public HereticPaintingKind Kind = HereticPaintingKind.Weeping;

    [DataField]
    public HereticPaintingEffects Effects = new();

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan EndTime;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextTick;
}
