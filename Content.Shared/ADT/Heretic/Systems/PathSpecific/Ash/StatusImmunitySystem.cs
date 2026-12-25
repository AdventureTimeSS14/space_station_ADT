using Content.Shared.Heretic.Components.PathSpecific.Ash;
using Content.Shared.StatusEffect;
using Content.Shared.StatusEffectNew;

namespace Content.Shared.ADT.Heretic.Systems.PathSpecific.Ash;

public sealed partial class StatusImmunitySystem : EntitySystem
{
    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<StatusImmunityComponent, BeforeStatusEffectAddedEvent>(OnBeforeStatus);
        SubscribeLocalEvent<StatusImmunityComponent, BeforeOldStatusEffectAddedEvent>(OnBeforeOldStatus);
    }

    private void OnBeforeStatus(Entity<StatusImmunityComponent> ent, ref BeforeStatusEffectAddedEvent args)
    {
        if (ent.Comp.Statuses.Contains(args.Effect))
            args.Cancelled = true;
    }

    private void OnBeforeOldStatus(Entity<StatusImmunityComponent> ent, ref BeforeOldStatusEffectAddedEvent args)
    {
        if (ent.Comp.OldStatuses.Contains(args.EffectKey))
            args.Cancelled = true;
    }
}
