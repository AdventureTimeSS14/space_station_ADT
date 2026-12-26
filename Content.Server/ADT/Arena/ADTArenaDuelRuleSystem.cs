using Content.Shared.ADT.Arena.Components;
using Content.Shared.Hands.EntitySystems;
using Robust.Shared.Prototypes;
using Robust.Shared.Random;

namespace Content.Server.ADT.Arena;

public sealed class ADTArenaDuelRuleSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IRobustRandom _random = default!;
    [Dependency] private SharedHandsSystem _hands = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTArenaDuelRuleComponent, ADTArenaRoundStartedEvent>(OnRoundStarted);
        SubscribeLocalEvent<ADTArenaDuelRuleComponent, ADTArenaAvatarSpawnedEvent>(OnAvatarSpawned);
        SubscribeLocalEvent<ADTArenaDuelRuleComponent, ADTArenaGetInfoEvent>(OnGetInfo);
    }

    private void OnRoundStarted(Entity<ADTArenaDuelRuleComponent> ent, ref ADTArenaRoundStartedEvent args)
    {
        if (ent.Comp.Weapons.Count == 0)
            return;

        var previous = ent.Comp.Weapon;
        var weapon = _random.Pick(ent.Comp.Weapons);

        for (var i = 0; i < 4 && ent.Comp.Weapons.Count > 1 && weapon == previous; i++)
        {
            weapon = _random.Pick(ent.Comp.Weapons);
        }

        ent.Comp.Weapon = weapon;
    }

    private void OnAvatarSpawned(Entity<ADTArenaDuelRuleComponent> ent, ref ADTArenaAvatarSpawnedEvent args)
    {
        if (ent.Comp.Weapon is not { } proto)
            return;

        var weapon = Spawn(proto, Transform(args.Avatar).Coordinates);

        if (!_hands.TryPickupAnyHand(args.Avatar, weapon, checkActionBlocker: false, animate: false))
            QueueDel(weapon);
    }

    private void OnGetInfo(Entity<ADTArenaDuelRuleComponent> ent, ref ADTArenaGetInfoEvent args)
    {
        if (ent.Comp.Weapon is { } weapon && _prototypes.TryIndex(weapon, out var proto))
            args.Info = Loc.GetString("adt-arena-info-duel", ("weapon", proto.Name));
    }
}
