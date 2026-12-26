using Content.Shared.Chat.Prototypes;
using Content.Shared.Damage;
using Content.Shared.FixedPoint;
using Content.Shared.Maps;
using Robust.Shared.GameStates;
using Robust.Shared.Prototypes;
using Robust.Shared.Serialization.TypeSerializers.Implementations.Custom;

namespace Content.Shared.ADT.Vampire.Components;

[Access(typeof(SharedVampireSystem))]
[RegisterComponent, NetworkedComponent, AutoGenerateComponentPause]
public sealed partial class VampireWeaknessComponent : Component
{
    [DataField]
    public DamageSpecifier HolyDamage = new()
    {
        DamageDict =
        {
            { "Heat", 10 },
        },
    };

    [DataField]
    public ProtoId<EmotePrototype> HolyScreamEmote = "Scream";

    [DataField]
    public List<ProtoId<ContentTileDefinition>> StarlightTiles = new()
    {
        "Space",
        "Lattice",
        "FloorGlass",
        "FloorRGlass",
    };

    [DataField]
    public DamageSpecifier SpaceDamage = new()
    {
        DamageDict =
        {
            { "Heat", 2.5 },
        },
    };

    [DataField]
    public DamageSpecifier StarlightBloodDamage = new()
    {
        DamageDict =
        {
            { "Cellular", 2.5 },
        },
    };

    [DataField]
    public FixedPoint2 StarlightBloodCost = 10;

    [DataField]
    public TimeSpan CheckInterval = TimeSpan.FromSeconds(1);

    [DataField(customTypeSerializer: typeof(TimeOffsetSerializer)), AutoPausedField]
    public TimeSpan NextCheck;
}
