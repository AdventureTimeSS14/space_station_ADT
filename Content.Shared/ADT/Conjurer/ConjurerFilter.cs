using Content.Shared.Chemistry.Reagent;
using Content.Shared.Contraband;
using Content.Shared.Tag;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Conjurer;

[DataDefinition]
public sealed partial class ConjurerFilter
{
    [DataField]
    public List<string> RequireAllComponents = new();

    [DataField]
    public List<string> RequireAnyComponents = new();

    [DataField]
    public List<ProtoId<TagPrototype>> RequireAnyTags = new();

    [DataField]
    public List<string> RequireAnyParents = new();

    [DataField]
    public HashSet<EntProtoId> AllowedIds = new();

    [DataField]
    public List<string> ForbiddenComponents = new();

    [DataField]
    public List<ProtoId<TagPrototype>> ForbiddenTags = new();

    [DataField]
    public List<string> ForbiddenParents = new();

    [DataField]
    public HashSet<EntProtoId> ForbiddenIds = new();

    [DataField]
    public List<ProtoId<EntityCategoryPrototype>> ForbiddenCategories = new();

    [DataField]
    public List<string> ForbiddenIdWords = new();

    [DataField]
    public List<string> ForbiddenSuffixWords = new();

    [DataField]
    public List<ProtoId<ContrabandSeverityPrototype>> ForbiddenContraband = new();

    [DataField]
    public List<ProtoId<ReagentPrototype>> ForbiddenReagents = new();

    [DataField]
    public double? MinPrice;

    [DataField]
    public double? MaxPrice;

    [DataField]
    public List<ConjurerFilterException> Exceptions = new();

    public bool IsEmpty()
    {
        return RequireAllComponents.Count == 0
               && RequireAnyComponents.Count == 0
               && RequireAnyTags.Count == 0
               && RequireAnyParents.Count == 0
               && AllowedIds.Count == 0
               && ForbiddenComponents.Count == 0
               && ForbiddenTags.Count == 0
               && ForbiddenParents.Count == 0
               && ForbiddenIds.Count == 0
               && ForbiddenCategories.Count == 0
               && ForbiddenIdWords.Count == 0
               && ForbiddenSuffixWords.Count == 0
               && ForbiddenContraband.Count == 0
               && ForbiddenReagents.Count == 0
               && MinPrice == null
               && MaxPrice == null
               && Exceptions.Count == 0;
    }
}

[DataDefinition]
public sealed partial class ConjurerFilterException
{
    [DataField(required: true)]
    public ConjurerFilter Match = new();

    [DataField(required: true)]
    public List<ConjurerFilterCheck> Skip = new();
}

public enum ConjurerFilterCheck : byte
{
    Price,
    Contraband,
    Words,
}

[DataDefinition]
public sealed partial class ConjurerLimitGroup
{
    [DataField(required: true)]
    public string Id = string.Empty;

    [DataField(required: true)]
    public List<ProtoId<ConjurerFilterPrototype>> Match = new();

    [DataField]
    public int? MaxAlive;

    [DataField]
    public int? MaxTotal;

    [DataField]
    public TimeSpan Cooldown = TimeSpan.Zero;
}

[Prototype]
public sealed partial class ConjurerFilterPrototype : IPrototype
{
    [IdDataField]
    public string ID { get; private set; } = default!;

    [IncludeDataField]
    public ConjurerFilter Filter = new();
}
