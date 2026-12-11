using Content.Client.Administration.Managers;
using Content.Shared.ADT.Devil;
using Content.Shared.Ghost.Components;
using Robust.Client.Player;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.Devil;

public sealed class ADTDevilStatusIconSystem : EntitySystem
{
    [Dependency] private IPrototypeManager _prototypes = default!;
    [Dependency] private IClientAdminManager _admins = default!;
    [Dependency] private IPlayerManager _players = default!;

    private static readonly ProtoId<FactionIconPrototype> DevilIcon = "ADTDevilFaction";

    private static readonly ProtoId<FactionIconPrototype> SoldSoulIcon = "ADTDevilSoldSoul";

    public override void Initialize()
    {
        SubscribeLocalEvent<ADTDevilStatusComponent, GetStatusIconsEvent>(OnGetStatusIcons);
        SubscribeLocalEvent<ADTDevilSoulSoldComponent, GetStatusIconsEvent>(OnGetSoldSoulIcon);
    }

    private void OnGetSoldSoulIcon(Entity<ADTDevilSoulSoldComponent> ent, ref GetStatusIconsEvent args)
    {
        if (_players.LocalSession?.AttachedEntity is not { } viewer)
            return;

        if (_admins.IsAdmin() || HasComp<ADTDevilStatusComponent>(viewer) || HasComp<ADTDevilResourcesComponent>(viewer) || HasComp<GhostComponent>(viewer))
            args.StatusIcons.Add(_prototypes.Index(SoldSoulIcon));
    }

    private void OnGetStatusIcons(Entity<ADTDevilStatusComponent> ent, ref GetStatusIconsEvent args)
    {
        args.StatusIcons.Add(_prototypes.Index(DevilIcon));
    }
}
