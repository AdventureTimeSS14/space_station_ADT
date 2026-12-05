using Robust.Shared.GameStates;

namespace Content.Shared.ADT.Heretic.Components;

[RegisterComponent, NetworkedComponent, AutoGenerateComponentState]
public sealed partial class SandSlowtimeComponent : Component
{
    [DataField, AutoNetworkedField]
    public float SlowFactor = 4f;

    [DataField, AutoNetworkedField]
    public float Range = 20f;

    [DataField]
    public List<SandSlowStep> MobSlowCurve = new()
    {
        new(0f, 0.2f),
        new(6f, 0.4f),
        new(8f, 0.6f),
        new(10f, 0.8f),
        new(20f, 1f),
    };

    [DataField]
    public float HitscanDamageMultiplier = 0.1f;
}

[DataDefinition]
public readonly partial record struct SandSlowStep(
    [property: DataField] float Distance,
    [property: DataField] float Multiplier)
{
    public SandSlowStep() : this(0f, 1f)
    {
    }
}
