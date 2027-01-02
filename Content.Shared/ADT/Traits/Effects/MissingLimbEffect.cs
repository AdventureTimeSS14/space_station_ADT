using Content.Shared.Body;
using Content.Shared.Preferences;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Traits.Effects;

public sealed partial class MissingLimbEffect : BaseTraitEffect
{
    [DataField(required: true)]
    public ProtoId<OrganCategoryPrototype> Limb;

    public override void Apply(TraitEffectContext ctx) => Remove(ctx.EntMan, ctx.Player);

    private void Remove(IEntityManager entities, EntityUid target)
    {
        foreach (var organ in entities.System<BodySystem>().EnumerateOrgans<DetachableOrganComponent>(target))
        {
            if (organ.Comp1.Category != Limb)
                continue;

            if (entities.System<DetachableOrganSystem>().Detach(organ.Owner) is { } detached)
                entities.DeleteEntity(detached);

            return;
        }
    }

    public static void ApplyPreview(IEntityManager entities, IPrototypeManager prototypes,
        EntityUid dummy, HumanoidCharacterProfile profile)
    {
        foreach (var id in profile.TraitPreferences)
        {
            if (!prototypes.TryIndex(id, out var trait))
                continue;

            foreach (var effect in trait.Effects)
            {
                if (effect is MissingLimbEffect missing)
                    missing.Remove(entities, dummy);
            }
        }
    }
}
