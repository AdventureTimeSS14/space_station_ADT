using Content.Shared.ADT.ImpactShield;
using Content.Shared.ADT.Segmented.Components;
using Content.Shared.Damage.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.Projectiles;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Physics.Events;

namespace Content.Server.ADT.SpaceWhale;

public sealed class ADTSpaceWhaleSpitSystem : EntitySystem
{
    [Dependency] private ADTImpactShieldSystem _shield = default!;
    [Dependency] private ADTSpaceWhaleSystem _whale = default!;
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityLookupSystem _lookup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedTransformSystem _transform = default!;

    private readonly HashSet<Entity<MobStateComponent>> _mobs = new();

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTSpaceWhaleSpitComponent, PreventCollideEvent>(OnPreventCollide);
        SubscribeLocalEvent<ADTSpaceWhaleSpitComponent, ProjectileHitEvent>(OnHit);
    }

    private void OnPreventCollide(Entity<ADTSpaceWhaleSpitComponent> ent, ref PreventCollideEvent args)
    {
        if (ent.Comp.Whale is not { } whale)
            return;

        if (args.OtherEntity == whale || TryComp<ADTSegmentComponent>(args.OtherEntity, out var segment) && segment.Root == whale)
            args.Cancelled = true;
    }

    private void OnHit(Entity<ADTSpaceWhaleSpitComponent> ent, ref ProjectileHitEvent args)
    {
        var position = _transform.GetMapCoordinates(ent);
        var origin = ent.Comp.Whale is { } whale && !TerminatingOrDeleted(whale) ? whale : ent.Owner;

        var targetXform = Transform(args.Target);
        var targetGrid = targetXform.GridUid;
        var targetCoordinates = targetXform.Coordinates;

        _mobs.Clear();
        _lookup.GetEntitiesInRange(position, ent.Comp.Radius, _mobs, LookupFlags.Uncontained);

        foreach (var mob in _mobs)
        {
            if (_whale.CanHurt(origin, mob) && !_shield.IsShielded(mob, position))
                _damageable.TryChangeDamage(mob.Owner, ent.Comp.Damage, origin: origin);
        }

        _whale.DamageStructures(origin, position, ent.Comp.Radius, ent.Comp.WallDamageFraction, ent.Comp.StructureDamageFraction);

        if (ent.Comp.SplashPrototype is { } splash)
            Spawn(splash, position);

        if (ent.Comp.PoolPrototype is { } pool && targetGrid != null)
            Spawn(pool, targetCoordinates);

        _audio.PlayPvs(ent.Comp.SplashSound, Transform(ent).Coordinates);
    }
}
