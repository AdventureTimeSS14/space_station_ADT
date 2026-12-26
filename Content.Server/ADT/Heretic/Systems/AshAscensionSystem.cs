using Content.Server.ADT.Heretic.Components;
using Content.Shared.Damage;
using Content.Shared.Damage.Systems;
using Robust.Shared.Random;
using Robust.Shared.Timing;

namespace Content.Server.ADT.Heretic.Systems;

public sealed class AshAscensionSystem : EntitySystem
{
    [Dependency] private readonly IGameTiming _timing = default!;
    [Dependency] private readonly IRobustRandom _random = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<AshAscendedComponent, DamageModifyEvent>(OnDamageModify);
    }

    private void OnDamageModify(Entity<AshAscendedComponent> ent, ref DamageModifyEvent args)
    {
        args.Damage = DamageSpecifier.ApplyModifierSet(args.Damage, ent.Comp.DamageModifiers);
    }

    public override void Update(float frameTime)
    {
        base.Update(frameTime);

        var now = _timing.CurTime;
        var query = EntityQueryEnumerator<AshAscendedComponent, TransformComponent>();
        while (query.MoveNext(out var comp, out var xform))
        {
            if (now < comp.NextFire)
                continue;

            comp.NextFire = now + comp.FireInterval;

            for (var i = 0; i < comp.FireCount; i++)
            {
                Spawn(comp.FirePrototype, xform.Coordinates.Offset(_random.NextVector2(-comp.Radius, comp.Radius)));
            }
        }
    }
}
