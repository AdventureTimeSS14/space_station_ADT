using Content.Server.ADT.Underfloor;
using Content.Shared.Projectiles;
using Robust.Shared.Spawners;

namespace Content.Server.ADT.SpaceWhale;

public sealed class ADTSpaceHarpoonSystem : EntitySystem
{
    [Dependency] private ADTSpaceWhaleSystem _whale = default!;
    [Dependency] private ADTUnderfloorSystem _underfloor = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTSpaceHarpoonComponent, ProjectileHitEvent>(OnHit);
    }

    private void OnHit(Entity<ADTSpaceHarpoonComponent> ent, ref ProjectileHitEvent args)
    {
        if (!_whale.TryGetWhale(args.Target, out var whale))
            return;

        EnsureComp<TimedDespawnComponent>(ent).Lifetime = (float) whale.Value.Comp.ExposeTime.TotalSeconds;
        _underfloor.CopyLayer(args.Target, ent.Owner);

        _whale.HitByHarpoon(whale.Value, args.Target, ent.Comp.WhaleDamage, args.Shooter);
    }
}
