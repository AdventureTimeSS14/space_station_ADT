using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;
using Robust.Shared.Utility;

namespace Content.Shared.ADT.Vampire.Prototypes;

[Prototype]
public sealed partial class VampireClassPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [DataField(required: true)]
    public LocId Name;

    [DataField]
    public LocId? Description;

    [DataField]
    public SpriteSpecifier? Icon;

    [DataField]
    public Color Color = Color.Red;

    [DataField]
    public Color EyeColor = Color.FromHex("#e22218");

    [DataField]
    public bool Selectable = true;

    [DataField]
    public int Order;

    [DataField]
    public Dictionary<int, List<EntProtoId>> Tiers = new();

    [DataField]
    public List<EntProtoId> FullPowerActions = new();

    [DataField]
    public Dictionary<EntProtoId, EntProtoId> Replaces = new();

    [DataField]
    public ComponentRegistry Components = new();

    [DataField]
    public int FullPowerVitae = 800;

    [DataField]
    public bool RequireVictimsForFullPower = true;

    [DataField]
    public int? XrayVitae;

    [DataField]
    public bool NightVisionOnSelect;

    [DataField]
    public EntProtoId? NightVisionEffect;

    [DataField]
    public Color? NightVisionColor;

    [DataField]
    public bool BlockGuns;

    [DataField]
    public bool WeakToGarlic;

    [DataField]
    public bool StrongHolyResistance;

    [DataField]
    public bool CloakIgnoresLight;

    [DataField]
    public bool AreaGlare;

    [DataField]
    public FixedPoint2 BiteBloodBonus = FixedPoint2.Zero;

    [DataField]
    public DamageSpecifier? BiteHeal;

    [DataField]
    public DamageSpecifier? BiteThrallHeal;

    [DataField]
    public DamageSpecifier? BiteLightDamage;

    [DataField]
    public float BiteLightRadius = 4f;
}
