using Robust.Shared.GameStates;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class SandSlowtimeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float SlowFactor = 4f;

    [DataField, AutoNetworkedField]
    public float Range = 20f;

    [DataField]
    public List<SandSlowStep> MobSlowCurve = new();

    [DataField]
    public float GunDamageMultiplier = 0.1f;

    [DataField]
    public TimeSpan MobSlowInterval = TimeSpan.FromSeconds(0.25);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextMobSlow;

    [DataField]
    public HashSet<EntityUid> Slowed = new();

    [DataField]
    public HashSet<EntityUid> SlowedProjectiles = new();
}

[DataDefinition]
public partial record struct SandSlowStep
{
    [DataField]
    public float Distance;

    [DataField]
    public float Multiplier = 1f;

    public SandSlowStep()
    {
    }
}
