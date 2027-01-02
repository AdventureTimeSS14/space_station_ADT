using Content.Shared.FixedPoint;
using Content.Shared.Store;
using Robust.Shared.Audio;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Conjurer;

[RegisterComponent, AutoGenerateComponentPause]
public sealed partial class ConjurerComponent : Component
{
    [DataField]
    public EntProtoId Action = "ActionADTConjure";

    [DataField]
    public EntityUid? ActionEntity;

    [DataField]
    public ProtoId<ConjurerFilterPrototype> Safety = "ADTConjurerSafety";

    [DataField]
    public List<ProtoId<ConjurerFilterPrototype>> Filters = new();

    [DataField]
    public ConjurerFilter Filter = new();

    [DataField]
    public List<ConjurerLimitGroup> Groups = new()
    {
        new ConjurerLimitGroup
        {
            Id = "valuables",
            Match = new List<ProtoId<ConjurerFilterPrototype>>
            {
                "ADTConjurerValuableCurrency",
                "ADTConjurerValuableExpensive",
            },
            MaxAlive = 1,
            Cooldown = TimeSpan.FromMinutes(10),
        },
    };

    [DataField]
    public bool AllowHands = true;

    [DataField]
    public bool AllowNearby = true;

    [DataField]
    public float Radius = 1.5f;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.FromSeconds(3);

    [DataField]
    public int? MaxAlive = 10;

    [DataField]
    public int? MaxPerPrototype = 3;

    [DataField]
    public int? MaxTotal;

    [DataField]
    public TimeSpan? Lifetime;

    [DataField]
    public bool DeleteOnRemove;

    [DataField]
    public bool Worthless;

    [DataField]
    public ProtoId<CurrencyPrototype>? Currency;

    [DataField]
    public FixedPoint2 Cost = FixedPoint2.Zero;

    [DataField]
    public float PriceCostMultiplier;

    [DataField]
    public SoundSpecifier? Sound = new SoundPathSpecifier("/Audio/Magic/blink.ogg");

    [DataField]
    public EntProtoId? Effect;

    [DataField, AutoPausedField]
    public TimeSpan NextSpawn;

    [DataField]
    public int SpawnedTotal;

    [DataField]
    public Dictionary<string, ConjurerGroupProgress> GroupProgress = new();

    [ViewVariables]
    public List<EntityUid> Spawned = new();

    [ViewVariables]
    public TimeSpan NextCatalogSend;

    [ViewVariables]
    public TimeSpan NextRequest;
}

[DataDefinition]
public sealed partial class ConjurerGroupProgress
{
    [DataField]
    public int Total;

    [DataField]
    public TimeSpan NextSpawn;
}
