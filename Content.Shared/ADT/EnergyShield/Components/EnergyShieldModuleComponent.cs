using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.EnergyShield;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class EnergyShieldModuleComponent : Component
{
    [DataField]
    public float? Health;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextRechargeTime;
}
