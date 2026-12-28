using Content.Shared.Damage;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization;

namespace Content.Shared.ADT.Heretic.Components.Side;

[RegisterComponent, NetworkedComponent]
public sealed partial class HereticPaintingComponent : Component
{
    [DataField]
    public HereticPaintingKind Kind = HereticPaintingKind.Weeping;

    [DataField(required: true)]
    public LocId HereticExamine;

    [DataField(required: true)]
    public LocId HeathenExamine;

    [DataField]
    public HereticPaintingEffects Effects = new();

    public HashSet<NetEntity> ValidTargets = new();
}

[DataDefinition]
public sealed partial class HereticPaintingEffects
{
    [DataField]
    public TimeSpan CurseDuration = TimeSpan.FromMinutes(2);

    [DataField]
    public TimeSpan CurseInterval = TimeSpan.FromSeconds(10);

    [DataField]
    public TimeSpan BlessDuration = TimeSpan.FromMinutes(2);

    [DataField]
    public TimeSpan JitterTime = TimeSpan.FromSeconds(4);

    [DataField]
    public float HungerDrain = 75f;

    [DataField]
    public float HungerGain = 500f;

    [DataField]
    public EntProtoId SlowStatus = "HereticPaintingSlowdownStatusEffect";

    [DataField]
    public TimeSpan SlowTime = TimeSpan.FromSeconds(10);

    [DataField]
    public EntProtoId SpeedStatus = "ReagentSpeedStatusEffect";

    [DataField]
    public TimeSpan SpeedTime = TimeSpan.FromSeconds(30);

    [DataField]
    public string ProtectedSlot = "outerClothing";

    [DataField]
    public TimeSpan ScratchJitterTime = TimeSpan.FromSeconds(2);

    [DataField]
    public TimeSpan StutterTime = TimeSpan.FromSeconds(6);

    [DataField]
    public DamageSpecifier ScratchDamage = new();

    [DataField]
    public EntProtoId RustTile = "TileHereticRustRune";

    [DataField]
    public float SanityGain = 50f;

    [DataField]
    public string JitterOldStatus = "Jitter";

    [DataField]
    public TimeSpan CooldownReduction = TimeSpan.FromSeconds(5);
}

[Serializable, NetSerializable]
public enum HereticPaintingKind : byte
{
    Weeping,
    Desire,
    Vines,
    Beauty,
    Rust,
}
