using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Heretic.Components.Moon;

[RegisterComponent, NetworkedComponent]
public sealed partial class MoonAmuletComponent : Component
{
    [DataField]
    public float WearerSanityDamage = 50f;

    [DataField]
    public float ConvertThreshold = 25f;

    [DataField]
    public float ResistedSanityDamage = 20f;

    [DataField]
    public DamageSpecifier ObjectDamage = new();

    [DataField]
    public DamageSpecifier ConvertedDamage = new();

    [DataField]
    public DamageSpecifier ConvertHeal = new();

    [DataField]
    public EntProtoId MindShieldStatus = "MoonSleptStatusEffect";

    [DataField]
    public TimeSpan MindShieldStatusTime = TimeSpan.FromSeconds(120);

    [DataField]
    public string Slot = "neck";
}
