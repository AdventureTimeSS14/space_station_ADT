//

using Content.Shared.ADT.Heretic.Components;
using Content.Shared.Heretic;
using Content.Shared.Heretic.Components;
using Content.Client.ADT.Heretic.Systems;
using Content.Shared.Mobs.Components;
using Content.Shared.StatusIcon.Components;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Heretic;

public sealed class GhoulSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototype = default!;
    [Dependency] private IPlayerManager _player = default!;

    public override void Initialize()
    {
        base.Initialize();

        // ADT: GetStatusIconsEvent is directed, subscribe per-component
        SubscribeLocalEvent<HereticComponent, GetStatusIconsEvent>(OnGetHereticIcons);
        SubscribeLocalEvent<MobStateComponent, GetStatusIconsEvent>(OnGetMasterIcons);
        SubscribeLocalEvent<HereticMinionComponent, GetStatusIconsEvent>(OnGetMinionIcons);
    }

    private void OnGetHereticIcons(Entity<HereticComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity == ent.Owner)
            args.StatusIcons.Add(HereticStatusIconSystem.HereticIcon);
    }

    private void OnGetMasterIcons(Entity<MobStateComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity is not { } player ||
            !TryComp(player, out HereticMinionComponent? minion) ||
            minion.BoundHeretic != ent.Owner)
            return;

        var icon = _prototype.Index(minion.MasterIcon);
        if (!args.StatusIcons.Contains(icon))
            args.StatusIcons.Add(icon);
    }

    private void OnGetMinionIcons(Entity<HereticMinionComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_player.LocalEntity is not { } player)
            return;

        if (ent.Comp.BoundHeretic == player)
            args.StatusIcons.Add(_prototype.Index(ent.Comp.GhoulIcon));

        args.StatusIcons.Remove(HereticStatusIconSystem.GhoulIcon);
        args.StatusIcons.Add(HasComp<ShatteredRisenComponent>(ent) ? HereticStatusIconSystem.ShatteredIcon : HereticStatusIconSystem.GhoulIcon);
    }
}
