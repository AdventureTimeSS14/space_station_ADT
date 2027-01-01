using System.Linq;
using Content.Server.ADT.Salvage.Systems;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.Nutrition.Components;
using Content.Shared.Stacks;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.SpaceWhale;

public sealed partial class ADTSpaceWhaleSystem
{
    [Dependency] private SharedStackSystem _stack = default!;

    private void InitializeLoot()
    {
        SubscribeLocalEvent<ADTSpaceWhaleComponent, ButcherSpawnsModifyEvent>(OnButchered);
    }

    private void OnButchered(Entity<ADTSpaceWhaleComponent> ent, ref ButcherSpawnsModifyEvent args)
    {
        var parts = args.Spawns.GroupBy(proto => proto).Select(group => (Proto: group.Key, Amount: group.Count())).ToList();
        args.Spawns.Clear();

        foreach (var (proto, amount) in parts)
        {
            var part = SpawnNextToOrDrop(proto, args.User);

            if (TryComp<StackComponent>(part, out var stack))
            {
                _stack.SetCount((part, stack), amount);
                continue;
            }

            for (var i = 1; i < amount; i++)
            {
                SpawnNextToOrDrop(proto, args.User);
            }
        }
    }

    private void LeaveCorpse(Entity<ADTSpaceWhaleComponent> ent)
    {
        EnsureComp<TimedDespawnComponent>(ent).Lifetime = (float) ent.Comp.CorpseLifetime.TotalSeconds;

        if (ent.Comp.InHyperspace)
            LandHead(ent);
    }

    private void LandHead(Entity<ADTSpaceWhaleComponent> ent)
    {
        if (ent.Comp.Prey is not { } prey || TerminatingOrDeleted(prey) || !TryGetGrid(prey, out _))
        {
            QueueDel(ent);
            return;
        }

        ent.Comp.Landed = true;

        if (TryComp<ADTSegmentedComponent>(ent, out var segmented))
            _segmented.DeleteSegments((ent.Owner, segmented));

        RemComp<ADTLavalandBoundComponent>(ent);
        _underfloor.SetLayer(ent.Owner, false, false);
        _transform.SetCoordinates(ent.Owner, _transform.GetMoverCoordinates(prey));
    }
}
