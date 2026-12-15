using Content.Shared.ADT.Chaplain.Systems;
using Content.Shared.ADT.HolyDamage;
using Content.Shared.EntityEffects;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Chaplain.EntityEffects;

public sealed partial class ADTHolyDamage : EntityEffectBase<ADTHolyDamage>
{
    [DataField]
    public FixedPoint2 Amount = 1;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("reagent-effect-guidebook-holy-damage", ("chance", Probability), ("amount", Amount.Float()));
    }
}

public sealed partial class ADTHolyDamageEffectSystem : EntityEffectSystem<HolyAffectedComponent, ADTHolyDamage>
{
    [Dependency] private SharedChaplainSystem _chaplain = default!;

    protected override void Effect(Entity<HolyAffectedComponent> entity, ref EntityEffectEvent<ADTHolyDamage> args)
    {
        _chaplain.TryDealHolyDamage(entity, args.Effect.Amount * args.Scale, null);
    }
}
