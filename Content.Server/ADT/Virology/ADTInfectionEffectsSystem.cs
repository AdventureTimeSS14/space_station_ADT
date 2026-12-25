using Content.Server.Zombies;
using Content.Shared.ADT.Virology;
using Content.Shared.ADT.Virology.Effects;
using Content.Shared.EntityEffects;
using Content.Shared.Mobs.Components;
using Content.Shared.Zombies;
using Robust.Shared.Prototypes;

namespace Content.Server.ADT.Virology;

public sealed class ADTContractDiseaseEffectSystem : EntityEffectSystem<MobStateComponent, ADTContractDisease>
{
    [Dependency] private ADTDiseaseSystem _disease = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<ADTContractDisease> args)
    {
        var disease = ADTDisease.FromPrototype(_proto.Index(args.Effect.Disease));
        if (args.Effect.Hidden)
            disease.Hide();

        _disease.Contract(entity.Owner, disease);
    }
}

public sealed class ADTZombifyEffectSystem : EntityEffectSystem<MobStateComponent, ADTZombify>
{
    [Dependency] private ZombieSystem _zombie = default!;

    protected override void Effect(Entity<MobStateComponent> entity, ref EntityEffectEvent<ADTZombify> args)
    {
        _zombie.ZombifyEntity(entity.Owner, entity.Comp);
    }
}

public sealed class ADTCureZombieEffectSystem : EntityEffectSystem<ZombieComponent, ADTCureZombie>
{
    [Dependency] private ZombieSystem _zombie = default!;

    protected override void Effect(Entity<ZombieComponent> entity, ref EntityEffectEvent<ADTCureZombie> args)
    {
        _zombie.TryCureZombie(entity);
    }
}
