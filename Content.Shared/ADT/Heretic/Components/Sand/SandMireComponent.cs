using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent]
public sealed partial class SandMireComponent : Component
{
    [DataField]
    public EntityUid? Heretic;

    [DataField]
    public TimeSpan HoldTime = TimeSpan.FromSeconds(1.5);

    [DataField]
    public EntProtoId MiredStatus = "StatusEffectSandMired";

    [DataField]
    public HashSet<EntityUid> Caught = new();
}
