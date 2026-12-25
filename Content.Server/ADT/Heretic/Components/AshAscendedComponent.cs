using Content.Shared.Damage;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Server.ADT.Heretic.Components;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class AshAscendedComponent : Component
{
    [DataField]
    public EntProtoId FirePrototype = "HereticFireAA";

    [DataField]
    public int FireCount = 3;

    [DataField]
    public float Radius = 2.5f;

    [DataField]
    public TimeSpan FireInterval = TimeSpan.FromSeconds(2);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextFire;

    [DataField]
    public DamageModifierSet DamageModifiers = new();
}
