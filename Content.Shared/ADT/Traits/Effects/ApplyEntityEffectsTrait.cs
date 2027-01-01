using Content.Shared.EntityEffects;

namespace Content.Shared.ADT.Traits.Effects;

public sealed partial class ApplyEntityEffectsTrait : BaseTraitEffect
{
    [DataField(required: true)]
    public EntityEffect[] Effects = default!;

    public override void Apply(TraitEffectContext ctx)
    {
        ctx.EntMan.System<SharedEntityEffectsSystem>().ApplyEffects(ctx.Player, Effects);
    }
}
