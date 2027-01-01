using Content.Shared.ADT.Weapons.Melee.WhitelistDamage;
using Content.Shared.Damage.Systems;
using Content.Shared.Examine;
using Content.Shared.Weapons.Melee.Events;
using Content.Shared.Whitelist;

namespace Content.Server.ADT.Weapons.Melee;

public sealed class ADTWhitelistDamageSystem : EntitySystem
{
    [Dependency] private DamageableSystem _damageable = default!;
    [Dependency] private EntityWhitelistSystem _whitelist = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<ADTWhitelistDamageComponent, MeleeHitEvent>(OnMeleeHit);
        SubscribeLocalEvent<ADTWhitelistDamageComponent, ExaminedEvent>(OnExamined);
    }

    private void OnMeleeHit(Entity<ADTWhitelistDamageComponent> ent, ref MeleeHitEvent args)
    {
        if (!args.IsHit)
            return;

        foreach (var hit in args.HitEntities)
        {
            if (hit != args.User && _whitelist.IsWhitelistPass(ent.Comp.Whitelist, hit))
                _damageable.TryChangeDamage(hit, ent.Comp.Damage, origin: args.User);
        }
    }

    private void OnExamined(Entity<ADTWhitelistDamageComponent> ent, ref ExaminedEvent args)
    {
        if (ent.Comp.Examine is { } examine)
            args.PushMarkup(Loc.GetString(examine));
    }
}
