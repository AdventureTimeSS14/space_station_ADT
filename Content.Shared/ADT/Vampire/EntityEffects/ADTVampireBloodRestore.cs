using Content.Shared.ADT.Vampire;
using Content.Shared.ADT.Vampire.Components;
using Content.Shared.FixedPoint;
using Robust.Shared.Prototypes;

namespace Content.Shared.EntityEffects.Effects;

public sealed partial class ADTVampireBloodRestore : EntityEffectBase<ADTVampireBloodRestore>
{
    [DataField]
    public FixedPoint2 Amount = 1;

    public override string? EntityEffectGuidebookText(IPrototypeManager prototype, IEntitySystemManager entSys)
    {
        return Loc.GetString("reagent-effect-guidebook-vampire-blood-restore", ("chance", Probability), ("amount", Amount.Float()));
    }
}

public sealed partial class ADTVampireBloodRestoreEffectSystem : EntityEffectSystem<VampireComponent, ADTVampireBloodRestore>
{
    [Dependency] private SharedVampireSystem _vampire = default!;

    protected override void Effect(Entity<VampireComponent> entity, ref EntityEffectEvent<ADTVampireBloodRestore> args)
    {
        var multiplier = CompOrNull<VampireBiteComponent>(entity)?.BloodPackMultiplier ?? 1f;
        _vampire.AddBlood(entity, args.Effect.Amount * args.Scale * multiplier);
    }
}
