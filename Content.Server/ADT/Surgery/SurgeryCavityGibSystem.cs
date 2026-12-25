using System.Linq;
using Content.Shared.ADT.Surgery.Components;
using Content.Shared.Gibbing;
using Robust.Shared.Containers;

namespace Content.Server.ADT.Surgery;

public sealed class SurgeryCavityGibSystem : EntitySystem
{
    [Dependency] private SharedContainerSystem _container = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<SurgeryCavityComponent, BeingGibbedEvent>(OnBeingGibbed);
    }

    private void OnBeingGibbed(Entity<SurgeryCavityComponent> ent, ref BeingGibbedEvent args)
    {
        foreach (var cavity in ent.Comp.Cavities)
        {
            if (!_container.TryGetContainer(ent, cavity, out var container))
                continue;

            foreach (var item in container.ContainedEntities.ToArray())
            {
                if (_container.Remove(item, container))
                    args.Giblets.Add(item);
            }
        }
    }
}
