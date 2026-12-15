using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class MoonHallucinationComponent : Component
{
    [DataField]
    public EntityUid? Victim;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan DespawnAt;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextMove;

    [DataField]
    public TimeSpan MoveInterval = TimeSpan.FromSeconds(0.5);

    [DataField]
    public float MoveRange = 3f;
}
