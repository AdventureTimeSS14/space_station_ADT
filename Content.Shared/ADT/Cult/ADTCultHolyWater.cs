using Content.Shared.EntityEffects;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Cult;

public sealed partial class ADTCultPurge : EntityEffectBase<ADTCultPurge>
{
    [DataField]
    public ProtoId<ADTCultAspectPrototype> ProtectingAspect = "Salutis";

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("reagent-effect-guidebook-adt-cult-purge", ("chance", Probability));
    }
}
