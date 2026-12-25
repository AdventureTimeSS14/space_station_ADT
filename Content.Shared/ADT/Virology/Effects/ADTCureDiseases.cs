using Content.Shared.ADT.Virology.Prototypes;
using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Virology.Effects;

public sealed partial class ADTCureDiseases : EntityEffectBase<ADTCureDiseases>
{
    [DataField]
    public bool VirusesOnly;

    [DataField]
    public bool GiveImmunity = true;

    [DataField]
    public ProtoId<ADTDiseasePrototype>? Disease;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        if (Disease is { } id && prototype.TryIndex(id, out var disease))
        {
            return Loc.GetString("reagent-effect-guidebook-adt-cure-disease",
                ("chance", Probability),
                ("disease", Loc.GetString(disease.Name)));
        }

        return Loc.GetString("reagent-effect-guidebook-adt-cure-diseases",
            ("chance", Probability),
            ("viruses", VirusesOnly));
    }
}
