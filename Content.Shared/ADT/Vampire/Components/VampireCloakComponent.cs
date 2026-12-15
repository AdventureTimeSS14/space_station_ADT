using Content.Shared.Damage;
using Robust.Shared.Audio;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentState, AutoGenerateComponentPause]
public sealed partial class VampireCloakComponent : Component
{
    [DataField, AutoNetworkedField]
    public bool InDarkness;

    [DataField, AutoNetworkedField]
    public float SpeedModifier = 1.3f;

    [DataField]
    public float LightCheckRange = 4f;

    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;

    [DataField]
    public DamageModifierSet Vulnerability = new();

    [DataField, AutoNetworkedField]
    public EntProtoId? DisableEffect;

    [DataField, AutoNetworkedField]
    public SoundSpecifier? DisableSound;
}
