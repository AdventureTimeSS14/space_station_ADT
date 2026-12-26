using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Wendigo;

[RegisterComponent]
public sealed partial class ADTWendigoFrostTrapComponent : Component
{
    [DataField]
    public DamageSpecifier Damage = new()
    {
        DamageDict = { { "Cold", 14 } },
    };

    [DataField]
    public EntProtoId StatusEffect = "ADTStatusEffectWendigoFrostbite";

    [DataField]
    public TimeSpan EffectDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public SoundSpecifier? TriggerSound = new SoundPathSpecifier("/Audio/Effects/glass_break1.ogg");
}
