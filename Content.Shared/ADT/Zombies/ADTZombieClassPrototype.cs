using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Zombies;

[Prototype("adtZombieClass")]
public sealed partial class ADTZombieClassPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField(required: true)]
    public LocId Description;

    [DataField(required: true)]
    public SpriteSpecifier Icon = default!;

    [DataField]
    public Color Color = Color.DarkOliveGreen;

    [DataField]
    public int Order;

    [DataField(required: true)]
    public ProtoId<DamageModifierSetPrototype> ModifierSet;

    [DataField]
    public float DamageModifier = 1f;

    [DataField]
    public float HealingModifier = 1f;

    [DataField]
    public float SpeedModifier = 1f;

    [DataField]
    public float InfectionModifier = 1f;

    [DataField]
    public DamageSpecifier BonusDamage = new();

    [DataField]
    public EntProtoId? BiteStatusEffect;

    [DataField]
    public TimeSpan BiteStatusDuration = TimeSpan.FromSeconds(5);

    [DataField]
    public List<EntProtoId> Actions = new();

    [DataField]
    public ComponentRegistry Components = new();
}
