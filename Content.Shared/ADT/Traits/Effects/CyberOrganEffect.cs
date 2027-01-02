using System.Linq;
using Content.Shared.Body;
using Robust.Shared.Prototypes;

namespace Content.Shared.ADT.Traits.Effects;

public sealed partial class CyberOrganEffect : BaseTraitEffect
{
    [DataField(required: true)]
    public EntProtoId<OrganComponent> Replacement;

    public override void Apply(TraitEffectContext ctx)
    {
        var entities = ctx.EntMan;
        var body = entities.System<BodySystem>();
        var relations = entities.System<OrganRelationSystem>();
        var prototype = ctx.Proto.Index(Replacement);
        if (!prototype.TryComp<OrganComponent>(out var organ, ctx.CompFactory) ||
            organ.Category is not { } category)
            return;

        foreach (var original in body.EnumerateOrgans<InternalChildOrganComponent>(ctx.Player))
        {
            if (original.Comp1.Category != category)
                continue;

            var parent = relations.AllParents(original.Owner).FirstOrDefault();
            if (parent == default)
                return;

            var replacement = entities.SpawnEntity(Replacement, ctx.Transform.Coordinates);
            if (!body.TryRemoveOrgan(original.Owner))
            {
                entities.DeleteEntity(replacement);
                return;
            }

            if (!body.TryInsertOrgan(ctx.Player, replacement))
            {
                body.TryInsertOrgan(ctx.Player, original.Owner);
                entities.DeleteEntity(replacement);
                return;
            }

            relations.Relate(parent.Owner, replacement);
            if (entities.TryGetComponent<VisualOrganComponent>(original.Owner, out var visual))
                entities.System<SharedVisualBodySystem>().ApplyProfiles(ctx.Player, new() { [category] = visual.Profile });

            entities.DeleteEntity(original.Owner);
            return;
        }
    }
}
