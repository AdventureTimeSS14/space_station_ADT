using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Virology.Effects;

public sealed partial class ADTContractDisease : EntityEffectBase<ADTContractDisease>
{
    [DataField(required: true)]
    public ProtoId<ADTDiseasePrototype> Disease;

    [DataField]
    public bool Hidden;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        if (!prototype.TryIndex(Disease, out var disease))
            return null;

        return Loc.GetString("reagent-effect-guidebook-adt-contract-disease",
            ("chance", Probability),
            ("disease", Loc.GetString(disease.Name)));
    }
}

public sealed partial class ADTCureZombie : EntityEffectBase<ADTCureZombie>
{
    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("reagent-effect-guidebook-adt-cure-zombie", ("chance", Probability));
    }
}

public sealed partial class ADTZombify : EntityEffectBase<ADTZombify>
{
    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return null;
    }
}
