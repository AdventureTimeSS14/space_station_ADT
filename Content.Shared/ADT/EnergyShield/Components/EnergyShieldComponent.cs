using Robust.Shared.Audio;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.EnergyShield;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class EnergyShieldComponent : Component
{
    [DataField]
    public float MaxHealth = 10f;

    [DataField]
    public float? Health;

    [DataField]
    public float DamagePerBlock = 1f;

    [DataField]
    public TimeSpan RechargeTime = TimeSpan.FromSeconds(15);

    [DataField]
    public TimeSpan EmpDisableTime = TimeSpan.FromSeconds(30);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan? NextRechargeTime;

    [DataField]
    public EntProtoId BubblePrototype = "ADTModsuitShieldBubble";

    [DataField]
    public EntProtoId SparksPrototype = "EffectSparks";

    [DataField]
    public SoundSpecifier? BlockSound = new SoundPathSpecifier("/Audio/ADT/Mecha/mech_shield_deflect.ogg");

    [ViewVariables]
    public EntityUid? Bubble;

    [ViewVariables]
    public EntityUid? Wearer;
}
