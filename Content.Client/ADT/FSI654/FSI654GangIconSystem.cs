using Content.Shared.ADT.FSI654;
using Content.Shared.Antag;
using Content.Shared.StatusIcon;
using Content.Shared.StatusIcon.Components;
using Robust.Client.Player;
using Robust.Shared.Prototypes;

namespace Content.Client.ADT.FSI654;

/// <summary>
/// Renders FSI-654 gang faction status icons (like Revolutionaries) above gang members.
/// Visible only to fellow members of the same gang or observers/admins with ShowAntagIcons.
/// </summary>
public sealed class FSI654GangIconSystem : EntitySystem
{
    [Dependency] private IPlayerManager _player = default!;
    [Dependency] private IPrototypeManager _proto = default!;

    public override void Initialize()
    {
        base.Initialize();
        SubscribeLocalEvent<FSI654GangMemberComponent, GetStatusIconsEvent>(OnGetStatusIcons);
    }

    private void OnGetStatusIcons(Entity<FSI654GangMemberComponent> ent, ref GetStatusIconsEvent args)
    {
        var viewer = _player.LocalEntity;
        if (viewer == null)
            return;

        var canSee = HasComp<ShowAntagIconsComponent>(viewer.Value) ||
                     (TryComp<FSI654GangMemberComponent>(viewer.Value, out var viewerGang) &&
                      viewerGang.GangId == ent.Comp.GangId);

        if (!canSee)
            return;

        var iconId = (ent.Comp.GangId, ent.Comp.IsLeader) switch
        {
            ("Elysium", true) => "FSI654ElysiumLeaderFaction",
            ("Elysium", false) => "FSI654ElysiumFaction",
            ("Syndicate", true) => "FSI654SyndicateLeaderFaction",
            ("Syndicate", false) => "FSI654SyndicateFaction",
            ("Logists", _) => "FSI654LogistsFaction",
            _ => null,
        };

        if (iconId != null && _proto.TryIndex<FactionIconPrototype>(iconId, out var iconProto))
            args.StatusIcons.Add(iconProto);
    }
}
