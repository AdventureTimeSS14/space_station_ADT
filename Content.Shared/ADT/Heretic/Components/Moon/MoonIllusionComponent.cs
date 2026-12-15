using Content.Shared.Damage;
using Robust.Shared.Audio;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent]
public sealed partial class MoonIllusionComponent : Component
{
    [DataField]
    public EntityUid? Caster;

    [DataField]
    public float Radius = 3f;

    [DataField]
    public DamageSpecifier Damage = new();

    [DataField]
    public float SanityDamage = 50f;

    [DataField]
    public TimeSpan StunTime = TimeSpan.FromSeconds(1);

    [DataField]
    public SoundSpecifier Sound = new SoundPathSpecifier("/Audio/ADT/Heretic/party_horn.ogg");
}
