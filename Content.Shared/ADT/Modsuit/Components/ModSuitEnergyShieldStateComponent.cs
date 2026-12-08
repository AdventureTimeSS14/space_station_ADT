using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.ModSuits;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ModSuitEnergyShieldStateComponent : Component
{
    [DataField]
    public float MaxHealth = 10f;

    [DataField]
    public TimeSpan RechargeTime = TimeSpan.FromSeconds(15);

    [DataField]
    public float? Health;

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextRechargeTime;
}
