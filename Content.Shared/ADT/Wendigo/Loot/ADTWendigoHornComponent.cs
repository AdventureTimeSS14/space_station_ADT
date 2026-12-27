using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Wendigo.Loot;

[RegisterComponent, NetworkedComponent]
public sealed partial class ADTWendigoHornComponent : Component
{
    [DataField]
    public float Range = 3.5f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(30);

    [DataField]
    public EntProtoId FrostbiteEffect = "ADTStatusEffectWendigoFrostbite";

    [DataField]
    public TimeSpan FrostbiteDuration = TimeSpan.FromSeconds(4);

    [DataField]
    public EntProtoId FrenzyEffect = "ADTStatusEffectWendigoFrenzy";

    [DataField]
    public TimeSpan FrenzyDuration = TimeSpan.FromSeconds(5);

    [DataField]
    public float ShakeRange = 5f;

    [DataField]
    public float ShakeDuration = 6f;

    [DataField]
    public float ShakeStrength = 0.5f;

    [DataField]
    public SoundSpecifier UseSound = new SoundPathSpecifier("/Audio/Effects/guardian_warn.ogg");

    [DataField]
    public float SoundPitch = 0.75f;

    [ViewVariables]
    public TimeSpan NextUseAt;
}
