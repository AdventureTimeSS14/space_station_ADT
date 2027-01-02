using Content.Shared.Body;
using Content.Shared.Examine;
using Robust.Shared.Containers;

namespace Content.Shared.ADT.Body.Necrosis;

public sealed class ADTLimbNecrosisExamineSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTLimbNecrosisComponent, ExaminedEvent>(OnLimbExamined);
        SubscribeLocalEvent<ADTDetachedLimbComponent, ExaminedEvent>(OnDetachedExamined);
    }

    private void OnLimbExamined(Entity<ADTLimbNecrosisComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Dead && CompOrNull<OrganComponent>(ent)?.Body == null)
            args.PushMarkup(Loc.GetString("adt-limb-necrosis-examine-limb"));
    }

    private void OnDetachedExamined(Entity<ADTDetachedLimbComponent> ent, ref ExaminedEvent args)
    {
        if (!_container.TryGetContainer(ent, BodyComponent.ContainerID, out var container))
            return;

        foreach (var contained in container.ContainedEntities)
        {
            if (!TryComp<ADTLimbNecrosisComponent>(contained, out var necrosis) || !necrosis.Dead)
                continue;

            args.PushMarkup(Loc.GetString("adt-limb-necrosis-examine-limb"));
            return;
        }
    }
}
