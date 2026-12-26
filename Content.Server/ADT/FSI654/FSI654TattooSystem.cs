using Content.Server.Antag;
using Content.Server.Popups;
using Content.Shared.ADT.FSI654;
using Content.Shared.DoAfter;
using Content.Shared.Examine;
using Content.Shared.Humanoid;
using Content.Shared.Interaction;
using Content.Shared.Mobs.Systems;
using Robust.Shared.Audio.Systems;
using Robust.Shared.Player;

namespace Content.Server.ADT.FSI654;

public sealed class FSI654TattooSystem : EntitySystem
{
    [Dependency] private AntagSelectionSystem _antag = default!;
    [Dependency] private MobStateSystem _mobState = default!;
    [Dependency] private PopupSystem _popup = default!;
    [Dependency] private SharedAudioSystem _audio = default!;
    [Dependency] private SharedDoAfterSystem _doAfter = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<FSI654TattooGunComponent, AfterInteractEvent>(OnAfterInteract);
        SubscribeLocalEvent<FSI654TattooGunComponent, FSI654TattooDoAfterEvent>(OnTattooDoAfter);
        SubscribeLocalEvent<FSI654GangMemberComponent, ExaminedEvent>(OnGangMemberExamined);
    }

    private void OnGangMemberExamined(Entity<FSI654GangMemberComponent> ent, ref ExaminedEvent args)
    {
        if (!args.IsInDetailsRange)
            return;

        if (!string.IsNullOrWhiteSpace(ent.Comp.TattooDescription))
            args.PushMarkup(ent.Comp.TattooDescription);
    }

    private void OnAfterInteract(Entity<FSI654TattooGunComponent> ent, ref AfterInteractEvent args)
    {
        if (args.Handled || args.Target is not { } target || !args.CanReach)
            return;

        var user = args.User;
        if (!HasComp<HumanoidProfileComponent>(target))
            return;

        if (ent.Comp.RequireSameGang)
        {
            if (!TryComp<FSI654GangMemberComponent>(user, out var userGang) ||
                userGang.GangId != ent.Comp.GangId ||
                !userGang.IsLeader)
            {
                _popup.PopupEntity(Loc.GetString("fsi654-tattoo-not-in-gang", ("gang", ent.Comp.GangName)), user, user);
                args.Handled = true;
                return;
            }
        }

        if (_mobState.IsDead(target) || _mobState.IsCritical(target))
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-bad-state"), user, user);
            args.Handled = true;
            return;
        }

        if (TryComp<FSI654GangMemberComponent>(target, out var existing))
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-already-has", ("gang", existing.GangName)), user, user);
            args.Handled = true;
            return;
        }

        if (ent.Comp.Charges <= 0)
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-no-charges"), user, user);
            args.Handled = true;
            return;
        }

        var doAfterArgs = new DoAfterArgs(EntityManager, user, TimeSpan.FromSeconds(ent.Comp.DoAfterDuration),
            new FSI654TattooDoAfterEvent(), ent, target, ent)
        {
            BreakOnMove = true,
            BreakOnDamage = true,
            BreakOnHandChange = true,
            NeedHand = true,
        };

        if (_doAfter.TryStartDoAfter(doAfterArgs))
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-start-user", ("gang", ent.Comp.GangName)), user, user);
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-start-target"), target, target);
        }

        args.Handled = true;
    }

    private void OnTattooDoAfter(Entity<FSI654TattooGunComponent> ent, ref FSI654TattooDoAfterEvent args)
    {
        if (args.Cancelled || args.Handled || args.Target is not { } target)
            return;

        args.Handled = true;

        if (_mobState.IsDead(target) || _mobState.IsCritical(target))
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-bad-state"), args.User, args.User);
            return;
        }

        if (TryComp<FSI654GangMemberComponent>(target, out var existing))
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-already-has", ("gang", existing.GangName)), args.User, args.User);
            return;
        }

        if (ent.Comp.Charges <= 0)
        {
            _popup.PopupEntity(Loc.GetString("fsi654-tattoo-no-charges"), args.User, args.User);
            return;
        }

        ent.Comp.Charges--;

        var member = EnsureComp<FSI654GangMemberComponent>(target);
        member.GangId = ent.Comp.GangId;
        member.GangName = ent.Comp.GangName;
        member.TattooDescription = string.IsNullOrWhiteSpace(ent.Comp.TattooDescription)
            ? Loc.GetString("fsi654-tattoo-default-desc")
            : ent.Comp.TattooDescription;
        Dirty(target, member);

        if (TryComp<ActorComponent>(target, out var actor))
        {
            var col = Color.TryFromHex(ent.Comp.ColorHex, out var parsed) ? parsed : Color.Red;
            var briefing = string.IsNullOrWhiteSpace(ent.Comp.Briefing)
                ? Loc.GetString("fsi654-tattoo-default-briefing")
                : ent.Comp.Briefing;
            _antag.SendBriefing(actor.PlayerSession, briefing, col, ent.Comp.Sound);
        }

        _popup.PopupEntity(Loc.GetString("fsi654-tattoo-done-user", ("gang", ent.Comp.GangName), ("charges", ent.Comp.Charges)), args.User, args.User);
        _popup.PopupEntity(Loc.GetString("fsi654-tattoo-done-target", ("gang", ent.Comp.GangName)), target, target);
    }
}
